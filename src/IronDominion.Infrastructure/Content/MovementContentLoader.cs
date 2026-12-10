using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Content;

public static class MovementContentLoader
{
    private sealed record Document(int Version, int PathBudget,
        SortedDictionary<string, MovementProfile> Units, SortedDictionary<FormationKind, float> Formations);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        AllowDuplicateProperties = false,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static FormationRules Load(ContentRegistry content)
    {
        using var stream = typeof(MovementContentLoader).Assembly.GetManifestResourceStream(content.UnitsById.ContainsKey("supply_truck")
            ? "IronDominion.EconomicMovement.json" : "IronDominion.MovementContent.json")!;
        return Load(stream, content);
    }

    public static FormationRules Load(Stream stream, ContentRegistry content)
    {
        try
        {
            var data = JsonSerializer.Deserialize<Document>(stream, Options)
                ?? throw new InvalidDataException("Movement profiles are missing.");
            if (data.Version != 1 || data.PathBudget is < 1 or > 128
                || !data.Formations.Keys.ToHashSet().SetEquals(Enum.GetValues<FormationKind>())
                || data.Formations.Values.Any(spacing => !float.IsFinite(spacing) || spacing is < 0.1f or > 16)
                || !data.Units.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(content.UnitsById.Keys)
                || data.Units.Any(item => item.Value is null || !float.IsFinite(item.Value.Radius)
                    || item.Value.Radius is < 0.2f or > 8 || !LegacyContentAdapter.TryUnitKind(item.Key, out _)))
                throw new InvalidDataException("Invalid movement profile version, path budget, radius, spacing or catalog reference.");

            var canonical = data with { Units = new SortedDictionary<string, MovementProfile>(data.Units, StringComparer.Ordinal) };
            var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical, Options)));
            return new FormationRules(fingerprint, data.PathBudget,
                data.Units.ToFrozenDictionary(item => { LegacyContentAdapter.TryUnitKind(item.Key, out var kind); return kind; }, item => item.Value),
                data.Formations.ToFrozenDictionary(item => item.Key, item => new FormationDefinition(item.Key, item.Value)));
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid movement profile at {exception.Path}.", exception);
        }
    }
}
