using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

public readonly record struct PassageAdmission(EntityId Actor, int Direction, bool Entered = false, SimVector? Destination = null);
public readonly record struct PassageWaiter(EntityId Actor, int Direction, SimVector Destination);
public sealed record PassageCheckpoint(PassageGeometry Geometry, int Direction, int Issued,
    ImmutableArray<PassageAdmission> Admitted, ImmutableArray<PassageWaiter> Waiting);
public readonly record struct PassageMetrics(long Admissions, long Switches, long WaitActorTicks);

internal sealed class PassageCoordinator(IPassageNavigation navigation)
{
    private const int BatchSize = 4;
    private readonly Dictionary<PassageGeometry, Reservation> _reservations = [];
    private readonly Dictionary<EntityId, Steering> _steering = [];
    private long _admissions, _switches, _waitTicks;

    internal PassageMetrics Metrics => new(_admissions, _switches, _waitTicks);
    internal bool HasGeometry => navigation.Passages.Count != 0 || _reservations.Count != 0;
    internal bool HasAdmissions => _reservations.Values.Any(item => item.Admitted.Count > 0);

    internal readonly record struct Steering(SimVector Point, bool Avoiding, PassageGeometry? Passage = null, int Direction = 0, SimVector? Destination = null);
    internal IEnumerable<EntityId> ControlledActors => _steering.Keys;
    internal Steering? For(EntityId actor) => _steering.TryGetValue(actor, out var action) ? action : null;

    internal void Update(IReadOnlyDictionary<EntityId, SimVector> positions,
        Func<EntityId, IEnumerable<SimVector>?> routeFor, Func<EntityId, float> radiusFor,
        Func<EntityId, bool> isGround, Func<SimVector, SimVector, bool> canTraverse)
    {
        _steering.Clear();
        var geometry = navigation.Passages;
        foreach (var stale in _reservations.Keys.Where(passage => !geometry.Contains(passage)).ToArray())
            _reservations.Remove(stale);

        foreach (var passage in geometry)
        {
            var reservation = _reservations.GetValueOrDefault(passage);
            if (reservation is not null)
                foreach (var (actor, admission) in reservation.Admitted.ToArray())
                {
                    if (!positions.TryGetValue(actor, out var point))
                    {
                        reservation.Admitted.Remove(actor);
                        continue;
                    }
                    var planned = routeFor(actor);
                    var inside = Inside(passage, point);
                    var radius = radiusFor(actor);
                    var parked = MathF.Abs(passage.Across(point) - passage.Middle) >= 2f * radius + 0.45f;
                    if (Cleared(passage, admission.Direction, point, radius) && (planned is not null || parked)
                        || !admission.Entered && !inside && (planned is null || planned.Last() != admission.Destination))
                        reservation.Admitted.Remove(actor);
                    else if (!admission.Entered && inside)
                        reservation.Admitted[actor] = admission with { Entered = true };
                }

            var waiting = new List<Approach>();
            var occupants = new List<Approach>();
            foreach (var (actor, point) in positions)
            {
                if (_steering.ContainsKey(actor) || !isGround(actor) || reservation?.Admitted.ContainsKey(actor) == true)
                    continue;
                var radius = radiusFor(actor);
                if (passage.High - passage.Low >= 4 * radius + 0.2f
                    || routeFor(actor) is not { } route)
                    continue;
                var destination = route.Last();
                var known = reservation?.Waiting.GetValueOrDefault(actor);
                var direction = known is { Actor.Value: > 0 } waiter && waiter.Destination == destination
                    ? waiter.Direction : Crossing(passage, point, route);
                if (direction == 0)
                    continue;
                var distance = direction > 0 ? passage.Start - passage.Along(point) : passage.Along(point) - passage.End;
                if (Inside(passage, point))
                    occupants.Add(new(actor, point, direction, distance, radius, destination));
                else if (distance >= 0 && distance <= 48f)
                    waiting.Add(new(actor, point, direction, distance, radius, destination));
            }

            if (waiting.Count == 0 && occupants.Count == 0 && reservation?.Admitted.Count is not > 0)
            {
                _reservations.Remove(passage);
                continue;
            }

            var ordered = waiting.OrderBy(entry => entry.Distance).ThenBy(entry => entry.Actor.Value).ToArray();
            if (reservation is null)
            {
                if (waiting.Concat(occupants).Select(entry => entry.Direction).Distinct().Count() < 2)
                    continue;
                var first = occupants.OrderBy(entry => entry.Actor.Value).FirstOrDefault();
                var direction = first.Actor.Value > 0 ? first.Direction : ordered[0].Direction;
                reservation = new Reservation(direction);
                _reservations.Add(passage, reservation);
            }

            // A checkpoint or a newly created passage can already contain movers.
            foreach (var entry in occupants.OrderBy(entry => entry.Actor.Value))
                reservation.Admitted.TryAdd(entry.Actor, new(entry.Actor, reservation.Direction, true, entry.Destination));

            var hasOpposition = ordered.Any(entry => entry.Direction != reservation.Direction);
            if (reservation.Admitted.Count == 0 &&
                (hasOpposition && reservation.Issued >= BatchSize || !ordered.Any(entry => entry.Direction == reservation.Direction)))
            {
                reservation.Direction = -reservation.Direction;
                reservation.Issued = 0;
                _switches++;
            }
            if (!hasOpposition && reservation.Issued >= BatchSize && reservation.Admitted.Count == 0)
                reservation.Issued = 0;

            reservation.Waiting.Clear();
            var spacing = ordered.Max(entry => (float?)(2 * entry.Radius + 0.5f)) ?? 0;
            var positiveRank = 0;
            var negativeRank = 0;
            foreach (var entry in ordered)
            {
                if (entry.Direction == reservation.Direction && reservation.Issued < BatchSize)
                {
                    reservation.Issued++;
                    reservation.Admitted.Add(entry.Actor, new(entry.Actor, entry.Direction, Destination: entry.Destination));
                    _admissions++;
                }
                else
                {
                    _waitTicks++;
                    reservation.Waiting.Add(entry.Actor, new(entry.Actor, entry.Direction, entry.Destination));
                    var rank = entry.Direction > 0 ? positiveRank++ : negativeRank++;
                    _steering[entry.Actor] = new(WaitingPoint(passage, entry, rank * spacing, canTraverse), true);
                }
            }

            foreach (var (actor, admission) in reservation.Admitted)
            {
                if (!positions.TryGetValue(actor, out var point) || _steering.ContainsKey(actor))
                    continue;
                var radius = radiusFor(actor);
                var target = TransitPoint(passage, admission.Direction, point, radius);
                if (routeFor(actor) is null && Cleared(passage, admission.Direction, point, radius))
                {
                    var across = passage.Middle - admission.Direction * (2f * radius + 0.5f);
                    var parking = passage.At(passage.Along(point), across);
                    if (!canTraverse(point, parking))
                        parking = passage.At(passage.Along(point), 2f * passage.Middle - across);
                    target = parking;
                }
                _steering[actor] = new(target, false, passage, admission.Direction, admission.Destination);
            }
        }
    }

