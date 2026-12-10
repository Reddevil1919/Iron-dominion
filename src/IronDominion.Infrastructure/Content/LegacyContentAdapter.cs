using System.Collections.Immutable;
using System.Collections.Frozen;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Content;

public static class LegacyContentAdapter
{
    public static string Id(UnitKind kind) => kind switch
    {
        UnitKind.InfantrySquad => "rifle",
        UnitKind.Tank => "tank",
        UnitKind.EngineerSquad => "engineer",
        UnitKind.ReconHelicopter => "recon_heli",
        UnitKind.AntiTankSquad => "at_squad",
        UnitKind.MobileAirDefense => "aa_vehicle",
        UnitKind.SupplyTruck => "supply_truck",
        UnitKind.ConstructionBulldozer => "builder",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string Id(BuildingKind kind) => kind switch
    {
        BuildingKind.Headquarters => "headquarters",
        BuildingKind.Barracks => "barracks",
        BuildingKind.TankFactory => "tank_factory",
        BuildingKind.Airport => "airport",
        BuildingKind.ResearchCenter => "research_center",
        BuildingKind.SupplyCenter => "supply_center",
        BuildingKind.PowerPlant => "power_plant",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static readonly ImmutableDictionary<string, UnitKind> UnitKinds =
        Enum.GetValues<UnitKind>().ToImmutableDictionary(Id, kind => kind, StringComparer.Ordinal);
    private static readonly ImmutableDictionary<string, BuildingKind> BuildingKinds =
        Enum.GetValues<BuildingKind>().ToImmutableDictionary(Id, kind => kind, StringComparer.Ordinal);

    public static bool TryUnitKind(string id, out UnitKind kind) => UnitKinds.TryGetValue(id, out kind);
    public static bool TryBuildingKind(string id, out BuildingKind kind) => BuildingKinds.TryGetValue(id, out kind);

    public static GameConfiguration ToGameConfiguration(ContentRegistry registry, FormationRules? formations = null, EconomicRules? economic = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        var rules = registry.Rules;
        // Enum order is part of the historical save fingerprint and HUD order.
        var units = Enum.GetValues<UnitKind>().Where(kind => kind <= UnitKind.ReconHelicopter || registry.UnitsById.ContainsKey(Id(kind)))
            .Select(kind => ProjectUnit(registry, kind)).ToImmutableArray();
        var buildings = Enum.GetValues<BuildingKind>().Where(kind => kind <= BuildingKind.ResearchCenter || registry.BuildingsById.ContainsKey(Id(kind))).Select(kind =>
        {
            var id = Id(kind);
            if (!registry.BuildingsById.TryGetValue(id, out var building))
                throw new InvalidDataException($"Missing depot building '{id}'.");
            return new BuildingDefinition(kind, building.MaxHp, building.Construction);
        }).ToImmutableArray();

        if (!registry.TechnologiesById.TryGetValue("workshop_tooling", out var technology)
            || technology.ProducerId != Id(BuildingKind.ResearchCenter) || !technology.PrerequisiteIds.IsEmpty
            || technology.RepairBonusPerPulse is not { } repairBonus)
            throw new InvalidDataException("Depot technology 'workshop_tooling' requires the research center, a repair bonus and no prerequisites.");

        try
        {
            return new GameConfiguration(GameConfiguration.CurrentSchemaVersion, rules.TickRate, rules.StartingCredits,
                rules.HeadquartersIncomePerSecond, rules.SectorIncomePerSecond, rules.CaptureSeconds,
                rules.CaptureRadiusMeters, rules.InfantryCoverMultiplier, units, buildings, rules.Suppression,
                new WorkshopRules(technology.Cost, technology.DurationTicks, repairBonus),
                registry.SchemaVersion == 3 ? ProjectCombat(registry, units) : null, formations, economic);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid depot configuration: {exception.Message}", exception);
        }
    }

    private static UnitDefinition ProjectUnit(ContentRegistry registry, UnitKind kind)
    {
        var id = Id(kind);
        if (!registry.UnitsById.TryGetValue(id, out var unit))
            throw new InvalidDataException($"Missing depot unit '{id}'.");
        if (registry.SchemaVersion == 2 && (kind > UnitKind.ReconHelicopter || kind.CanAttack() != (unit.WeaponId is not null)))
            throw new InvalidDataException($"Depot unit '{id}' has a weapon incompatible with its legacy role.");
        if (kind.IsAirborne() && (unit.VisionRangeMeters is not > 0 || unit.SpeedMetersPerSecond <= 0))
            throw new InvalidDataException($"Depot aircraft '{id}' requires positive speed and vision.");
        var weaponId = registry.SchemaVersion == 3 ? unit.WeaponIds.FirstOrDefault() : unit.WeaponId;
        var weapon = weaponId is null ? null : registry.WeaponsById[weaponId];
        return new UnitDefinition(kind, unit.MaxHp, unit.Cost, unit.BuildTicks, unit.SpeedMetersPerSecond,
            weapon?.AttackRangeMeters ?? 0, weapon?.DamagePerShot ?? 0, weapon?.CooldownTicks ?? 0, unit.VisionRangeMeters);
    }

    private static CombatProfile ProjectCombat(ContentRegistry registry, ImmutableArray<UnitDefinition> units)
    {
        var armors = registry.Armors.ToDictionary(armor => armor.Id, StringComparer.Ordinal);
        var weapons = registry.Weapons.ToDictionary(weapon => weapon.Id, weapon =>
        {
            var rules = weapon.Combat!;
            return new WeaponDefinition(weapon.Id, rules.DamageType, weapon.DamagePerShot, rules.MinimumRange,
                weapon.AttackRangeMeters, weapon.CooldownTicks, rules.Targets, rules.Delivery, rules.FlightTicks,
                rules.ImpactPolicy, rules.SplashRadius, rules.EdgeMultiplier);
        }, StringComparer.Ordinal);
        return new CombatProfile(registry.Fingerprint, units.ToFrozenDictionary(unit => unit.Kind, unit =>
        {
            var authored = registry.UnitsById[Id(unit.Kind)];
            if (!TryBuildingKind(authored.ProducerId!, out var producer)
                || producer is not (BuildingKind.Barracks or BuildingKind.TankFactory or BuildingKind.Airport or BuildingKind.Headquarters or BuildingKind.SupplyCenter))
                throw new InvalidDataException($"Unit '{authored.Id}' requires an operational producer.");
            return new UnitArmament(armors[authored.ArmorId!], authored.WeaponIds.Select(id => weapons[id]).ToImmutableArray(), producer);
        }), Enum.GetValues<BuildingKind>().Where(kind => registry.BuildingsById.ContainsKey(Id(kind))).ToFrozenDictionary(kind => kind,
            kind => armors[registry.BuildingsById[Id(kind)].ArmorId!]));
    }
}
