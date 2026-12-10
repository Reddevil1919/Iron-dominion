using System.Numerics;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed partial class UnitMovement
{
    private readonly FormationManager? _formations = configuration.Formations is { } rules ? new(rules, entities) : null;
    private bool _indexedMovement;
    private long _movementTick;
    public bool HasServicePathBudget => _formations?.HasBudget == true;

    public bool TryServiceRoute(EntityId id, SimVector destination)
    {
        if (_formations is not { } formations || !formations.InsideMap(id, destination)
            || !formations.CanReserve(id, destination, Positions, IsMoving)
            || !formations.CanOccupy(id, destination, Positions)
            || formations.Request(Positions[id], destination, FindRoute) is not { } path)
            return false;
        CancelPendingMove(id);
        SetApproach(id, path);
        formations.Reserve(new FormationTravel(id, destination, _movementTick));
        return true;
    }

    public bool TryDispatchRally(Unit unit, SimVector exit, SimVector destination)
    {
        if (_formations is not { } formations)
            return false;
        var order = new PendingFormationMove(unit.Id, unit.Owner!.Value, _movementTick, 0, destination, false);
        var result = formations.TryAccept(order, _movementTick, Positions[unit.Id], Positions, IsMoving, FindRoute,
            (path, attackMove) => _routes[unit.Id] = new Route(new Queue<SimVector>(path), attackMove),
            allowDeferral: false, canFinishAt: point => !ProductionRules.IsInsideExit(exit, point));
        return result.Status == MoveActorStatus.Accepted;
    }

    public bool HasDeferredFormationRequests => _formations?.HasPending == true;
    public MovementMetrics Metrics => _formations?.Metrics ?? default;
    public FormationCheckpoint? CaptureFormation() => _formations?.Capture();

    public void BeginFormationTick(long tick)
    {
        _movementTick = tick;
        if (_formations is not { } formations)
            return;
        if (!_indexedMovement)
            RestoreFormation(null, tick);
        formations.BeginTick();
    }

    public void RestoreFormation(FormationCheckpoint? saved, long tick)
    {
        if (_formations is null && saved is not null)
            throw new InvalidDataException("The save requires advanced movement.");
        _formations?.Restore(saved, tick, Positions, RouteDestination);
        _indexedMovement = true;
    }

    public void ClearPendingMoves() => _formations?.ClearPending();

    public void CancelPendingMove(EntityId id) => _formations?.CancelPending(id);

    private CommandResult PlanFormation(MoveCommand command)
    {
        if (command.Formation is { } formation && !Enum.IsDefined(formation))
            return new(false, "invalid_formation");
        var plan = _formations!.Plan(command, Positions, ResolveFormationActor);
        var ongoing = plan.Actors.Any(actor => actor.Status != MoveActorStatus.Rejected);
        return new(ongoing, ongoing ? null : plan.Actors.First().Reason, plan);
    }

    private MoveActorResult ResolveFormationActor(PendingFormationMove order) =>
        _formations!.TryAccept(order, _movementTick, Positions[order.Actor], Positions, IsMoving,
            FindRoute, (path, attackMove) => _routes[order.Actor] = new Route(new Queue<SimVector>(path), attackMove));

    public void DrainFormationRequests(long tick, Action<FormationResolved> emit) =>
        _formations?.Drain(tick, ResolveFormationActor, emit);

    private void AdvanceFormations(UnitCombat? combat, long tick)
    {
        var formations = _formations!;
        var positions = Positions.ToBuilder();
        var count = Math.Max(1, Positions.Keys.Max(id => id.Value));
        // Aging grants priority to actors that waited, then rotates ties over the ID ring.
        var ids = _routes.Keys.OrderByDescending(id => formations.Traveling.GetValueOrDefault(id).BlockedTicks)
            .ThenBy(id => (id.Value + tick) % count).ToArray();
        foreach (var id in ids)
        {
            var route = _routes[id];
            if (route.AttackMove && combat?.HasTargetInRange(id, Positions, tick) == true)
                continue;

            var unit = (Unit)entities.Find(id)!;
            if (unit.IsTakingOff(tick))
                continue;

            var current = positions[id];
            var speed = _stepSizes[unit.Kind] * (combat?.IsSuppressed(id, tick) == true ? _suppressedMovement : 1);
            var tracked = formations.Traveling.TryGetValue(id, out var travel);
            var air = unit.Kind.IsAirborne();
            if (!air && tracked && travel.RouteInvalidated && tick >= travel.NextReplan)
                route = RecoverRoute(id, current, route, ref travel, tick, null, positions);

            var waypoint = route.Waypoints.Peek();
            var delta = Point(waypoint) - Point(current);
            var distance = delta.Length();
            var step = distance <= speed ? waypoint : Position(Point(current) + delta * (speed / distance));
            var allowed = air || CanTraverse(current, step);
            var blocker = air || !allowed ? null : formations.Blocker(id, current, step, positions);
            if (!allowed || blocker.HasValue)
            {
                if (tracked && travel.BlockedTicks == 0)
                    formations.RecordCongestion();

                if (blocker is { } other && distance > 0.001f && speed > 0
                    && TryYield(id, other, current, delta / distance, speed, positions) is { } yield)
                    positions[id] = yield;

                if (tracked)
                {
                    travel = travel with { BlockedTicks = travel.BlockedTicks + 1 };
                    if (travel.BlockedTicks >= 12 && tick >= travel.NextReplan)
                        RecoverRoute(id, positions[id], route, ref travel, tick, blocker, positions);
                    formations.Traveling[id] = travel;
                }
            }
            else
            {
                positions[id] = step;
                if (tracked)
                {
                    if (travel.BlockedTicks >= 12)
                        formations.RecordRecovery();
                    formations.Traveling[id] = travel with { BlockedTicks = 0 };
                }
                if (step == waypoint)
                    route.Waypoints.Dequeue();
                if (route.Waypoints.Count == 0)
                {
                    formations.Complete(id, tick);
                    _routes.Remove(id);
                }
            }
            formations.Occupancy.Move(id, positions[id]);
        }
        Positions = positions.ToImmutable();
    }

    private Route RecoverRoute(EntityId id, SimVector start, Route route, ref FormationTravel travel,
        long tick, EntityId? blocker, IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        var formations = _formations!;
        if (!formations.HasBudget)
            return route;

        // Keep the original destination reservation through replans and limit retry frequency.
        travel = travel with { NextReplan = tick + 20, RouteInvalidated = false };
        formations.RecordReplan();
        IReadOnlyList<SimVector>? path = null;
        if (blocker is { } other)
        {
            var forward = Point(travel.Destination) - Point(start);
            if (forward.LengthSquared() > 0.01f)
            {
                forward = Vector2.Normalize(forward);
                var right = new Vector2(forward.Y, -forward.X);
                var clearance = formations.Radius(id) + formations.Radius(other) + 0.8f;
                var center = positions[other];
                foreach (var side in new[] { right, -right })
                {
                    var entry = Position(Point(center) + clearance * (side - forward * 0.5f));
                    var exit = Position(Point(center) + clearance * (side + forward * 1.1f));
                    if (!formations.InsideMap(id, entry) || !formations.InsideMap(id, exit)
                        || !CanTraverse(start, entry) || !CanTraverse(entry, exit)
                        || FormationManager.Intersects(start, entry, center, clearance - 0.8f))
                        continue;
                    if (formations.Request(exit, travel.Destination, FindRoute) is { } tail)
                    {
                        path = [entry, exit, .. tail];
                        break;
                    }
                }
            }
        }
        else
            path = formations.Request(start, travel.Destination, FindRoute);

        if (path is null)
            return route;
        var updated = new Route(new Queue<SimVector>(path), route.AttackMove);
        _routes[id] = updated;
        return updated;
    }

    private SimVector? TryYield(EntityId id, EntityId other, SimVector start, Vector2 forward, float speed,
        IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        if (_routes.TryGetValue(other, out var neighbor) && neighbor.Waypoints.TryPeek(out var target))
        {
            var theirDirection = Point(target) - Point(positions[other]);
            if (theirDirection.LengthSquared() > 0.0001f
                && Vector2.Dot(Vector2.Normalize(theirDirection), forward) > 0.65f)
                return null; // A following actor stays in the queue.
        }
        var right = new Vector2(forward.Y, -forward.X);
        foreach (var direction in new[] { right, -right })
        {
            var point = Position(Point(start) + direction * speed);
            if (_formations!.InsideMap(id, point) && CanTraverse(start, point)
                && _formations.Blocker(id, start, point, positions) is null)
                return point;
        }
        return null;
    }

    private bool CanTraverse(SimVector from, SimVector to) =>
        navigation is not ILocalMovementNavigation local || local.CanTraverse(from, to);
}
