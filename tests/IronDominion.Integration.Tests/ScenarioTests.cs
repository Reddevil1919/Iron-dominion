using System.Text;
using System.Text.Json.Nodes;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;
using IronDominion.Infrastructure.Persistence;
using IronDominion.Infrastructure.Scenarios;
using Xunit;

namespace IronDominion.Integration.Tests;

public sealed class ScenarioTests
{
    private static readonly ContentRegistry Content = ContentLoader.LoadDefault();

    [Fact]
    public void DepotMatchesTheHistoricalGeometryAndRosters()
    {
        var depot = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.DepotId);
        var world = WorldFactory.Create(depot, Content);
        var legacy = WorldFactory.Create(depot, Content, legacyDepot: true);
        Assert.Equal(new ConstructionBounds(new(-64, -64), new(64, 64)), world.Construction!.Bounds);
        Assert.Equal(new ConstructionBounds(new(-59, -59), new(-8, 59)), world.Construction.Zones[new(1)]);
        Assert.Equal(new ConstructionBounds(new(-6, -8), new(6, 8)), world.Construction.Obstacles[0]);
        Assert.Equal(new CoverZone(new(-26.5f, -2), new(-17.5f, 6), CoverFacing.East), world.CoverZones[0]);
        Assert.Equal(Enumerable.Range(1, 6), world.Units.Select(unit => unit.Id.Value));
        Assert.Equal(new SimVector(-20, 18), world.Units.First().Position);
        Assert.Equal<int>([7, 8, 9, 10, 14, 15], world.Buildings.Select(item => item.Id.Value));
        Assert.Equal<int>([11, 12, 13], world.Sectors.Select(item => item.Id.Value));
        Assert.Null(((Building)world.Find(new(7))!).ProductionExit);
        Assert.Equal(new SimVector(-46, 24), ((Building)legacy.Find(new(7))!).ProductionExit);
        Assert.Null(legacy.Find(new(14)));
        Assert.Equal(new SimVector(49, -49), ((Building)world.Find(new(15))!).ProductionExit);
    }

    [Fact]
    public void DesertHasMirroredStartsAndFiveSectors()
    {
        var desert = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.DesertId);
        var world = WorldFactory.Create(desert, Content);
        Assert.Equal(new ConstructionBounds(new(-128, -128), new(128, 128)), world.Construction!.Bounds);
        Assert.Equal(5, world.Sectors.Count());
        Assert.Equal(6, world.Buildings.Count());
        Assert.All(world.Units.Where(unit => unit.Owner == new PlayerId(1)), unit =>
            Assert.Contains(world.Units, other => other.Owner == new PlayerId(2) && other.Kind == unit.Kind
                && other.Position == new SimVector(-unit.Position.X, -unit.Position.Z)));
    }

    [Theory]
    [InlineData("units", 0, "owner", "3", "invalid owner")]
    [InlineData("units", 0, "id", "2", "duplicate entity ID")]
    [InlineData("units", 0, "contentId", "\"missing\"", "unit reference")]
    [InlineData("units", 0, "position", "{\"x\":-800,\"z\":12}", "outside the walkable area")]
    [InlineData("units", 0, "position", "{\"x\":-20}", "z")]
    [InlineData("buildings", 1, "position", "{\"x\":-32,\"z\":24}", "overlaps")]
    [InlineData("buildings", 2, "exit", "{\"x\":0,\"z\":0}", "exit")]
    [InlineData("obstacles", 0, "height", "-1", "height")]
    [InlineData("players", 0, "factionId", "\"missing\"", "faction")]
    public void RejectsInvalidScenarioData(string group, int index, string field, string value, string diagnostic)
    {
        var json = DepotDocument();
        json[group]![index]![field] = JsonNode.Parse(value);
        Assert.Contains(diagnostic, Assert.Throws<InvalidDataException>(() => Load(json)).Message);
    }

    [Fact]
    public void RejectsUnsupportedSchemaAndUnauthorizedTerrain()
    {
        var json = DepotDocument();
        json["schemaVersion"] = 7;
        Assert.Contains("Unsupported scenario schemaVersion", Assert.Throws<InvalidDataException>(() => Load(json)).Message);
        json["schemaVersion"] = 1;
        json["terrainAsset"] = "file:///unknown";
        Assert.Contains("unknown terrain asset", Assert.Throws<InvalidDataException>(() => Load(json)).Message);
    }

    [Fact]
    public void ScenarioFingerprintIsOrderIndependentAndChangesWithMapData()
    {
        var json = DepotDocument();
        var original = Load(json);
        foreach (var name in new[] { "players", "units", "buildings", "coverZones", "sectors", "obstacles" })
            json[name] = new JsonArray(json[name]!.AsArray().Reverse().Select(item => item!.DeepClone()).ToArray());
        Assert.Equal(original.Fingerprint, Load(json).Fingerprint);
        json["version"] = 2;
        Assert.NotEqual(original.Fingerprint, Load(json).Fingerprint);
        Assert.Throws<InvalidDataException>(() => ScenarioLoader.LoadBuiltIn(Content).Get("unknown"));
    }

    [Fact]
    public void SaveBindsScenarioVersionAndFingerprintWithoutChangingStockConfigurationHash()
    {
        var path = Path.Combine(Path.GetTempPath(), $"iron-scenario-{Guid.NewGuid():N}.json");
        try
        {
            var config = LegacyContentAdapter.ToGameConfiguration(Content);
            var registry = ScenarioLoader.LoadBuiltIn(Content);
            var depot = registry.Get(ScenarioLoader.DepotId);
            var desert = registry.Get(ScenarioLoader.DesertId);
            var old = new MatchSaveFile(path, "battlefield-1", config);
            var modern = new MatchSaveFile(path, "battlefield-1", config, new(depot.Version, depot.Fingerprint), allowLegacyScenario: true);
            old.Write(new JsonObject { ["marker"] = "depot" });
            var oldHash = JsonNode.Parse(File.ReadAllText(path))!["configurationHash"]!.GetValue<string>();
            Assert.Equal("depot", modern.Read<JsonObject>()["marker"]!.GetValue<string>());
            modern.Write(modern.Read<JsonObject>());
            var newSave = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.Equal(7, newSave["schemaVersion"]!.GetValue<int>());
            Assert.Equal(oldHash, newSave["configurationHash"]!.GetValue<string>());
            Assert.Equal(depot.Fingerprint, newSave["scenario"]!["fingerprint"]!.GetValue<string>());
            var other = new MatchSaveFile(path, desert.Id, config, new(desert.Version, desert.Fingerprint));
            Assert.Throws<InvalidDataException>(() => other.Read<JsonObject>());
            var changed = new MatchSaveFile(path, "battlefield-1", config, new(depot.Version + 1, depot.Fingerprint),
                allowLegacyScenario: true);
            Assert.Contains("scenario version or fingerprint", Assert.Throws<InvalidDataException>(() => changed.Read<JsonObject>()).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static JsonObject DepotDocument()
    {
        using var stream = typeof(ScenarioLoader).Assembly.GetManifestResourceStream("IronDominion.Scenarios.logistics_depot.json")!;
        return JsonNode.Parse(stream)!.AsObject();
    }

    private static ScenarioDefinition Load(JsonObject json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json.ToJsonString()));
        return ScenarioLoader.Load(stream, Content);
    }
}
