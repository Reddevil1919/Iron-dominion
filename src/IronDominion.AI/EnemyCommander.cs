using System.Collections.Immutable;
using IronDominion.Application;
using IronDominion.Domain;

namespace IronDominion.AI;

public sealed partial class EnemyCommander(GameConfiguration configuration)
{
    private const int DecisionInterval = 40;
    private const int AssaultForceSize = 4;
    private const float DefenseRadius = 18f;
    private readonly Dictionary<UnitKind, UnitDefinition> _definitions =
        configuration.Units.ToDictionary(unit => unit.Kind);
    private readonly IReadOnlyDictionary<BuildingKind, ConstructionDefinition> _producerDefinitions =
        configuration.Buildings.Where(building => building.Construction is not null)
            .ToDictionary(building => building.Kind, building => building.Construction!);
    private readonly Dictionary<EntityId, Approach> _approaches = new();
    private (EntityId Unit, EntityId Sector)? _captureOrder;
    private EntityId? _scoutingSector;

    public static bool IsDecisionTick(long tick) => tick > 0 && tick % DecisionInterval == 0;

    public CommanderCheckpoint Capture() => new(_approaches.OrderBy(item => item.Key.Value)
        .Select(item => new ApproachCheckpoint(item.Key, item.Value.Target, item.Value.Position, item.Value.Destination))
        .ToImmutableArray(), _captureOrder?.Unit, _captureOrder?.Sector, _scoutingSector);

    public static EnemyCommander Restore(GameConfiguration configuration, CommanderCheckpoint saved,
        IReadOnlySet<EntityId> units, IReadOnlySet<EntityId> actors, IReadOnlySet<EntityId> sectors)
    {
        if (saved.Approaches.IsDefault || saved.CapturingUnit.HasValue != saved.CapturingSector.HasValue
            || (saved.CapturingUnit is { } unit && !units.Contains(unit))
            || (saved.CapturingSector is { } capture && !sectors.Contains(capture))
            || (saved.ScoutingSector is { } scout && !sectors.Contains(scout)))
            throw new InvalidDataException("Invalid saved AI objectives.");

        var commander = new EnemyCommander(configuration)
        {
            _captureOrder = saved.CapturingUnit is { } capturing ? (capturing, saved.CapturingSector!.Value) : null,
            _scoutingSector = saved.ScoutingSector
        };
        foreach (var approach in saved.Approaches)
        {
            if (!units.Contains(approach.Unit) || !actors.Contains(approach.Target)
                || !float.IsFinite(approach.Position.X) || !float.IsFinite(approach.Position.Z)
                || !float.IsFinite(approach.Destination.X) || !float.IsFinite(approach.Destination.Z)
                || !commander._approaches.TryAdd(approach.Unit, new Approach(approach.Target, approach.Position, approach.Destination)))
                throw new InvalidDataException("Invalid saved AI approach.");
        }
        return commander;
    }

    public void Plan(PlayerObservation world, PlayerCommands commands)
    {
        if (!IsDecisionTick(world.Tick) || world.Player != commands.Player)
            return;

        var producers = world.Buildings.Where(building => (building.Trains is UnitKind.InfantrySquad or UnitKind.Tank)
            && building.Exit is { } exit && commands.IsGroundExitWalkable(exit)).ToArray();
        var headquarters = world.Buildings.FirstOrDefault(building => building.Kind == BuildingKind.Headquarters);
        if (!PlanEconomy(world, commands, headquarters) && !MaintainProducers(world, commands, headquarters, producers) && !ProduceCounter(world, commands, producers))
            Produce(world, commands, producers);
        var clearing = ClearProductionExits(world, commands, world.Economy is null ? producers
            : world.Buildings.Where(building => building.Exit.HasValue && building.IsTraining).ToArray());
        var living = world.Units.Select(unit => unit.Id).ToHashSet();
        foreach (var unit in _approaches.Keys.Where(id => !living.Contains(id)).ToArray())
            _approaches.Remove(unit);

        var threat = headquarters is null ? null : FindThreat(world, headquarters.Position);
        threat ??= producers.Select(producer => FindThreat(world, producer.Exit!.Value)).OfType<EnemyContact>().FirstOrDefault();
        if (threat is not null)
        {
            _captureOrder = null;
            foreach (var unit in world.Units.Where(unit => !clearing.Contains(unit.Id)))
            {
                var target = unit.Kind == UnitKind.MobileAirDefense
                    ? world.Contacts.FirstOrDefault(contact => contact.Kind == EnemyContactKind.Aircraft) : threat;
                if (target is not null)
                    Engage(unit, target, commands);
            }
            return;
        }

        if (configuration.Combat is not null && world.Contacts.FirstOrDefault(contact =>
                contact.Kind == EnemyContactKind.Aircraft) is { } aircraft)
            foreach (var unit in world.Units.Where(unit => unit.Kind == UnitKind.MobileAirDefense && !clearing.Contains(unit.Id)))
                Engage(unit, aircraft, commands);

        var capturing = CaptureNearest(world, commands, clearing);
        var available = world.Units.Where(unit => unit.Id != capturing && !clearing.Contains(unit.Id)
            && unit.Kind is not (UnitKind.MobileAirDefense or UnitKind.SupplyTruck or UnitKind.ConstructionBulldozer)).ToArray();
        if (world.Economy is not null && headquarters is not null && world.BattlefieldBounds is { } map)
        {
            AssaultEconomy(world, headquarters, available, map, commands);
        }
        else if (world.Units.Length >= AssaultForceSize && available.Any(unit => unit.Kind == UnitKind.Tank))
        {
            var target = world.Contacts.FirstOrDefault(contact => contact.Kind == EnemyContactKind.Headquarters);
            if (target is not null)
            {
                foreach (var unit in available)
                    Engage(unit, target, commands);
            }
            else
            {
                Scout(world, headquarters?.Position, available, commands);
            }
        }
    }

