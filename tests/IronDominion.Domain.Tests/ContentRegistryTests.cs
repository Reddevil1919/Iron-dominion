using System.Text;
using System.Text.Json.Nodes;
using IronDominion.Infrastructure.Content;
using Xunit;

namespace IronDominion.Domain.Tests;

public sealed class ContentRegistryTests
{
    [Fact]
    public void DefaultContentResolvesAllDepotDefinitions()
    {
        var registry = ContentLoader.LoadDefault();

        Assert.Equal(2, registry.SchemaVersion);
        Assert.Matches("^[0-9A-F]{64}$", registry.Fingerprint);
        Assert.Equal<string>(["engineer", "recon_heli", "rifle", "tank"], registry.Units.Select(unit => unit.Id));
        Assert.Equal<string>(["airport", "barracks", "headquarters", "research_center", "tank_factory"],
            registry.Buildings.Select(building => building.Id));
        Assert.Equal(new WeaponContent("rifle_burst", 12, 10, 20), registry.WeaponsById[registry.UnitsById["rifle"].WeaponId!]);
        Assert.Equal(new WeaponContent("tank_cannon", 16, 45, 40), registry.WeaponsById[registry.UnitsById["tank"].WeaponId!]);
        Assert.Equal<string>(["blue", "orange"], registry.Factions.Select(faction => faction.Id));
        Assert.Equal(WorkshopTechnology.LegacyRules, LegacyContentAdapter.ToGameConfiguration(registry).Workshop);
    }

    [Fact]
    public void LegacyIdentifiersRoundTripAndUnknownIdsRemainUnmapped()
    {
        Assert.Equal("rifle", LegacyContentAdapter.Id(UnitKind.InfantrySquad));
        Assert.Equal("tank_factory", LegacyContentAdapter.Id(BuildingKind.TankFactory));
        foreach (var kind in Enum.GetValues<UnitKind>())
        {
            Assert.True(LegacyContentAdapter.TryUnitKind(LegacyContentAdapter.Id(kind), out var mapped));
            Assert.Equal(kind, mapped);
        }
        foreach (var kind in Enum.GetValues<BuildingKind>())
        {
            Assert.True(LegacyContentAdapter.TryBuildingKind(LegacyContentAdapter.Id(kind), out var mapped));
            Assert.Equal(kind, mapped);
        }

        Assert.False(LegacyContentAdapter.TryUnitKind("RIFLE", out _));
        Assert.False(LegacyContentAdapter.TryBuildingKind("prototype", out _));
    }

    [Theory]
    [InlineData("units")]
    [InlineData("buildings")]
    [InlineData("factions")]
    [InlineData("weapons")]
    [InlineData("technologies")]
    public void RejectsDuplicateIdentifiers(string category)
    {
        var document = DefaultDocument();
        var items = document[category]!.AsArray();
        items.Add(items[0]!.DeepClone());

        var error = Assert.Throws<InvalidDataException>(() => Load(document));
        Assert.Contains(category, error.Message);
        Assert.Contains("duplicate identifier", error.Message);
    }

    [Theory]
    [InlineData("units", "id")]
    [InlineData("units", "weaponId")]
    [InlineData("buildings", "construction")]
    [InlineData("factions", "unitIds")]
    [InlineData("weapons", "damagePerShot")]
    [InlineData("technologies", "producerId")]
    public void RejectsMissingRequiredFields(string category, string field)
    {
        var document = DefaultDocument();
        document[category]![0]!.AsObject().Remove(field);
        Assert.Contains(field, Assert.Throws<InvalidDataException>(() => Load(document)).Message);
    }

