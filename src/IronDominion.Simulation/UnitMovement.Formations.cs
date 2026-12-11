using System.Collections.Immutable;
using System.Numerics;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed partial class UnitMovement
{
    private readonly FormationManager? _formations = configuration.Formations is { } rules ? new(rules, entities) : null;
    private readonly PassageCoordinator? _passages = configuration.Formations is not null && navigation is IPassageNavigation lanes
        ? new(lanes) : null;
    private bool _indexedMovement;
    private long _movementTick;
    public bool HasServicePathBudget => _formations?.HasBudget == true;

    public IReadOnlyList<SimVector>? RequestApproachRoute(SimVector origin, SimVector destination) =>
        _formations?.Request(origin, destination, FindRoute);

    internal bool IsStalled(EntityId unit, int ticks) =>
        _formations?.Traveling.TryGetValue(unit, out var travel) == true && travel.BlockedTicks >= ticks;

    internal bool CanClaimApproach(Unit unit, SimVector point) =>
        CanOccupy(unit, point) && _formations?.CanReserve(unit.Id, point, Positions, IsMoving) == true;

    internal void SetTrackedApproach(EntityId actor, IReadOnlyList<SimVector>? route)
    {
        SetApproach(actor, route);
        if (route is { Count: > 0 })
            _formations?.Reserve(new FormationTravel(actor, route[^1], _movementTick));
    }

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

    private MoveActorStatus TryDispatchRally(Unit unit, SimVector exit, SimVector destination)
    {
        if (_formations is not { } formations)
            return MoveActorStatus.Rejected;
        var order = new PendingFormationMove(unit.Id, unit.Owner!.Value, _movementTick, 0, destination, false);
        var result = formations.TryAccept(order, _movementTick, Positions[unit.Id], Positions, IsMoving, FindRoute,
            (path, attackMove) => _routes[unit.Id] = new Route(new Queue<SimVector>(path), attackMove),
            allowDeferral: false, canFinishAt: point => !ProductionRules.IsInsideExit(exit, point));
        return result.Reason == "path_budget" ? MoveActorStatus.Deferred : result.Status;
    }

    public bool HasDeferredFormationRequests => _formations?.HasPending == true;
    public MovementMetrics Metrics => _formations?.Metrics ?? default;
    public PassageMetrics PassageMetrics => _passages?.Metrics ?? default;
    public FormationCheckpoint? CaptureFormation()
    {
        var result = _formations?.Capture();
        return result is not null && _passages?.Capture() is { IsEmpty: false } lanes ? result with { Passages = lanes } : result;
    }

    private bool IsGround(EntityId id) => entities.Find(id) is Unit unit && !unit.Kind.IsAirborne();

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
        if (saved?.Passages is { } passages)
        {
            if (_passages is null || passages.IsDefault)
                throw new InvalidDataException("Saved passage traffic requires a compatible navigation adapter.");
            _passages.Restore(passages, Positions, IsGround);
        }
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
        var passages = _passages is { HasGeometry: true } ? _passages : null;
        passages?.Update(Positions, id => _routes.TryGetValue(id, out var route) ? route.Waypoints : null,
            formations.Radius, IsGround, CanTraverse);
        var count = Math.Max(1, Positions.Keys.Max(id => id.Value));
        // Aging grants priority to actors that waited, then rotates ties over the ID ring.
        var actors = passages is null ? _routes.Keys.AsEnumerable() : _routes.Keys.Union(passages.ControlledActors);
        var ids = actors.OrderByDescending(id => passages?.For(id)?.Avoiding == true)
            .ThenByDescending(id => formations.Traveling.GetValueOrDefault(id).BlockedTicks)
            .ThenBy(id => (id.Value + tick) % count).ToArray();
        foreach (var id in ids)
        {
            var hasRoute = _routes.TryGetValue(id, out var route);
            var steering = passages?.For(id);
            if (steering is null && !hasRoute)
                continue;
            if (steering?.Passage is null && hasRoute && route.AttackMove && combat?.HasTargetInRange(id, Positions, tick) == true)
                continue;

            var unit = (Unit)entities.Find(id)!;
            if (unit.IsTakingOff(tick))
                continue;

            var current = positions[id];
            var speed = _stepSizes[unit.Kind] * (combat?.IsSuppressed(id, tick) == true ? _suppressedMovement : 1);
            var tracked = formations.Traveling.TryGetValue(id, out var travel);
            var air = unit.Kind.IsAirborne();
            if (hasRoute && !air && tracked && travel.RouteInvalidated && tick >= travel.NextReplan)
                route = RecoverRoute(id, current, route, ref travel, tick, null, positions);

            var waypoint = steering?.Point ?? route!.Waypoints.Peek();
            var delta = Point(waypoint) - Point(current);
            var distance = delta.Length();
            var step = distance <= speed ? waypoint : Position(Point(current) + delta * (speed / distance));
            var allowed = air || CanTraverse(current, step);
            var blocker = air || !allowed ? null : formations.Blocker(id, current, step, positions);
            if (!allowed || blocker.HasValue)
            {
                if (steering is not null)
                    continue;
                if (tracked && travel.BlockedTicks == 0)
                    formations.RecordCongestion();

                if (blocker is { } other && distance > 0.001f && speed > 0
                    && TryYield(id, other, current, delta / distance, speed, positions) is { } yield)
                    positions[id] = yield;

                if (tracked)
                {
                    travel = travel with { BlockedTicks = travel.BlockedTicks + 1 };
                    if (travel.BlockedTicks >= 12 && tick >= travel.NextReplan)
                        RecoverRoute(id, positions[id], route!, ref travel, tick, blocker, positions);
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
                if (hasRoute && step == waypoint)
                {
                    if (steering is null)
                        route.Waypoints.Dequeue();
                    else if (steering.Value.Passage is { } passage && route.Waypoints.Last() == steering.Value.Destination
                        && (steering.Value.Direction > 0 ? passage.Along(step) > passage.End : passage.Along(step) < passage.Start))
                    {
                        var direction = steering.Value.Direction;
                        while (route.Waypoints.Count > 1
                            && (passage.Along(route.Waypoints.Peek()) - passage.Along(step)) * direction < 0)
                            route.Waypoints.Dequeue();
                    }
                    if (route.Waypoints.Count == 0)
                    {
                        formations.Complete(id, tick);
                        _routes.Remove(id);
                    }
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