    private static bool Cleared(PassageGeometry passage, int direction, SimVector point, float radius) =>
        direction > 0 ? passage.Along(point) >= passage.End + (2f * radius + 0.6f) - 0.001f
            : passage.Along(point) <= passage.Start - (2f * radius + 0.6f) + 0.001f;

    private static bool Inside(PassageGeometry passage, SimVector point) => passage.Bounds.Contains(point, 0.001f);

    private static SimVector TransitPoint(PassageGeometry passage, int direction, SimVector point, float radius)
    {
        var entry = direction > 0 ? passage.Start : passage.End;
        var end = direction > 0 ? passage.End : passage.Start;
        var along = passage.Along(point);
        var gate = entry - direction * (radius + 0.2f);
        if ((along - gate) * direction < 0 && MathF.Abs(passage.Across(point) - passage.Middle) > 0.04f)
            return passage.At(gate, passage.Middle);
        return passage.At(end + direction * (2f * radius + 0.6f), passage.Middle);
    }

    private static SimVector WaitingPoint(PassageGeometry passage, Approach entry, float queueDepth,
        Func<SimVector, SimVector, bool> canTraverse)
    {
        var bank = entry.Direction > 0 ? passage.Start : passage.End;
        var along = passage.Along(entry.Position);
        var lateralStep = (passage.High - passage.Low) * 0.5f + 2f * entry.Radius + 0.5f;
        var queueAxis = bank - entry.Direction * (entry.Radius + 2f + queueDepth);
        foreach (var across in new[] { passage.Middle - entry.Direction * lateralStep, passage.Middle + entry.Direction * lateralStep })
        {
            var staged = passage.At(along, across);
            var slot = passage.At(queueAxis, across);
            if (!canTraverse(entry.Position, staged) || !canTraverse(staged, slot))
                continue;
            return MathF.Abs(passage.Across(entry.Position) - across) > 0.05f ? staged : slot;
        }
        return entry.Position;
    }