    private bool ProduceCounter(PlayerObservation world, PlayerCommands commands, FriendlyBuilding[] producers)
    {
        if (configuration.Combat is not { } profile)
            return false;
        foreach (var kind in new[] { UnitKind.MobileAirDefense, UnitKind.AntiTankSquad })
        {
            var threat = kind == UnitKind.MobileAirDefense
                ? world.Contacts.Any(contact => contact.Kind == EnemyContactKind.Aircraft)
                : world.Contacts.Any(contact => contact.ArmorId is "light_armor" or "heavy_armor");
            if (!threat || !_definitions.TryGetValue(kind, out var definition)
                || world.Credits < definition.Cost || world.Units.Any(unit => unit.Kind == kind))
                continue;
            var kindOfProducer = profile.Units[kind].Producer;
            var producer = producers.FirstOrDefault(building => building.Kind == kindOfProducer && !building.IsTraining);
            if (producer is not null)
            {
                commands.Train(producer.Id, kind);
                return true;
            }
        }
        return false;
    }

    private void Produce(PlayerObservation world, PlayerCommands commands, FriendlyBuilding[] producers)
    {
        var budget = world.Credits;
        foreach (var kind in new[] { UnitKind.Tank, UnitKind.InfantrySquad })
        {
            var cap = kind == UnitKind.Tank ? 2 : 4;
            var cost = _definitions[kind].Cost;
            if (budget < cost || world.Units.Count(unit => unit.Kind == kind) >= cap)
                continue;

            var producer = producers.Where(building => building.Trains == kind && !building.IsTraining)
                .OrderBy(building => building.Kind == BuildingKind.Headquarters).FirstOrDefault();
            if (producers.Any(building => building.Trains == kind && building.IsTraining))
                continue;
            if (producer is null)
                continue;

            commands.Train(producer.Id, kind);
            budget -= cost;
        }
    }

    private static EnemyContact? FindThreat(PlayerObservation world, SimVector position) =>
        world.Contacts.Where(contact => contact.Kind == EnemyContactKind.Unit
            && DistanceSquared(position, contact.Position) <= DefenseRadius * DefenseRadius)
            .MinBy(contact => DistanceSquared(position, contact.Position));

    private EntityId? CaptureNearest(PlayerObservation world, PlayerCommands commands, HashSet<EntityId> clearing)
    {
        var objective = (from unit in world.Units
                         where unit.Kind == UnitKind.InfantrySquad && !clearing.Contains(unit.Id)
                         from sector in world.Sectors
                         where sector.Owner is null || world.Economy is not null && sector.Owner != world.Player
                         orderby DistanceSquared(unit.Position, sector.Position), unit.Id.Value, sector.Id.Value
                         select ((FriendlyUnit Unit, SectorSite Sector)?)(unit, sector)).FirstOrDefault();
        if (objective is not { } capture)
        {
            _captureOrder = null;
            return null;
        }

        var (squad, site) = capture;
        var radius = configuration.CaptureRadiusMeters;
        var order = (squad.Id, site.Id);
        if (_captureOrder != order || (!squad.IsMoving && DistanceSquared(squad.Position, site.Position) > radius * radius))
            commands.Move(squad.Id, site.Position);

        _captureOrder = order;
        _approaches.Remove(squad.Id);
        return squad.Id;
    }

