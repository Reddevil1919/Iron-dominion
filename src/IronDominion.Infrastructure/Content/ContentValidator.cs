using System.Collections.Immutable;
using System.Text.RegularExpressions;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Content;

internal static partial class ContentValidator
{
    public static void Validate(ContentDocument document)
    {
        var units = Index(document.Units, item => item.Id, "units");
        var buildings = Index(document.Buildings, item => item.Id, "buildings");
        var weapons = Index(document.Weapons, item => item.Id, "weapons");
        var advanced = document.SchemaVersion == 3;
        var armors = advanced ? Index(document.Armors, item => item.Id, "armors") : [];
        if (!advanced && !document.Armors.IsDefault)
            Fail("armors", "requires content format 3");
        foreach (var armor in advanced ? document.Armors : [])
            foreach (var damage in Enum.GetValues<DamageType>())
                if (armor.Against(damage) is < 0 or > 10)
                    Fail($"armors.{armor.Id}", "damage multipliers must be between zero and ten");
        var technologies = Index(document.Technologies, item => item.Id, "technologies");
        Index(document.Factions, item => item.Id, "factions");
        var rules = document.Rules;
        if (rules.TickRate != GameConfiguration.FixedTickRate)
            Fail("rules.tickRate", $"expected {GameConfiguration.FixedTickRate} Hz");
        Nonnegative(rules.StartingCredits, "rules.startingCredits");
        Nonnegative(rules.HeadquartersIncomePerSecond, "rules.headquartersIncomePerSecond");
        Nonnegative(rules.SectorIncomePerSecond, "rules.sectorIncomePerSecond");
        if (rules.CaptureSeconds < 0 || rules.CaptureSeconds > int.MaxValue / GameConfiguration.FixedTickRate)
            Fail("rules.captureSeconds", "must fit the nonnegative tick range");
        Nonnegative(rules.CaptureRadiusMeters, "rules.captureRadiusMeters");
        if (rules.InfantryCoverMultiplier is < 0 or > 1)
            Fail("rules.infantryCoverMultiplier", "must be between zero and one");

        foreach (var unit in document.Units)
        {
            var path = $"units.{unit.Id}";
            Positive(unit.MaxHp, $"{path}.maxHp");
            Nonnegative(unit.Cost, $"{path}.cost");
            Nonnegative(unit.BuildTicks, $"{path}.buildTicks");
            Nonnegative(unit.SpeedMetersPerSecond, $"{path}.speedMetersPerSecond");
            if (unit.VisionRangeMeters is { } vision)
                Nonnegative(vision, $"{path}.visionRangeMeters");
            if (advanced)
            {
                if (unit.WeaponId is not null || unit.ArmorId is null || unit.ProducerId is null)
                    Fail(path, "requires armorId, producerId and weaponIds instead of weaponId");
                Reference(unit.ArmorId!, armors, $"{path}.armorId");
                Reference(unit.ProducerId!, buildings, $"{path}.producerId");
                References(unit.WeaponIds, weapons, $"{path}.weaponIds");
            }
            else if (unit.ArmorId is not null || !unit.WeaponIds.IsDefault || unit.ProducerId is not null)
                Fail(path, "advanced unit fields require content format 3");
            if (unit.WeaponId is { } weapon)
                Reference(weapon, weapons, $"{path}.weaponId");
        }

        foreach (var building in document.Buildings)
        {
            var path = $"buildings.{building.Id}";
            if (advanced || building.ArmorId is not null)
                Reference(building.ArmorId ?? "", armors, $"{path}.armorId");
            Positive(building.MaxHp, $"{path}.maxHp");
            Nonnegative(building.Construction.Cost, $"{path}.construction.cost");
            Positive(building.Construction.BuildTicks, $"{path}.construction.buildTicks");
            Positive(building.Construction.Width, $"{path}.construction.width");
            Positive(building.Construction.Depth, $"{path}.construction.depth");
        }

        foreach (var weapon in document.Weapons)
        {
            var path = $"weapons.{weapon.Id}";
            Positive(weapon.AttackRangeMeters, $"{path}.attackRangeMeters");
            Positive(weapon.DamagePerShot, $"{path}.damagePerShot");
            Positive(weapon.CooldownTicks, $"{path}.cooldownTicks");
            if ((weapon.Combat is not null) != advanced)
                Fail(path, "combat rules are required in format 3 only");
            if (weapon.Combat is { } combat)
            {
                Nonnegative(combat.MinimumRange, $"{path}.combat.minimumRange");
                Nonnegative(combat.SplashRadius, $"{path}.combat.splashRadius");
                if (combat.MinimumRange > weapon.AttackRangeMeters || weapon.AttackRangeMeters > 4096
                    || combat.SplashRadius > 4096 || combat.EdgeMultiplier is < 0 or > 1
                    || combat.Targets == 0 || (combat.Targets & ~(TargetDomain.Ground | TargetDomain.Air)) != 0
                    || combat.FlightTicks < 0 || combat.FlightTicks > 1200
                    || (combat.Delivery == WeaponDelivery.Delayed) != (combat.FlightTicks > 0)
                    || combat.Delivery == WeaponDelivery.Instant && combat.ImpactPolicy != ImpactPolicy.FixedPoint)
                    Fail(path, "invalid range, target domain, delivery, impact policy or splash rules");
            }
        }

        foreach (var technology in document.Technologies)
        {
            var path = $"technologies.{technology.Id}";
            Nonnegative(technology.Cost, $"{path}.cost");
            Positive(technology.DurationTicks, $"{path}.durationTicks");
            if (technology.RepairBonusPerPulse is < 0 or > int.MaxValue - WorkshopTechnology.BaseRepairPerPulse)
                Fail($"{path}.repairBonusPerPulse", "must fit the nonnegative repair amount");
            Reference(technology.ProducerId, buildings, $"{path}.producerId");
            References(technology.PrerequisiteIds, technologies, $"{path}.prerequisiteIds");
        }

        ValidateTechnologyGraph(document.Technologies);

        foreach (var faction in document.Factions)
        {
            var path = $"factions.{faction.Id}";
            References(faction.UnitIds, units, $"{path}.unitIds");
            References(faction.BuildingIds, buildings, $"{path}.buildingIds");
            References(faction.TechnologyIds, technologies, $"{path}.technologyIds");
        }
    }

