using System.Collections.Immutable;
using System.Numerics;
using IronDominion.Domain;
using static IronDominion.Simulation.FormationSlotGenerator;

namespace IronDominion.Simulation;

public readonly record struct PendingFormationMove(EntityId Actor, PlayerId Player, long Tick, long Sequence,
    SimVector Slot, bool AttackMove, int NextCandidate = 0);
public readonly record struct FormationTravel(EntityId Actor, SimVector Destination, long StartTick,
    int BlockedTicks = 0, long NextReplan = 0, bool RouteInvalidated = false);
public sealed record FormationCheckpoint(ImmutableArray<PendingFormationMove> Pending, ImmutableArray<FormationTravel> Traveling,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ImmutableArray<PassageCheckpoint>? Passages = null);
public readonly record struct MovementMetrics(long Paths, long Deferred, long Replans, long Candidates,
    long Congestion, long Recoveries, long Accepted, long Completed, long TravelTicks);

internal sealed class FormationManager(FormationRules rules, WorldEntities world)
{
    private readonly Dictionary<EntityId, PendingFormationMove> _pending = [];
    internal readonly Dictionary<EntityId, FormationTravel> Traveling = [];
    private readonly SpatialIndex _reservations = new(world.SpatialCellSize);
    internal readonly SpatialIndex Occupancy = new(Math.Max(4f, world.SpatialCellSize / 2));
    private readonly List<EntityId> _neighbors = [];
    private readonly float _maxRadius = rules.Units.Values.Max(unit => unit.Radius);

    private int _remaining;
    private long _paths, _deferred, _replans, _candidates, _congestion, _recoveries, _accepted, _completed, _travelTicks;
    public MovementMetrics Metrics => new(_paths, _deferred, _replans, _candidates,
        _congestion, _recoveries, _accepted, _completed, _travelTicks);
    public float Radius(EntityId id) => rules.Units[((Unit)world.Find(id)!).Kind].Radius;
    public SpatialLayer Layer(EntityId id) => ((Unit)world.Find(id)!).Kind.IsAirborne() ? SpatialLayer.Airborne : SpatialLayer.Ground;
    public bool HasPending => _pending.Count > 0;
    public bool HasBudget => _remaining > 0;
    public void BeginTick() => _remaining = rules.PathBudget;
    public void ClearPending() => _pending.Clear();
    public void CancelPending(EntityId actor) => _pending.Remove(actor);

    public void Release(EntityId actor)
    {
        Traveling.Remove(actor);
        _reservations.Remove(actor);
    }

    public void Reserve(FormationTravel actor)
    {
        Traveling[actor.Actor] = actor;
        _reservations.Insert(actor.Actor, actor.Destination, Layer(actor.Actor));
    }

    public void Complete(EntityId actor, long tick)
    {
        if (Traveling.TryGetValue(actor, out var travel))
        {
            _completed++;
            _travelTicks += tick - travel.StartTick + 1;
        }
        Release(actor);
    }

    public bool InsideMap(EntityId id, SimVector point) =>
        world.Construction is not { } layout || layout.Bounds.Contains(point, -Radius(id));

    public FormationPlan Plan(MoveCommand command, IReadOnlyDictionary<EntityId, SimVector> positions,
        Func<PendingFormationMove, MoveActorResult> process)
    {
        var ids = command.Units.Distinct().OrderBy(id => id.Value).ToArray();
        var formation = command.Formation ?? FormationKind.Box;
        var average = ids.Aggregate(Vector2.Zero, (sum, id) => sum + Vector(positions[id])) / ids.Length;
        var delta = Vector(command.Destination) - average;
        var forward = Position(delta.LengthSquared() > 0.0001f ? Vector2.Normalize(delta) : Vector2.UnitY);
        var outside = world.Construction is { } layout && !layout.Bounds.Contains(command.Destination);
        MoveActorResult PlanActor(EntityId id, SimVector slot)
        {
            CancelPending(id);
            return outside ? new(id, MoveActorStatus.Rejected, slot, "outside_battlefield")
                : process(new PendingFormationMove(id, command.Player, command.ExecuteAtTick, command.Sequence, slot, command.AttackMove));
        }

        if (ids.Length == 1)
            return new FormationPlan(command.Destination, forward, formation, [PlanActor(ids[0], command.Destination)]);

        var results = ImmutableArray.CreateBuilder<MoveActorResult>(ids.Length);
        foreach (var group in ids.GroupBy(Layer))
        {
            var actors = group.Select(id => new FormationActor(id, positions[id], rules.Units[((Unit)world.Find(id)!).Kind])).ToArray();
            var slots = FormationSlotGenerator.Generate(rules.Formations[formation], actors.Length,
                command.Destination, forward, actors.Max(actor => actor.Movement.Radius));
            foreach (var (id, slot) in FormationSlotAssignment.Assign(actors, slots, forward))
                results.Add(PlanActor(id, slot));
        }
        return new FormationPlan(command.Destination, forward, formation, results.MoveToImmutable());
    }