    private void AssaultEconomy(PlayerObservation world, FriendlyBuilding headquarters, FriendlyUnit[] available,
        ConstructionBounds map, PlayerCommands commands)
    {
        var army = available.Where(unit => configuration.Combat!.CanTarget(unit.Kind, TargetDomain.Ground)).ToArray();
        if (army.Length < 3)
            return;

        var target = world.Contacts.Where(contact => contact.Kind is EnemyContactKind.Headquarters
                or EnemyContactKind.Barracks or EnemyContactKind.Structure)
            .OrderBy(contact => contact.Kind != EnemyContactKind.Headquarters)
            .ThenBy(contact => DistanceSquared(contact.Position, army[0].Position)).ThenBy(contact => contact.Id.Value)
            .FirstOrDefault();
        if (target is not null)
        {
            foreach (var unit in army)
                Engage(unit, target, commands);
            return;
        }

        // Sweep the far side of public map bounds. No hidden base coordinates enter the plan.
        const int sweepTicks = 1200;
        var sweep = (int)(world.Tick / sweepTicks % 3);
        var x = headquarters.Position.X < (map.Minimum.X + map.Maximum.X) / 2
            ? map.Maximum.X - (map.Maximum.X - map.Minimum.X) * 0.22f
            : map.Minimum.X + (map.Maximum.X - map.Minimum.X) * 0.22f;
        var z = map.Minimum.Z + (map.Maximum.Z - map.Minimum.Z) * (0.2f + sweep * 0.3f);
        var objective = new SimVector(x, z);
        var newSweep = world.Tick % sweepTicks == 0;
        var scouts = army.Where(unit => (newSweep || !unit.IsMoving && unit.Destination is null)
            && DistanceSquared(unit.Position, objective) > 14 * 14).Select(unit => unit.Id).ToArray();
        if (scouts.Length > 0)
            commands.AttackMove(scouts, objective);
    }

    private void Engage(FriendlyUnit unit, EnemyContact target, PlayerCommands commands)
    {
        var range = _definitions[unit.Kind].AttackRangeMeters;
        if (configuration.Combat is { } profile)
        {
            var domain = target.Kind == EnemyContactKind.Aircraft ? TargetDomain.Air : TargetDomain.Ground;
            if (!profile.CanTarget(unit.Kind, domain))
                return;
            // In economy matches an accepted focus order tracks the target itself.
            if (configuration.Economic is not null)
            {
                if (unit.FocusedTarget == target.Id || _approaches.TryGetValue(unit.Id, out var attempt)
                    && attempt.Target == target.Id && DistanceSquared(attempt.Position, target.Position) < 4
                    && DistanceSquared(attempt.Destination, unit.Position) < 16)
                    return;
                _approaches[unit.Id] = new(target.Id, target.Position, unit.Position);
            }
            else
                _approaches.Remove(unit.Id);
            commands.Attack(unit.Id, target.Id);
            return;
        }
        if (DistanceSquared(unit.Position, target.Position) <= range * range && target.Observers.Contains(unit.Id))
        {
            _approaches.Remove(unit.Id);
            commands.Attack(unit.Id, target.Id);
            return;
        }

        var hasApproach = _approaches.TryGetValue(unit.Id, out var prior)
            && prior.Target == target.Id && prior.Position == target.Position;
        if (hasApproach && unit.IsMoving)
            return;

        var offset = Math.Max(0f, range - 0.5f);
        SimVector[] candidates =
        [
            new(target.Position.X - offset, target.Position.Z),
            new(target.Position.X + offset, target.Position.Z),
            new(target.Position.X, target.Position.Z - offset),
            new(target.Position.X, target.Position.Z + offset)
        ];
        var endpoints = candidates.OrderBy(point => DistanceSquared(unit.Position, point)).ToArray();
        var previous = hasApproach ? Array.IndexOf(endpoints, prior.Destination) : -1;
        var destination = endpoints[(previous + 1) % endpoints.Length];
        commands.Move(unit.Id, destination);
        _approaches[unit.Id] = new Approach(target.Id, target.Position, destination);
    }

    private void Scout(PlayerObservation world, SimVector? basePosition, FriendlyUnit[] units, PlayerCommands commands)
    {
        if (world.Sectors.IsEmpty)
            return;

        var sites = world.Sectors.OrderByDescending(site => DistanceSquared(basePosition ?? default, site.Position))
            .ThenBy(site => site.Id.Value).ToArray();
        var current = Array.FindIndex(sites, site => site.Id == _scoutingSector);
        if (current < 0 || units.All(unit => DistanceSquared(unit.Position, sites[current].Position) <= 1f))
            current = (current + 1) % sites.Length;
        var objective = sites[current];
        var changed = _scoutingSector != objective.Id;
        _scoutingSector = objective.Id;
        foreach (var unit in units)
        {
            var wasApproaching = _approaches.Remove(unit.Id);
            if ((changed || wasApproaching || !unit.IsMoving) && DistanceSquared(unit.Position, objective.Position) > 1f)
                commands.Move(unit.Id, objective.Position);
        }
    }

    private static float DistanceSquared(SimVector first, SimVector second)
    {
        var x = first.X - second.X;
        var z = first.Z - second.Z;
        return x * x + z * z;
    }

    private readonly record struct Approach(EntityId Target, SimVector Position, SimVector Destination);
}