    private static void ValidateTechnologyGraph(ImmutableArray<TechnologyContent> technologies)
    {
        var dependents = technologies.ToDictionary(item => item.Id, _ => new List<string>(), StringComparer.Ordinal);
        var remaining = technologies.ToDictionary(item => item.Id, item => item.PrerequisiteIds.Length, StringComparer.Ordinal);
        var ready = new Queue<string>(technologies.Where(item => item.PrerequisiteIds.IsEmpty).Select(item => item.Id));
        foreach (var item in technologies)
            foreach (var prerequisite in item.PrerequisiteIds)
                dependents[prerequisite].Add(item.Id);

        var visited = 0;
        while (ready.TryDequeue(out var id))
        {
            visited++;
            foreach (var dependent in dependents[id])
                if (--remaining[dependent] == 0)
                    ready.Enqueue(dependent);
        }
        if (visited != technologies.Length)
            Fail("technologies", "prerequisite cycle");
    }

    private static HashSet<string> Index<T>(ImmutableArray<T> items, Func<T, string> id, string path) where T : class
    {
        if (items.IsDefault)
            Fail(path, "an array is required");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < items.Length; index++)
        {
            var item = items[index] ?? throw new InvalidDataException($"Invalid content at {path}[{index}]: null definition.");
            var key = id(item);
            if (!StableId().IsMatch(key))
                Fail($"{path}[{index}].id", $"invalid identifier '{key}'");
            if (!ids.Add(key))
                Fail($"{path}[{index}].id", $"duplicate identifier '{key}'");
        }
        return ids;
    }

    private static void References(ImmutableArray<string> values, HashSet<string> ids, string path)
    {
        if (values.IsDefault)
            Fail(path, "an array is required");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < values.Length; index++)
        {
            var value = values[index];
            Reference(value, ids, $"{path}[{index}]");
            if (!seen.Add(value))
                Fail($"{path}[{index}]", $"duplicate reference '{value}'");
        }
    }

    private static void Reference(string value, HashSet<string> ids, string path)
    {
        if (!ids.Contains(value))
            Fail(path, $"unknown reference '{value}'");
    }

    private static void Positive(int value, string path)
    {
        if (value <= 0)
            Fail(path, "must be positive");
    }

    private static void Positive(float value, string path)
    {
        if (!float.IsFinite(value) || value <= 0)
            Fail(path, "must be finite and positive");
    }

    private static void Nonnegative(int value, string path)
    {
        if (value < 0)
            Fail(path, "must be nonnegative");
    }

    private static void Nonnegative(float value, string path)
    {
        if (!float.IsFinite(value) || value < 0)
            Fail(path, "must be finite and nonnegative");
    }

    private static void Fail(string path, string message) =>
        throw new InvalidDataException($"Invalid content at {path}: {message}.");

    [GeneratedRegex("^[a-z][a-z0-9]*(_[a-z0-9]+)*\\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex StableId();
}
