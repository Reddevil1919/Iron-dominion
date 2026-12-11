using System.Collections.Immutable;
using System.Numerics;
using IronDominion.Domain;

namespace IronDominion.Simulation;

public readonly record struct AttackRecovery(EntityId Unit, SimVector Aim, int NextCandidate, long RetryTick, long StartedTick, int Fan = 0);
public readonly record struct AttackApproachMetrics(long Paths, long Deferred, long Recovered, long Unreachable);

internal sealed partial class UnitCombat
{
    private const int CandidatesPerWeapon = 48;
    private const int ProbesPerActor = 5;
    private readonly Dictionary<EntityId, AttackRecovery> _attackRecovery = [];
    private long _approachPaths, _approachDeferred, _approachRecovered, _approachUnreachable;

    internal AttackApproachMetrics ApproachMetrics => new(_approachPaths, _approachDeferred, _approachRecovered, _approachUnreachable);

    private enum Search { Located, Pending, Unreachable }

    private CommandResult OrderAdvancedApproach(AttackCommand command, WorldEntity target, UnitMovement movement, long tick)
    {
        var accepted = false;
        foreach (var id in command.Units.Distinct().OrderBy(id => id.Value))
        {
            var actor = (Unit)world.Find(id)!;
            if (FocusedTarget(id) == target.Id)
            {
                accepted = true;
                continue;
            }
            var recovery = new AttackRecovery(id, PositionOf(target, movement.Positions), 0, tick, tick);
            var result = SearchApproach(actor, target, movement, tick, ref recovery, out var path);
            if (result == Search.Unreachable)
            {
                _approachUnreachable++;
                continue;
            }
            accepted = true;
            OrderedTargets = OrderedTargets.SetItem(id, target.Id);
            movement.CancelPendingMove(id);
            movement.SetTrackedApproach(id, path);
            if (result == Search.Pending)
                _attackRecovery[id] = recovery;
            else
                _attackRecovery.Remove(id);
        }
        return accepted ? Accepted : new(false, "no_firing_position");
    }

    private void UpdateAdvancedApproach(Unit actor, WorldEntity target, UnitMovement movement, long tick, List<IGameEvent> events)
    {
        var id = actor.Id;
        var continuing = _attackRecovery.TryGetValue(id, out var recovery);
        if (continuing && tick < recovery.RetryTick)
            return;
        var positions = movement.Positions;
        var aim = PositionOf(target, positions);
        if (!continuing)
        {
            if ((tick + id.Value) % 12 != 0 || movement.RouteDestination(id) is { } endpoint
                && CanApproachShot(actor, target, endpoint, positions, tick))
                return;
            recovery = new AttackRecovery(id, aim, 0, tick, tick);
        }
        else if (DistanceSquared(aim, recovery.Aim) >= 2.25f)
        {
            recovery = recovery with { Aim = aim, NextCandidate = 0 };
        }

        IReadOnlyList<SimVector>? path = null;
        var result = continuing && tick - recovery.StartedTick >= 80 ? Search.Unreachable
            : SearchApproach(actor, target, movement, tick, ref recovery, out path);
        if (result == Search.Pending)
        {
            _attackRecovery[id] = recovery;
            return;
        }

        _attackRecovery.Remove(id);
        if (result == Search.Located)
        {
            if (continuing)
                _approachRecovered++;
            movement.SetTrackedApproach(id, path);
            return;
        }

        OrderedTargets = OrderedTargets.Remove(id);
        movement.Stop(id);
        _approachUnreachable++;
        events.Add(new FiringPositionUnavailable(tick, actor.Owner!.Value, id, target.Id));
    }

    private Search SearchApproach(Unit actor, WorldEntity target, UnitMovement movement, long tick,
        ref AttackRecovery recovery, out IReadOnlyList<SimVector>? path)
    {
        var positions = movement.Positions;
        var origin = positions[actor.Id];
        if (CanApproachShot(actor, target, origin, positions, tick, requireVisibility: true))
        {
            path = [];
            return Search.Located;
        }

        var aim = PositionOf(target, positions);
        var previousDirection = new Vector2(origin.X - recovery.Aim.X, origin.Z - recovery.Aim.Z);
        // Use the ordered aim and a world-aligned fan so the saved cursor stays meaningful while units move.
        var initial = previousDirection.LengthSquared() < 0.0001f ? 0
            : (int)MathF.Round(MathF.Atan2(previousDirection.Y, previousDirection.X) * (8 / MathF.PI));
        if (recovery.NextCandidate == 0)
            recovery = recovery with { Fan = initial };
        var weapons = _weapons!.Weapons(actor);
        var probes = 0;
        path = null;
        for (var index = recovery.NextCandidate; index < weapons.Length * CandidatesPerWeapon; index++)
        {
            var weapon = weapons[index / CandidatesPerWeapon];
            if ((weapon.Targets & CombatProfile.DomainOf(target)) == 0)
                continue;
            var slot = index % CandidatesPerWeapon;
            var ring = slot / 16;
            var angleIndex = slot % 16;
            var offset = angleIndex % 2 == 0 ? -angleIndex / 2 : (angleIndex + 1) / 2;
            var angle = (recovery.Fan + offset) * MathF.PI / 8;
            var radius = weapon.MinimumRange + (weapon.MaximumRange - weapon.MinimumRange)
                * (ring == 0 ? 0.90f : ring == 1 ? 0.66f : 0.96f);
            var candidate = new SimVector(aim.X + MathF.Cos(angle) * radius, aim.Z + MathF.Sin(angle) * radius);
            if (!movement.CanClaimApproach(actor, candidate) || !CanFireAdvanced(actor, target, weapon, candidate,
                weapon.MaximumRange * weapon.MaximumRange, positions, tick, requireVisibility: false))
                continue;
            if (!movement.HasServicePathBudget || probes == ProbesPerActor)
            {
                recovery = recovery with { NextCandidate = index, RetryTick = tick + 1 };
                _approachDeferred++;
                return Search.Pending;
            }

            probes++;
            _approachPaths++;
            if (movement.RequestApproachRoute(origin, candidate) is { } route)
            {
                path = route;
                return Search.Located;
            }
        }
        return Search.Unreachable;
    }

    internal ImmutableArray<AttackRecovery>? CaptureAttackRecovery() => _attackRecovery.Count == 0 ? null
        : _attackRecovery.Values.OrderBy(state => state.Unit.Value).ToImmutableArray();

    internal void RestoreAttackRecovery(ImmutableArray<AttackRecovery>? states, long tick)
    {
        if (states is not { } saved)
            return;
        if (saved.IsDefault || configuration.Formations is null)
            throw new InvalidDataException("Invalid saved firing position searches.");
        foreach (var state in saved)
            if (world.Find(state.Unit) is not Unit actor || !Alive(state.Unit) || !OrderedTargets.ContainsKey(state.Unit)
                || state.RetryTick < 1 || state.RetryTick > tick + 1 || state.StartedTick < 1 || state.StartedTick > tick
                || state.StartedTick < tick - 80 || !float.IsFinite(state.Aim.X) || !float.IsFinite(state.Aim.Z)
                || state.NextCandidate < 0 || state.NextCandidate >= _weapons!.Weapons(actor).Length * CandidatesPerWeapon
                || state.Fan is < -8 or > 8 || !_attackRecovery.TryAdd(state.Unit, state))
                throw new InvalidDataException("Invalid saved firing position search.");
    }
}