    public void Drain(long tick, Func<PendingFormationMove, MoveActorResult> process, Action<FormationResolved> emit)
    {
        foreach (var order in _pending.Values.OrderBy(item => item.Tick).ThenBy(item => item.Player.Value)
            .ThenBy(item => item.Sequence).ThenBy(item => item.Actor.Value).ToArray())
        {
            if (order.Tick == tick)
                continue;
            var result = process(order);
            if (result.Status != MoveActorStatus.Deferred)
                emit(new FormationResolved(tick, order.Player, order.Sequence, result));
        }
    }

    public MoveActorResult TryAccept(PendingFormationMove order, long tick, SimVector origin,
        IReadOnlyDictionary<EntityId, SimVector> positions, Func<EntityId, bool> moving,
        Func<SimVector, SimVector, IReadOnlyList<SimVector>?> findPath, Action<IReadOnlyList<SimVector>, bool> install,
        bool allowDeferral = true, Func<SimVector, bool>? canFinishAt = null)
    {
        const int fallbackCount = 13;
        var layer = Layer(order.Actor);
        for (var attempt = order.NextCandidate; attempt < fallbackCount; attempt++)
        {
            var point = Alternative(order.Actor, order.Slot, attempt);
            if (!InsideMap(order.Actor, point)
                || canFinishAt?.Invoke(point) == false
                || !CanReserve(order.Actor, point, positions, moving))
                continue;

            if (layer == SpatialLayer.Ground && !HasBudget)
            {
                if (!allowDeferral)
                    return new(order.Actor, MoveActorStatus.Rejected, point, "path_budget");
                if (order.NextCandidate != attempt || !_pending.ContainsKey(order.Actor))
                    _deferred++;
                _pending[order.Actor] = order with { NextCandidate = attempt };
                return new(order.Actor, MoveActorStatus.Deferred, point, "path_budget");
            }
            var path = layer == SpatialLayer.Airborne ? [point] : Request(origin, point, findPath);
            if (path is null)
                continue;

            CancelPending(order.Actor);
            Release(order.Actor);
            install(path, order.AttackMove && layer == SpatialLayer.Ground);
            Reserve(new FormationTravel(order.Actor, point, tick));
            _accepted++;
            return new(order.Actor, MoveActorStatus.Accepted, point);
        }
        CancelPending(order.Actor);
        return new(order.Actor, MoveActorStatus.Rejected, order.Slot, "unreachable_destination");
    }

    private SimVector Alternative(EntityId id, SimVector desired, int attempt)
    {
        var radius = Radius(id);
        var point = Vector(desired);
        if (attempt > 0)
        {
            var ring = attempt <= 8 ? 1 : 2;
            var direction = (attempt - 1) % 8;
            point += ring * (2 * radius + 1.4f) * Directions[direction];
        }
        if (world.Construction is { } layout)
        {
            var pad = Layer(id) == SpatialLayer.Ground ? MathF.Max(radius, layout.UnitClearance) : radius;
            var minimum = Vector(layout.Bounds.Minimum) + new Vector2(pad);
            var maximum = Vector(layout.Bounds.Maximum) - new Vector2(pad);
            if (minimum.X <= maximum.X && minimum.Y <= maximum.Y)
                point = Vector2.Clamp(point, minimum, maximum);
        }
        return Position(point);
    }

    private static readonly Vector2[] Directions =
    [
        Vector2.UnitX, -Vector2.UnitX, Vector2.UnitY, -Vector2.UnitY,
        new(0.7071068f, 0.7071068f), new(-0.7071068f, 0.7071068f),
        new(0.7071068f, -0.7071068f), new(-0.7071068f, -0.7071068f)
    ];