    [Theory]
    [InlineData("units", "id", "\"Not Stable\"", "invalid identifier")]
    [InlineData("units", "maxHp", "0", "maxHp")]
    [InlineData("units", "cost", "-1", "cost")]
    [InlineData("units", "speedMetersPerSecond", "1e1000", "speedMetersPerSecond")]
    [InlineData("units", "weaponId", "\"unknown\"", "unknown reference")]
    [InlineData("buildings", "construction", "{\"cost\":0,\"buildTicks\":10,\"width\":0,\"depth\":1}", "construction.width")]
    [InlineData("weapons", "attackRangeMeters", "-1", "attackRangeMeters")]
    [InlineData("weapons", "cooldownTicks", "0", "cooldownTicks")]
    [InlineData("factions", "unitIds", "[\"unknown\"]", "unitIds[0]")]
    [InlineData("factions", "buildingIds", "[\"unknown\"]", "buildingIds[0]")]
    [InlineData("factions", "technologyIds", "[\"unknown\"]", "technologyIds[0]")]
    [InlineData("factions", "unitIds", "[\"rifle\",\"rifle\"]", "duplicate reference")]
    [InlineData("technologies", "producerId", "\"unknown\"", "producerId")]
    [InlineData("technologies", "prerequisiteIds", "[\"unknown\"]", "prerequisiteIds[0]")]
    [InlineData("technologies", "prerequisiteIds", "[\"workshop_tooling\"]", "prerequisite cycle")]
    [InlineData("technologies", "repairBonusPerPulse", "2147483647", "repairBonusPerPulse")]
    public void RejectsInvalidDefinitions(string category, string field, string value, string diagnostic)
    {
        var document = DefaultDocument();
        document[category]![0]![field] = JsonNode.Parse(value);
        Assert.Contains(diagnostic, Assert.Throws<InvalidDataException>(() => Load(document)).Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    public void RejectsUnsupportedContentVersion(int version)
    {
        var document = DefaultDocument();
        document["schemaVersion"] = version;
        Assert.Contains($"Unsupported content schemaVersion {version}",
            Assert.Throws<InvalidDataException>(() => Load(document)).Message);
    }

    [Theory]
    [InlineData("1e1000")]
    [InlineData("\"0.7\"")]
    public void RejectsInvalidDecimalRules(string value)
    {
        var document = DefaultDocument();
        document["rules"]!["infantryCoverMultiplier"] = JsonNode.Parse(value);
        Assert.Contains("infantryCoverMultiplier", Assert.Throws<InvalidDataException>(() => Load(document)).Message);
    }

    [Fact]
    public void CatalogWorkshopValuesReachTheLegacyConfiguration()
    {
        var document = DefaultDocument();
        var workshop = document["technologies"]![0]!;
        workshop["cost"] = 120;
        workshop["durationTicks"] = 30;
        workshop["repairBonusPerPulse"] = 2;
        Assert.Equal(new WorkshopRules(120, 30, 2), LegacyContentAdapter.ToGameConfiguration(Load(document)).Workshop);
    }

    [Fact]
    public void RejectsDuplicateJsonProperties()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("""{"schemaVersion":2,"schemaVersion":2}"""));
        Assert.Contains("schemaVersion", Assert.Throws<InvalidDataException>(() => ContentLoader.Load(stream)).Message);
    }

    [Fact]
    public void FingerprintIsStableAcrossOrderingAndChangesWithValues()
    {
        var document = DefaultDocument();
        var original = Load(document);
        foreach (var faction in document["factions"]!.AsArray())
        {
            foreach (var key in new[] { "unitIds", "buildingIds", "technologyIds" })
                faction![key] = Reversed(faction[key]!.AsArray());
        }
        foreach (var key in new[] { "units", "buildings", "factions", "weapons", "technologies" })
            document[key] = Reversed(document[key]!.AsArray());
        document["rules"]!["infantryCoverMultiplier"] = JsonNode.Parse("0.700");

        var reordered = Load(document);
        Assert.Equal(original.Fingerprint, reordered.Fingerprint);
        Assert.Equal(original.Units.ToArray(), reordered.Units.ToArray());
        Assert.Equal(original.Factions[0].UnitIds.ToArray(), reordered.Factions[0].UnitIds.ToArray());
        Assert.Equal(LegacyContentAdapter.ToGameConfiguration(original).Buildings.ToArray(),
            LegacyContentAdapter.ToGameConfiguration(reordered).Buildings.ToArray());

        document["weapons"]![0]!["damagePerShot"] = 11;
        Assert.NotEqual(original.Fingerprint, Load(document).Fingerprint);
    }

    [Fact]
    public void AdditionalEntriesDoNotRequireAnotherLegacyEnum()
    {
        var document = DefaultDocument();
        var unit = document["units"]![0]!.DeepClone();
        unit["id"] = "prototype";
        document["units"]!.AsArray().Add(unit);
        document["factions"]![0]!["unitIds"]!.AsArray().Add("prototype");

        var registry = Load(document);
        Assert.True(registry.UnitsById.ContainsKey("prototype"));
        Assert.Equal(4, LegacyContentAdapter.ToGameConfiguration(registry).Units.Length);
    }

    private static JsonArray Reversed(JsonArray list) =>
        new(list.Reverse().Select(item => item?.DeepClone()).ToArray());

    private static JsonObject DefaultDocument()
    {
        using var stream = typeof(ContentLoader).Assembly.GetManifestResourceStream("IronDominion.DefaultContent.json")!;
        return JsonNode.Parse(stream)!.AsObject();
    }

    private static ContentRegistry Load(JsonObject document)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(document.ToJsonString()));
        return ContentLoader.Load(stream);
    }
}
