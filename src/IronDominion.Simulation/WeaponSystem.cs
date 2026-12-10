using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

public readonly record struct WeaponState(EntityId Shooter, string WeaponId, long ReadyTick);
public readonly record struct ProjectileState(long LaunchTick, long ImpactTick, EntityId Shooter,
    EntityId Target, string WeaponId, SimVector Origin, SimVector Aim);
public sealed record CombatCheckpoint(ImmutableArray<WeaponState> Weapons, ImmutableArray<ProjectileState> Projectiles);
public readonly record struct CombatMetrics(long WeaponEvaluations, long SpatialCandidates,
    long ProjectilesLaunched, long ProjectileImpacts);

internal sealed class WeaponSystem(CombatProfile profile, WorldEntities world)
{
    private readonly Dictionary<(EntityId Shooter, string Weapon), long> _ready = new();
    private readonly PriorityQueue<ProjectileState, (long Tick, int Shooter, int Slot)> _pending = new();

    public ImmutableArray<WeaponDefinition> Weapons(Unit unit) => profile.Units[unit.Kind].Weapons;

    public bool IsReady(EntityId shooter, WeaponDefinition weapon, long tick) =>
        _ready.GetValueOrDefault((shooter, weapon.Id)) <= tick;

    public void Fire(Unit shooter, WorldEntity target, WeaponDefinition weapon, int slot, long tick,
        SimVector origin, SimVector aim)
    {
        _ready[(shooter.Id, weapon.Id)] = checked(tick + weapon.CooldownTicks);
        if (weapon.Delivery == WeaponDelivery.Delayed)
        {
            var projectile = new ProjectileState(tick, checked(tick + weapon.FlightTicks), shooter.Id, target.Id,
                weapon.Id, origin, aim);
            _pending.Enqueue(projectile, (projectile.ImpactTick, shooter.Id.Value, slot));
        }
    }

    public void Remove(Unit unit)
    {
        foreach (var weapon in Weapons(unit))
            _ready.Remove((unit.Id, weapon.Id));
    }

    public bool TryImpact(long tick, out ProjectileState projectile, out Unit shooter, out WeaponDefinition weapon)
    {
        if (_pending.TryPeek(out projectile, out var priority) && priority.Tick <= tick)
        {
            _pending.Dequeue();
            shooter = (Unit)world.Find(projectile.Shooter)!;
            weapon = Weapons(shooter)[priority.Slot];
            return true;
        }

        shooter = null!;
        weapon = null!;
        return false;
    }

    public CombatCheckpoint Capture() => new(_ready.OrderBy(item => item.Key.Shooter.Value)
        .ThenBy(item => item.Key.Weapon, StringComparer.Ordinal)
        .Select(item => new WeaponState(item.Key.Shooter, item.Key.Weapon, item.Value)).ToImmutableArray(),
        _pending.UnorderedItems.OrderBy(item => item.Priority).Select(item => item.Element).ToImmutableArray());

    public void Restore(CombatCheckpoint saved, long tick, IReadOnlyDictionary<EntityId, int> health)
    {
        if (saved.Weapons.IsDefault || saved.Projectiles.IsDefault)
            throw new InvalidDataException("Saved advanced combat state is incomplete.");

        foreach (var state in saved.Weapons)
        {
            if (world.Find(state.Shooter) is not Unit shooter || health[state.Shooter] <= 0
                || Weapons(shooter).FirstOrDefault(weapon => weapon.Id == state.WeaponId) is not { } definition
                || state.ReadyTick <= definition.CooldownTicks || state.ReadyTick > tick + definition.CooldownTicks
                || !_ready.TryAdd((state.Shooter, state.WeaponId), state.ReadyTick))
                throw new InvalidDataException("Invalid or duplicate saved weapon cooldown.");
        }

        var impacts = new HashSet<(long, int, int)>();
        foreach (var projectile in saved.Projectiles)
        {
            if (world.Find(projectile.Shooter) is not Unit shooter
                || world.Find(projectile.Target) is not { } target || target is not (Unit or Building)
                || target.Owner == shooter.Owner
                || (world.Construction is { } map && (!map.Bounds.Contains(projectile.Origin) || !map.Bounds.Contains(projectile.Aim))))
                throw new InvalidDataException("Invalid saved projectile actors.");

            var slot = 0;
            var weapons = Weapons(shooter);
            while (slot < weapons.Length && weapons[slot].Id != projectile.WeaponId)
                slot++;
            var key = (projectile.ImpactTick, shooter.Id.Value, slot);
            if (slot == weapons.Length || weapons[slot].Delivery != WeaponDelivery.Delayed
                || (weapons[slot].Targets & CombatProfile.DomainOf(target)) == 0
                || projectile.LaunchTick <= 0 || projectile.LaunchTick > tick || projectile.ImpactTick <= tick
                || projectile.ImpactTick != projectile.LaunchTick + weapons[slot].FlightTicks
                || health[shooter.Id] > 0 && (!_ready.TryGetValue((shooter.Id, projectile.WeaponId), out var ready)
                    || ready < projectile.LaunchTick + weapons[slot].CooldownTicks)
                || !impacts.Add(key))
                throw new InvalidDataException("Invalid or duplicate saved projectile.");
            _pending.Enqueue(projectile, key);
        }
    }
}
