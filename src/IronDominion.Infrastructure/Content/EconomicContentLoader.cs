using System.Collections.Frozen;
using System.Security.Cryptography;
using System.Text.Json;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Content;

public static class EconomicContentLoader
{
    private sealed record Document(int Version, int CargoCapacity, int LoadingTicks, int UnloadingTicks,
        SortedDictionary<string, int[]> Power);

    public static EconomicRules Load(ContentRegistry catalog)
    {
        using var stream = typeof(EconomicContentLoader).Assembly.GetManifestResourceStream("IronDominion.EconomicRules.json")
            ?? throw new InvalidDataException("Missing economic content.");
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true,
            RespectNullableAnnotations = true, AllowDuplicateProperties = false };
        var data = JsonSerializer.Deserialize<Document>(stream, json) ?? throw new InvalidDataException("Missing economic rules.");
        if (data.Version != 1 || data.CargoCapacity <= 0 || data.LoadingTicks <= 0 || data.UnloadingTicks <= 0
            || !data.Power.Keys.ToHashSet().SetEquals(catalog.BuildingsById.Keys)
            || data.Power.Any(pair => pair.Value is not [>= 0, >= 0] || !LegacyContentAdapter.TryBuildingKind(pair.Key, out _)))
            throw new InvalidDataException("Invalid economic rules or unknown power definition.");
        var canonical = data with { Power = new SortedDictionary<string, int[]>(data.Power, StringComparer.Ordinal) };
        return new(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical, json))),
            data.CargoCapacity, data.LoadingTicks, data.UnloadingTicks,
            data.Power.ToFrozenDictionary(pair => { LegacyContentAdapter.TryBuildingKind(pair.Key, out var kind); return kind; },
                pair => new PowerDefinition(pair.Value[0], pair.Value[1])));
    }
}
