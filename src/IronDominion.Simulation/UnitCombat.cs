using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed partial class UnitCombat(
    WorldEntities world,
    GameConfiguration configuration,
    ILineOfSightService sight)
{
    private readonly WeaponSystem? _weapons = configuration.Combat is { } profile ? new(profile, world) : null;
    private long _weaponEvaluations, _spatialCandidates, _projectilesLaunched, _projectileImpacts;
    public CombatMetrics Metrics => new(_weaponEvaluations, _spatialCandidates, _projectilesLaunched, _projectileImpacts);

    private static readonly CommandResult Accepted = new(true, null);

    private readonly List<Unit> _units = world.Units.OrderBy(unit => unit.Id.Value).ToList();
    private readonly List<WorldEntity> _targets = world.Units.Cast<WorldEntity>().Concat(world.Buildings)
        .OrderBy(entity => entity.Id.Value).ToList();
    private readonly Dictionary<UnitKind, UnitDefinition> _definitions = configuration.Units.ToDictionary(unit => unit.Kind);
    private readonly Dictionary<EntityId, long> _nextShot = new();
    private readonly SpatialIndex _spatial = new(world.SpatialCellSize);
    private readonly List<EntityId> _candidates = [];
    private IReadOnlyDictionary<EntityId, SimVector>? _indexedPositions;

    public ImmutableDictionary<EntityId, EntityId> OrderedTargets { get; private set; } =
        ImmutableDictionary<EntityId, EntityId>.Empty;

    public ImmutableDictionary<EntityId, int> Health { get; private set; } = InitialHealth(world);

    public ImmutableDictionary<EntityId, long> Suppression { get; private set; } = ImmutableDictionary<EntityId, long>.Empty;

    public bool IsSuppressed(EntityId id, long tick) =>
        Suppression.TryGetValue(id, out var through) && tick <= through;

    public static ImmutableDictionary<EntityId, int> InitialHealth(WorldEntities world) =>
        world.Units.Select(unit => (unit.Id, unit.HitPoints))
            .Concat(world.Buildings.Select(building => (building.Id, building.HitPoints)))
            .ToImmutableDictionary(entity => entity.Id, entity => entity.HitPoints);

    public EntityId? FocusedTarget(EntityId id) => OrderedTargets.TryGetValue(id, out var target) ? target : null;

    public long? NextShot(EntityId id) => _nextShot.TryGetValue(id, out var tick) ? tick : null;

    public CombatCheckpoint? CaptureWeapons() => _weapons?.Capture();

    public void Restore(ImmutableArray<UnitCheckpoint> units, ImmutableArray<BuildingCheckpoint> buildings,
        CombatCheckpoint? combat, long tick)
    {
        Health = units.Select(unit => (unit.Id, unit.HitPoints)).Concat(buildings.Select(building => (building.Id, building.HitPoints)))
            .ToImmutableDictionary(actor => actor.Id, actor => actor.HitPoints);
        Suppression = units.Where(unit => unit.SuppressedThrough.HasValue)
            .ToImmutableDictionary(unit => unit.Id, unit => unit.SuppressedThrough!.Value);
        foreach (var unit in units)
        {
            if (unit.FocusedTarget is { } target)
                OrderedTargets = OrderedTargets.Add(unit.Id, target);
            if (unit.NextShot is { } ready)
                _nextShot.Add(unit.Id, ready);
        }
        if ((_weapons is null) != (combat is null))
            throw new InvalidDataException("Saved weapon state requires its original combat profile.");
        if (combat is not null)
            _weapons!.Restore(combat, tick, Health);
    }

    public void Register(Building building)
    {
        _targets.Add(building);
        if (_indexedPositions is not null)
            _spatial.Insert(building.Id, building.Position, SpatialLayer.Ground);
        Health = Health.Add(building.Id, building.HitPoints);
    }

    public void Register(Unit unit)
    {
        // Spawn IDs are greater than the existing IDs, so appending preserves combat order.
        _units.Add(unit);
        _targets.Add(unit);
        Health = Health.Add(unit.Id, unit.HitPoints);
    }

    public CommandResult OrderAttack(AttackCommand command, UnitMovement movement, long tick)
    {
        var positions = movement.Positions;
        if (world.Find(command.Target) is not { Owner: { } owner } target
            || owner == command.Player || !Alive(target.Id) || _weapons is null && target is Unit air && air.Kind.IsAirborne())
            return new(false, "invalid_target");

        if (!CanSeeTarget(command.Player, target, positions, tick))
            return new(false, "target_not_visible");

        if (_weapons is not null && command.Units.Any(id =>
                !configuration.Combat!.CanTarget(((Unit)world.Find(id)!).Kind, CombatProfile.DomainOf(target))))
            return new(false, "incompatible_target_domain");

        if (configuration.Formations is not null)
            return OrderAdvancedApproach(command, target, movement, tick);

        var approaches = command.Units.Distinct().OrderBy(id => id.Value)
            .Select(id => (Id: id, Path: FindApproach((Unit)world.Find(id)!, target, movement, tick)))
            .ToArray();
        if (approaches.All(approach => approach.Path is null))
            return new(false, "no_firing_position");

        foreach (var (id, path) in approaches)
        {
            OrderedTargets = OrderedTargets.SetItem(id, target.Id);
            movement.CancelPendingMove(id);
            movement.SetApproach(id, path);
        }

        return Accepted;
    }

    public void UpdateApproaches(UnitMovement movement, long tick, List<IGameEvent> events)
    {
        if (OrderedTargets.Count == 0)
            return;

        var positions = movement.Positions;
        var start = configuration.Formations is not null && _units.Count > 0 ? (int)(tick % _units.Count) : 0;
        for (var offset = 0; offset < _units.Count; offset++)
        {
            var unit = _units[(offset + start) % _units.Count];
            if (!OrderedTargets.TryGetValue(unit.Id, out var id))
                continue;

            var target = world.Find(id)!;
            if (CanApproachShot(unit, target, positions[unit.Id], positions, tick, requireVisibility: true))
            {
                _attackRecovery.Remove(unit.Id);
                movement.Stop(unit.Id);
                continue;
            }

            if (!Alive(id) || !CanSeeTarget(unit.Owner!.Value, target, positions, tick))
            {
                OrderedTargets = OrderedTargets.Remove(unit.Id);
                _attackRecovery.Remove(unit.Id);
                movement.Stop(unit.Id);
                continue;
            }

            if (configuration.Formations is not null)
            {
                UpdateAdvancedApproach(unit, target, movement, tick, events);
                continue;
            }

            // Retain valid routes and limit path requests for moving or unreachable targets.
            if (tick % configuration.TickRate == 0
                && (movement.RouteDestination(unit.Id) is not { } destination
                    || !movement.CanOccupy(unit, destination)
                    || !CanApproachShot(unit, target, destination, positions, tick)))
                movement.SetApproach(unit.Id, FindApproach(unit, target, movement, tick));
        }
    }

    private IReadOnlyList<SimVector>? FindApproach(Unit attacker, WorldEntity target, UnitMovement movement, long tick)
    {
        var positions = movement.Positions;
        var origin = positions[attacker.Id];
        if (CanApproachShot(attacker, target, origin, positions, tick, requireVisibility: true))
            return [];
        if (_weapons is not null)
            return FindWeaponApproach(attacker, target, movement, tick);

        var range = _definitions[attacker.Kind].AttackRangeMeters;
        return movement.FindApproach(origin, PositionOf(target, positions), MathF.Max(0f, range - 0.5f),
            destination => movement.CanOccupy(attacker, destination)
                && CanApproachShot(attacker, target, destination, positions, tick));
    }

    private bool CanApproachShot(Unit attacker, WorldEntity target, SimVector origin,
        IReadOnlyDictionary<EntityId, SimVector> positions, long tick, bool requireVisibility = false)
    {
        if (_weapons is not null)
            return _weapons.Weapons(attacker).Any(weapon => CanFireAdvanced(attacker, target, weapon, origin,
                weapon.MaximumRange * weapon.MaximumRange, positions, tick, requireVisibility));
        var range = _definitions[attacker.Kind].AttackRangeMeters;
        return CanFireAt(attacker, target, origin, range * range, positions);
    }

    public ImmutableArray<EnemyContact> ObserveEnemies(PlayerId player, IReadOnlyDictionary<EntityId, SimVector> positions, long tick)
    {
        var ownUnits = LivingUnits(player).ToArray();
        if (ownUnits.Length == 0)
            return [];

        var contacts = ImmutableArray.CreateBuilder<EnemyContact>();
        foreach (var target in _targets)
        {
            if (target.Owner == player || !Alive(target.Id))
                continue;

            var observers = ownUnits.Where(unit => CanSee(unit, target, positions, tick))
                .Select(unit => unit.Id).ToImmutableArray();
            if (observers.IsEmpty)
                continue;

            var kind = target switch
            {
                Building { Kind: BuildingKind.Headquarters } => EnemyContactKind.Headquarters,
                Building { Kind: BuildingKind.Barracks } => EnemyContactKind.Barracks,
                Building => EnemyContactKind.Structure,
                Unit unit when unit.Kind.IsAirborne() => EnemyContactKind.Aircraft,
                _ => EnemyContactKind.Unit
            };
            contacts.Add(new EnemyContact(target.Id, kind, PositionOf(target, positions), observers, configuration.Combat?.ArmorOf(target).Id));
        }

        return contacts.ToImmutable();
    }

    private IEnumerable<Unit> LivingUnits(PlayerId player) =>
        _units.Where(unit => unit.Owner == player && Alive(unit.Id));

    public bool SeesResource(PlayerId player, SimVector point, IReadOnlyDictionary<EntityId, SimVector> positions, long tick)
    {
        foreach (var unit in LivingUnits(player))
        {
            var origin = positions[unit.Id];
            var range = _definitions[unit.Kind].VisionRangeMeters ?? 42f;
            if (DistanceSquared(origin, point) <= range * range
                && sight.HasElevatedLineOfSight(origin, point, default, unit.AltitudeAt(tick), 0, range))
                return true;
        }
        return false;
    }

    private bool CanSeeTarget(PlayerId player, WorldEntity target, IReadOnlyDictionary<EntityId, SimVector> positions, long tick) =>
        LivingUnits(player).Any(unit => CanSee(unit, target, positions, tick));

    private bool CanSee(Unit observer, WorldEntity target, IReadOnlyDictionary<EntityId, SimVector> positions, long tick)
    {
        var origin = positions[observer.Id];
        var destination = PositionOf(target, positions);
        var range = _definitions[observer.Kind].VisionRangeMeters;
        var sourceHeight = observer.AltitudeAt(tick);
        var targetHeight = target is Unit unit ? unit.AltitudeAt(tick) : 0;
        if (range is { } limit && DistanceSquared(origin, destination) > limit * limit)
            return false;
        return range.HasValue || sourceHeight > 0 || targetHeight > 0
            ? sight.HasElevatedLineOfSight(origin, destination, target.Id, sourceHeight, targetHeight, range)
            : sight.HasLineOfSight(origin, destination, target.Id);
    }

    public void CancelOrders(IEnumerable<EntityId> units)
    {
        foreach (var id in units)
        {
            OrderedTargets = OrderedTargets.Remove(id);
            _attackRecovery.Remove(id);
        }
    }

    public int RestoreTankHealth(Unit tank, int amount)
    {
        var current = Health[tank.Id];
        if (current == 0)
            return 0;

        var restored = Math.Min(tank.HitPoints - current, amount);
        if (restored > 0)
            Health = Health.SetItem(tank.Id, current + restored);
        return restored;
    }

    public void Resolve(long tick, IReadOnlyDictionary<EntityId, SimVector> positions,
        List<IGameEvent> events, UnitMovement movement)
    {
        var damage = new Dictionary<EntityId, long>();
        if (_weapons is not null)
            ResolveWeapons(tick, positions, events, damage);
        else
            ResolveLegacy(tick, positions, events, damage);

        ApplyDamage(tick, events, movement, damage);
    }

    private void ResolveLegacy(long tick, IReadOnlyDictionary<EntityId, SimVector> positions,
        List<IGameEvent> events, Dictionary<EntityId, long> damage)
    {
        foreach (var attacker in _units)
        {
            if (!Alive(attacker.Id) || _nextShot.GetValueOrDefault(attacker.Id) > tick)
                continue;

            var definition = _definitions[attacker.Kind];
            var target = FindTarget(attacker, definition.AttackRangeMeters, positions);
            if (target is null)
                continue;

            _nextShot[attacker.Id] = tick + definition.CooldownTicks;
            events.Add(new ShotFired(tick, attacker.Id, target.Id));
            damage[target.Id] = damage.GetValueOrDefault(target.Id) + DamagePerShot(definition, target, positions[attacker.Id], positions);
        }

    }

    private void ApplyDamage(long tick, List<IGameEvent> events, UnitMovement movement, Dictionary<EntityId, long> damage)
    {
        if (damage.Count == 0)
            return;

        var health = Health.ToBuilder();
        var suppression = Suppression.ToBuilder();
        foreach (var (id, amount) in damage.OrderBy(hit => hit.Key.Value))
        {
            var applied = (int)Math.Min(health[id], amount);
            if (applied == 0)
                continue;

            health[id] -= applied;
            events.Add(new EntityDamaged(tick, id, applied, health[id]));
            if (health[id] == 0)
            {
                events.Add(new EntityDestroyed(tick, id));
                OrderedTargets = OrderedTargets.Remove(id);
                _attackRecovery.Remove(id);
                _nextShot.Remove(id);
                if (_weapons is not null && world.Find(id) is Unit casualty)
                    _weapons.Remove(casualty);
                suppression.Remove(id);
                movement.Remove(id);
                _spatial.Remove(id);
            }
            else if (configuration.Suppression is { } rules && world.Find(id) is Unit unit && unit.Kind.UsesCover())
            {
                suppression[id] = checked(tick + rules.DurationTicks);
            }
        }

        Health = health.ToImmutable();
        Suppression = suppression.ToImmutable();
    }

    private int DamagePerShot(UnitDefinition definition, WorldEntity target, SimVector origin,
        IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        if (target is Unit unit && CoverZone.Protects(world.CoverZones, unit, positions[unit.Id], origin))
        {
            return DamageResolver.Resolve(definition.DamagePerShot, 1, configuration.InfantryCoverMultiplier);
        }

        return definition.DamagePerShot;
    }

    public bool HasTargetInRange(EntityId id, IReadOnlyDictionary<EntityId, SimVector> positions, long tick)
    {
        var unit = (Unit)world.Find(id)!;
        if (_weapons is not null)
            return _weapons.Weapons(unit).Any(weapon => FindWeaponTarget(unit, weapon, positions, tick) is not null);
        return FindTarget(unit, _definitions[unit.Kind].AttackRangeMeters, positions) is not null;
    }

    private WorldEntity? FindTarget(Unit attacker, float range, IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        if (!attacker.Kind.CanAttack())
            return null;

        _weaponEvaluations++;
        var origin = positions[attacker.Id];
        var maxDistanceSquared = range * range;
        if (OrderedTargets.TryGetValue(attacker.Id, out var id) && world.Find(id) is { } ordered)
            return CanFireAt(attacker, ordered, origin, maxDistanceSquared, positions) ? ordered : null;

        SyncSpatial(positions);
        _spatial.QueryRadius(origin, range, SpatialLayer.Ground, _candidates);
        _spatialCandidates += _candidates.Count;
        WorldEntity? nearest = null;
        var nearestDistance = maxDistanceSquared;
        foreach (var candidateId in _candidates)
        {
            var candidate = world.Find(candidateId)!;
            if (!CanFireAt(attacker, candidate, origin, nearestDistance, positions))
                continue;

            var distance = DistanceSquared(origin, PositionOf(candidate, positions));
            if (nearest is null || distance < nearestDistance)
            {
                nearest = candidate;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private void SyncSpatial(IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        if (ReferenceEquals(_indexedPositions, positions))
            return;

        if (_indexedPositions is null)
            foreach (var building in world.Buildings)
                if (Alive(building.Id))
                    _spatial.Insert(building.Id, building.Position, SpatialLayer.Ground);

        foreach (var unit in _units)
        {
            if (Alive(unit.Id) && positions.TryGetValue(unit.Id, out var position)
                && !_spatial.Move(unit.Id, position))
                _spatial.Insert(unit.Id, position, unit.Kind.IsAirborne() ? SpatialLayer.Airborne : SpatialLayer.Ground);
        }
        _indexedPositions = positions;
    }

    private bool CanFireAt(Unit attacker, WorldEntity target, SimVector origin,
        float maxDistanceSquared, IReadOnlyDictionary<EntityId, SimVector> positions)
    {
        if (target.Owner is not { } owner || owner == attacker.Owner || !Alive(target.Id)
            || (target is Unit air && air.Kind.IsAirborne()))
            return false;

        var destination = PositionOf(target, positions);
        return DistanceSquared(origin, destination) <= maxDistanceSquared
               && sight.HasLineOfSight(origin, destination, target.Id);
    }

    private bool Alive(EntityId id) => Health.GetValueOrDefault(id) > 0;

    private static SimVector PositionOf(WorldEntity entity, IReadOnlyDictionary<EntityId, SimVector> positions) =>
        entity is Unit ? positions[entity.Id] : entity.Position;

    private static float DistanceSquared(SimVector first, SimVector second)
    {
        var x = second.X - first.X;
        var z = second.Z - first.Z;
        return x * x + z * z;
    }
}
