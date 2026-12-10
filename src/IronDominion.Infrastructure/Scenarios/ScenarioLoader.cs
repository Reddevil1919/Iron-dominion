using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;

namespace IronDominion.Infrastructure.Scenarios;

public static class ScenarioLoader
{
    public const int CurrentSchemaVersion = 1;
    public const string DepotId = "logistics_depot";
    public const string EconomicId = "desert_supply";
    public const string DesertId = "desert_outpost";
    public const string DepotTerrain = "res://Shaders/depot_ground.gdshader";
    public const string DesertTerrain = "res://Shaders/desert_ground.gdshader";
    private const string ResourcePrefix = "IronDominion.Scenarios.";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter<CoverFacing>(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static ScenarioDefinition Load(Stream json, ContentRegistry content)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            using var source = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (source.RootElement.ValueKind != JsonValueKind.Object
                || !source.RootElement.TryGetProperty("schemaVersion", out var version)
                || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var schema))
                throw new InvalidDataException("Scenario schemaVersion must be an integer.");
            if (schema != CurrentSchemaVersion)
                throw new InvalidDataException($"Unsupported scenario schemaVersion {schema}.");

            var scenario = source.RootElement.Deserialize<ScenarioDefinition>(Json)!;
            ScenarioValidator.Validate(scenario, content);
            var canonical = scenario with
            {
                Players = scenario.Players.OrderBy(item => item.Id).ToImmutableArray(),
                Units = scenario.Units.OrderBy(item => item.Id).ToImmutableArray(),
                Buildings = scenario.Buildings.OrderBy(item => item.Id).ToImmutableArray(),
                Obstacles = scenario.Obstacles.OrderBy(item => item.Id, StringComparer.Ordinal).ToImmutableArray(),
                CoverZones = scenario.CoverZones.OrderBy(item => item.Id, StringComparer.Ordinal).ToImmutableArray(),
                Sectors = scenario.Sectors.OrderBy(item => item.Id).ToImmutableArray(),
                ResourceNodes = scenario.ResourceNodes.IsDefault ? []
                    : scenario.ResourceNodes.OrderBy(item => item.Id, StringComparer.Ordinal).ToImmutableArray()
            };
            return canonical with { Fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical, Json))) };
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid scenario JSON at {exception.Path ?? "$"}: {exception.Message}", exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid scenario geometry: {exception.Message}", exception);
        }
    }

    public static ScenarioRegistry LoadBuiltIn(ContentRegistry content)
    {
        var assembly = typeof(ScenarioLoader).Assembly;
        return new ScenarioRegistry(assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal) && name.EndsWith(".json", StringComparison.Ordinal))
            .Where(name => !name.EndsWith($".{EconomicId}.json", StringComparison.Ordinal) || content.UnitsById.ContainsKey("supply_truck"))
            .Order(StringComparer.Ordinal).Select(name =>
            {
                using var stream = assembly.GetManifestResourceStream(name)!;
                return Load(stream, content);
            }));
    }
}
