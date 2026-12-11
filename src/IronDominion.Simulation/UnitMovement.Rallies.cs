using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

public readonly record struct PendingRally(EntityId Unit, EntityId Producer, SimVector Exit, SimVector Destination,
    long Deadline, long RetryTick);

internal sealed partial class UnitMovement
{
    private const int RallyLifetime = 100;
    private const int RallyRetryInterval = 10;
    private readonly Dictionary<EntityId, PendingRally> _rallyRequests = [];

    internal void DispatchRally(Unit unit, Building producer, SimVector exit, SimVector destination, long tick)
    {
        var result = TryDispatchRally(unit, exit, destination);
        if (result != MoveActorStatus.Accepted)
            _rallyRequests[unit.Id] = new(unit.Id, producer.Id, exit, destination, tick + RallyLifetime,
                tick + (result == MoveActorStatus.Deferred ? 1 : RallyRetryInterval));
    }

    internal void AdvanceRallies(long tick, List<IGameEvent> events)
    {
        if (_rallyRequests.Count == 0)
            return;
        foreach (var pending in _rallyRequests.Values.OrderBy(order => order.Deadline).ThenBy(order => order.Unit.Value).ToArray())
        {
            if (tick < pending.RetryTick)
                continue;
            var unit = (Unit)entities.Find(pending.Unit)!;
            if (tick < pending.Deadline)
            {
                var result = TryDispatchRally(unit, pending.Exit, pending.Destination);
                if (result == MoveActorStatus.Accepted)
                    _rallyRequests.Remove(unit.Id);
                else
                    _rallyRequests[unit.Id] = pending with { RetryTick = tick +
                        (result == MoveActorStatus.Deferred ? 1 : RallyRetryInterval) };
                continue;
            }

            // A failed rally may still leave the producer usable. Search away from the exit once.
            var route = TryDispatchRally(unit, pending.Exit, ClearingPoint(pending.Exit, pending.Destination));
            if (route == MoveActorStatus.Deferred && tick < pending.Deadline + RallyRetryInterval)
            {
                _rallyRequests[unit.Id] = pending with { RetryTick = tick + 1 };
                continue;
            }
            _rallyRequests.Remove(unit.Id);
            events.Add(new RallyDispatchFailed(tick, unit.Owner!.Value, pending.Producer, pending.Unit));
        }
    }

    private static SimVector ClearingPoint(SimVector exit, SimVector destination)
    {
        var dx = destination.X - exit.X;
        var dz = destination.Z - exit.Z;
        var scale = (ProductionRules.ExitClearance + 2f) / MathF.Max(0.01f, MathF.Sqrt(dx * dx + dz * dz));
        return new(exit.X + dx * scale, exit.Z + dz * scale);
    }

    internal void CancelRally(EntityId unit) => _rallyRequests.Remove(unit);

    internal void CancelRalliesFrom(EntityId producer)
    {
        foreach (var pending in _rallyRequests.Values.Where(order => order.Producer == producer).ToArray())
            _rallyRequests.Remove(pending.Unit);
    }

    internal ImmutableArray<PendingRally>? CaptureRallies() => _rallyRequests.Count == 0 ? null
        : _rallyRequests.Values.OrderBy(rally => rally.Unit.Value).ToImmutableArray();

    internal void RestoreRallies(ImmutableArray<PendingRally>? rallies, IReadOnlyDictionary<EntityId, int> health, long tick)
    {
        if (rallies is not { } saved)
            return;
        if (saved.IsDefault || configuration.Economic is null)
            throw new InvalidDataException("Saved rallies require the economy profile.");
        foreach (var rally in saved)
            if (!Positions.ContainsKey(rally.Unit) || IsMoving(rally.Unit) || entities.Find(rally.Unit) is not Unit unit
                || entities.Find(rally.Producer) is not Building producer || health.GetValueOrDefault(producer.Id) <= 0
                || unit.Owner != producer.Owner || producer.ProductionExit != rally.Exit
                || entities.Construction?.Bounds.Contains(rally.Destination) != true
                || ProductionRules.IsInsideExit(rally.Exit, rally.Destination) || rally.Deadline <= tick - RallyRetryInterval
                || rally.Deadline > tick + RallyLifetime || rally.RetryTick <= tick || rally.RetryTick > tick + RallyRetryInterval
                || !_rallyRequests.TryAdd(rally.Unit, rally))
                throw new InvalidDataException("Invalid saved rally request.");
    }
}