    private static int Crossing(PassageGeometry passage, SimVector start, IEnumerable<SimVector> route)
    {
        var previous = start;
        var direction = 0;
        var plane = (passage.Start + passage.End) * 0.5f;
        foreach (var point in route)
        {
            var a = passage.Along(previous);
            var b = passage.Along(point);
            if ((a < plane && b >= plane || a > plane && b <= plane) && a != b)
            {
                var across = passage.Across(previous) + (passage.Across(point) - passage.Across(previous)) * ((plane - a) / (b - a));
                if (across >= passage.Low - 0.003f && across <= passage.High + 0.003f)
                    direction = b > a ? 1 : -1;
            }
            previous = point;
        }
        return direction != 0 && (direction > 0 ? passage.Along(previous) >= passage.End : passage.Along(previous) <= passage.Start)
            ? direction : 0;
    }

    internal void Forget(EntityId actor)
    {
        foreach (var reservation in _reservations.Values)
        {
            reservation.Admitted.Remove(actor);
            reservation.Waiting.Remove(actor);
        }
        _steering.Remove(actor);
    }

    internal ImmutableArray<PassageCheckpoint> Capture() => _reservations.Select(pair => new PassageCheckpoint(
        pair.Key, pair.Value.Direction, pair.Value.Issued, pair.Value.Admitted.Values.OrderBy(actor => actor.Actor.Value).ToImmutableArray(),
        pair.Value.Waiting.Values.OrderBy(actor => actor.Actor.Value).ToImmutableArray()))
        .OrderBy(value => value.Geometry.Start).ThenBy(value => value.Geometry.Low)
        .ThenBy(value => value.Geometry.End).ThenBy(value => value.Geometry.High).ThenBy(value => value.Geometry.AlongX).ToImmutableArray();

    internal void Restore(ImmutableArray<PassageCheckpoint> saved, IReadOnlyDictionary<EntityId, SimVector> positions,
        Func<EntityId, bool> isGround)
    {
        foreach (var entry in saved)
        {
            if (entry.Direction is not (-1 or 1) || entry.Issued is < 0 or > BatchSize || entry.Admitted.IsDefault
                || entry.Waiting.IsDefault || !float.IsFinite(entry.Geometry.Start) || !float.IsFinite(entry.Geometry.End)
                || entry.Geometry.End - entry.Geometry.Start < 2f || entry.Geometry.High - entry.Geometry.Low is < 1.5f or > 7f
                || !_reservations.TryAdd(entry.Geometry, new Reservation(entry.Direction) { Issued = entry.Issued }))
                throw new InvalidDataException("Invalid saved passage reservation.");
            var reservation = _reservations[entry.Geometry];
            foreach (var traveler in entry.Admitted)
                if (traveler.Direction != entry.Direction || !positions.ContainsKey(traveler.Actor) || !isGround(traveler.Actor)
                    || !reservation.Admitted.TryAdd(traveler.Actor, traveler))
                    throw new InvalidDataException("Invalid saved passage traveler.");
            foreach (var waiting in entry.Waiting)
                if (waiting.Direction is not (-1 or 1) || !positions.ContainsKey(waiting.Actor) || !isGround(waiting.Actor)
                    || !float.IsFinite(waiting.Destination.X) || !float.IsFinite(waiting.Destination.Z)
                    || reservation.Admitted.ContainsKey(waiting.Actor) || !reservation.Waiting.TryAdd(waiting.Actor, waiting))
                    throw new InvalidDataException("Invalid saved passage queue.");
        }
    }

    private sealed class Reservation(int direction)
    {
        internal int Direction = direction;
        internal int Issued;
        internal readonly Dictionary<EntityId, PassageAdmission> Admitted = [];
        internal readonly Dictionary<EntityId, PassageWaiter> Waiting = [];
    }

    private readonly record struct Approach(EntityId Actor, SimVector Position, int Direction, float Distance, float Radius, SimVector Destination);
}