    public bool CanReserve(EntityId actor, SimVector destination,
        IReadOnlyDictionary<EntityId, SimVector> positions, Func<EntityId, bool> isMoving)
    {
        var radius = Radius(actor);
        var layer = Layer(actor);
        _reservations.QueryRadius(destination, radius + _maxRadius, layer, _neighbors);
        _candidates += _neighbors.Count;
        foreach (var other in _neighbors)
            if (other != actor && Vector2.DistanceSquared(Vector(destination), Vector(Traveling[other].Destination))
                < Square(radius + Radius(other)))
                return false;

        Occupancy.QueryRadius(destination, radius + _maxRadius, layer, _neighbors);
        _candidates += _neighbors.Count;
        foreach (var other in _neighbors)
            if (other != actor && !isMoving(other) && Vector2.DistanceSquared(Vector(destination), Vector(positions[other]))
                < Square(radius + Radius(other)))
                return false;

        return true;
    }

    public bool CanOccupy(EntityId actor, SimVector point, IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        var radius = Radius(actor);
        Occupancy.QueryRadius(point, radius + _maxRadius, SpatialLayer.Ground, _neighbors);
        _candidates += _neighbors.Count;
        foreach (var other in _neighbors)
            if (other != actor && Vector2.DistanceSquared(Vector(point), Vector(positions[other])) < Square(radius + Radius(other)))
                return false;
        return true;
    }

    public EntityId? Blocker(EntityId actor, SimVector from, SimVector to, IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        var radius = Radius(actor);
        var stepLength = Vector2.Distance(Vector(from), Vector(to));
        Occupancy.QueryRadius(from, radius + _maxRadius + stepLength, SpatialLayer.Ground, _neighbors);
        _candidates += _neighbors.Count;
        foreach (var other in _neighbors)
            if (other != actor && Intersects(from, to, positions[other], radius + Radius(other)))
                return other;
        return null;
    }

    public static bool Intersects(SimVector from, SimVector to, SimVector center, float separation)
    {
        var away = Vector(from) - Vector(center);
        var step = Vector(to) - Vector(from);
        var dot = Vector2.Dot(away, step);
        var length = step.LengthSquared();
        if (length == 0)
            return false;
        var limit = Square(separation);
        if (away.LengthSquared() < limit)
            return dot < -0.00001f; // Old saves or newly spawned actors can leave an existing overlap.
        return (away + step * Math.Clamp(-dot / length, 0, 1)).LengthSquared() < limit;
    }

    private static float Square(float value) => value * value;

    public IReadOnlyList<SimVector>? Request(SimVector from, SimVector to,
        Func<SimVector, SimVector, IReadOnlyList<SimVector>?> findPath)
    {
        if (!HasBudget)
            return null;
        _remaining--;
        _paths++;
        return findPath(from, to);
    }

    public void RecordCongestion() => _congestion++;
    public void RecordReplan() => _replans++;
    public void RecordRecovery() => _recoveries++;

    public FormationCheckpoint Capture() => new(_pending.Values.OrderBy(item => item.Actor.Value).ToImmutableArray(),
        Traveling.Values.OrderBy(item => item.Actor.Value).ToImmutableArray());

    public void Restore(FormationCheckpoint? checkpoint, long tick, IReadOnlyDictionary<EntityId, SimVector> positions,
        Func<EntityId, SimVector?> routeEnd)
    {
        foreach (var (id, point) in positions)
            Occupancy.Insert(id, point, Layer(id));
        if (checkpoint is null) // Format 8 has routes but no pending slots or wait/replan state.
            return;

        if (checkpoint.Pending.IsDefault || checkpoint.Traveling.IsDefault)
            throw new InvalidDataException("Formation checkpoint is incomplete.");
        foreach (var order in checkpoint.Pending)
            if (!positions.ContainsKey(order.Actor) || world.Find(order.Actor)?.Owner != order.Player
                || order.Tick <= 0 || order.Tick > tick || order.Sequence <= 0 || order.NextCandidate is < 0 or >= 13
                || !_pending.TryAdd(order.Actor, order))
                throw new InvalidDataException("Invalid pending formation actor.");
        foreach (var travel in checkpoint.Traveling)
        {
            if (!positions.ContainsKey(travel.Actor) || routeEnd(travel.Actor) != travel.Destination
                || !InsideMap(travel.Actor, travel.Destination) || travel.StartTick <= 0 || travel.StartTick > tick
                || travel.BlockedTicks < 0 || travel.BlockedTicks > tick || travel.NextReplan < 0
                || travel.NextReplan > tick + 80 || Traveling.ContainsKey(travel.Actor))
                throw new InvalidDataException("Invalid formation reservation.");
            Reserve(travel);
        }
    }
}
