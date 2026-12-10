using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed partial class UnitCombat
{
    private IReadOnlyList<SimVector>? FindWeaponApproach(Unit attacker, WorldEntity target, UnitMovement movement, long tick)
    {
        var positions = movement.Positions;
        var destination = PositionOf(target, positions);
        foreach (var weapon in _weapons!.Weapons(attacker))
        {
            if ((weapon.Targets & CombatProfile.DomainOf(target)) == 0)
                continue;
            var radius = MathF.Max(weapon.MinimumRange, weapon.MaximumRange - 0.5f);
            var path = movement.FindApproach(positions[attacker.Id], destination, radius,
                point => movement.CanOccupy(attacker, point) && CanFireAdvanced(attacker, target, weapon, point,
                    weapon.MaximumRange * weapon.MaximumRange, positions, tick, requireVisibility: false));
            if (path is not null)
                return path;
        }
        return null;
    }

    private void ResolveWeapons(long tick, IReadOnlyDictionary<EntityId, SimVector> positions,
        List<IGameEvent> events, Dictionary<EntityId, long> damage)
    {
        var system = _weapons!;
        while (system.TryImpact(tick, out var projectile, out var source, out var delayed))
        {
            var target = world.Find(projectile.Target)!;
            var tracking = delayed.ImpactPolicy == ImpactPolicy.TrackTarget && Alive(target.Id);
            var aim = tracking ? PositionOf(target, positions) : projectile.Aim;
            var altitude = tracking && target is Unit air ? air.AltitudeAt(tick) : 0;
            _projectileImpacts++;
            events.Add(new ProjectileImpacted(tick, delayed.DamageType, aim, altitude));
            CollectImpact(source, target, delayed, projectile.Origin, aim, positions, damage);
        }

        foreach (var shooter in _units)
        {
            if (!Alive(shooter.Id))
                continue;

            var weapons = system.Weapons(shooter);
            for (var slot = 0; slot < weapons.Length; slot++)
            {
                var weapon = weapons[slot];
                if (!system.IsReady(shooter.Id, weapon, tick)
                    || FindWeaponTarget(shooter, weapon, positions, tick) is not { } target)
                    continue;

                var origin = positions[shooter.Id];
                var aim = PositionOf(target, positions);
                var altitude = target is Unit air ? air.AltitudeAt(tick) : 0;
                system.Fire(shooter, target, weapon, slot, tick, origin, aim);
                events.Add(new WeaponFired(tick, shooter.Id, target.Id, weapon.Id, weapon.DamageType,
                    origin, aim, altitude, tick + weapon.FlightTicks));
                if (weapon.Delivery == WeaponDelivery.Instant)
                    CollectImpact(shooter, target, weapon, origin, aim, positions, damage);
                else
                    _projectilesLaunched++;
            }
        }
    }

    private WorldEntity? FindWeaponTarget(Unit attacker, WeaponDefinition weapon,
        IReadOnlyDictionary<EntityId, SimVector> positions, long tick)
    {
        _weaponEvaluations++;
        var origin = positions[attacker.Id];
        var nearestDistance = weapon.MaximumRange * weapon.MaximumRange;
        if (OrderedTargets.TryGetValue(attacker.Id, out var focus) && world.Find(focus) is { } ordered
            && (weapon.Targets & CombatProfile.DomainOf(ordered)) != 0)
            return CanFireAdvanced(attacker, ordered, weapon, origin, nearestDistance, positions, tick) ? ordered : null;

        QueryWeaponRadius(origin, weapon.MaximumRange, weapon.Targets, positions);
        WorldEntity? nearest = null;
        foreach (var id in _candidates)
        {
            var target = world.Find(id)!;
            if (!CanFireAdvanced(attacker, target, weapon, origin, nearestDistance, positions, tick))
                continue;
            var distance = DistanceSquared(origin, PositionOf(target, positions));
            if (nearest is null || distance < nearestDistance)
            {
                nearest = target;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    private bool CanFireAdvanced(Unit attacker, WorldEntity target, WeaponDefinition weapon, SimVector origin,
        float maxDistanceSquared, IReadOnlyDictionary<EntityId, SimVector> positions, long tick, bool requireVisibility = true)
    {
        if (target.Owner == attacker.Owner || !Alive(target.Id) || (weapon.Targets & CombatProfile.DomainOf(target)) == 0)
            return false;
        var destination = PositionOf(target, positions);
        var distance = DistanceSquared(origin, destination);
        if (distance > maxDistanceSquared || distance < weapon.MinimumRange * weapon.MinimumRange)
            return false;

        var targetHeight = target is Unit unit ? unit.AltitudeAt(tick) : 0;
        var attackerHeight = attacker.AltitudeAt(tick);
        var hasSight = sight.HasElevatedLineOfSight(origin, destination, target.Id, attackerHeight, targetHeight, weapon.MaximumRange);
        return hasSight && (!requireVisibility || CanSee(attacker, target, positions, tick)
            || CanSeeTarget(attacker.Owner!.Value, target, positions, tick));
    }

    private void QueryWeaponRadius(SimVector origin, float radius, TargetDomain domains,
        IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        SyncSpatial(positions);
        var layers = (domains & TargetDomain.Ground) != 0 ? SpatialLayer.Ground : 0;
        if ((domains & TargetDomain.Air) != 0)
            layers |= SpatialLayer.Airborne;
        _spatial.QueryRadius(origin, radius, layers, _candidates);
        _spatialCandidates += _candidates.Count;
    }

    private void CollectImpact(Unit attacker, WorldEntity original, WeaponDefinition weapon,
        SimVector origin, SimVector aim, IReadOnlyDictionary<EntityId, SimVector> positions,
        Dictionary<EntityId, long> damage)
    {
        if (weapon.SplashRadius == 0)
        {
            if (Alive(original.Id) && PositionOf(original, positions) == aim)
                AddWeaponDamage(original, weapon, origin, positions, 1, damage);
            return;
        }

        QueryWeaponRadius(aim, weapon.SplashRadius, weapon.Targets, positions);
        foreach (var id in _candidates)
        {
            var target = world.Find(id)!;
            if (target.Owner == attacker.Owner || !Alive(id))
                continue;
            var distance = MathF.Sqrt(DistanceSquared(aim, PositionOf(target, positions)));
            var scale = 1 - (1 - weapon.EdgeMultiplier) * (decimal)Math.Clamp(distance / weapon.SplashRadius, 0, 1);
            AddWeaponDamage(target, weapon, origin, positions, scale, damage);
        }
    }

    private void AddWeaponDamage(WorldEntity target, WeaponDefinition weapon, SimVector origin,
        IReadOnlyDictionary<EntityId, SimVector> positions, decimal scale, Dictionary<EntityId, long> damage)
    {
        var armor = configuration.Combat!.ArmorOf(target).Against(weapon.DamageType);
        var cover = target is Unit unit && CoverZone.Protects(world.CoverZones, unit, positions[unit.Id], origin)
            ? configuration.InfantryCoverMultiplier : 1;
        var amount = DamageResolver.Resolve(weapon.Damage, armor, cover, scale);
        if (amount > 0)
            damage[target.Id] = damage.GetValueOrDefault(target.Id) + amount;
    }
}
