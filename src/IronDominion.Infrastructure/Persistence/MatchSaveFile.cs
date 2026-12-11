using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Persistence;

public sealed record ScenarioSaveIdentity(int Version, string Fingerprint);

public sealed class MatchSaveFile(string path, string battlefield, GameConfiguration configuration,
    ScenarioSaveIdentity? scenario = null, bool allowLegacyScenario = false)
{
    private const int CurrentSchemaVersion = 12;
    private const int MaximumBytes = 8 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        Converters = { new EntityIdConverter(), new PlayerIdConverter(), new SimVectorConverter() }
    };
    private static readonly JsonSerializerOptions Format3Json = new(Json)
    {
        Converters = { new Format3OrderKindConverter() }
    };
    private readonly string _path = Path.GetFullPath(path);
    private readonly string _configurationHash = Convert.ToHexString(
        SHA256.HashData(configuration.Combat is { } combat
            ? JsonSerializer.SerializeToUtf8Bytes(new { configuration, workshop = configuration.Workshop, combat = combat.Fingerprint }, Json)
            : configuration.Workshop == WorkshopTechnology.LegacyRules
            ? JsonSerializer.SerializeToUtf8Bytes(configuration, Json)
            : JsonSerializer.SerializeToUtf8Bytes(new { configuration, workshop = configuration.Workshop }, Json)));

    private readonly string? _movementHash = configuration.Formations is { } motion && configuration.Combat is { } combat
        ? Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            { configuration, workshop = configuration.Workshop, combat = combat.Fingerprint, movement = motion.Fingerprint }, Json)))
        : null;

    private readonly string? _economicHash = configuration.Economic is { } economic
        ? Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            { configuration, workshop = configuration.Workshop, combat = configuration.Combat!.Fingerprint, movement = configuration.Formations!.Fingerprint, economy = economic.Fingerprint }, Json)))
        : null;

    private static string LegacyConfigurationHash(GameConfiguration configuration, int version)
    {
        // Formats 1–4 predate aircraft. Formats 1–3 also predate construction.
        var document = JsonSerializer.SerializeToNode(configuration, Json)!.AsObject();
        if (version == 1)
            document.Remove("suppression");
        if (version < 4)
        {
            var buildings = document["buildings"]!.AsArray();
            for (var index = buildings.Count - 1; index >= 0; index--)
            {
                var building = buildings[index]!.AsObject();
                if (building["kind"]!.GetValue<int>() is (int)BuildingKind.Headquarters or (int)BuildingKind.Barracks)
                    building.Remove("construction");
                else
                    buildings.RemoveAt(index);
            }
        }
        var units = document["units"]!.AsArray();
        for (var index = units.Count - 1; index >= 0; index--)
        {
            var unit = units[index]!.AsObject();
            var kind = (UnitKind)unit["kind"]!.GetValue<int>();
            if (kind.IsAirborne() || (version < 3 && kind == UnitKind.EngineerSquad))
                units.RemoveAt(index);
            else
                unit.Remove("visionRangeMeters");
        }
        return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(document, Json)));
    }

    public bool Exists => File.Exists(_path);

    public void Write<T>(T state) where T : class
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Document<T>(_movementHash is not null ? CurrentSchemaVersion : configuration.Combat is not null ? 8 : 7, battlefield,
            configuration.SchemaVersion, _economicHash ?? _movementHash ?? _configurationHash, state, scenario), Json);
        if (bytes.Length > MaximumBytes)
            throw new InvalidDataException("The match exceeds the save size limit.");

        var directory = Path.GetDirectoryName(_path)!;
        Directory.CreateDirectory(directory);
        var temporary = Path.Combine(directory, $".match-{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, _path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public T Read<T>() where T : class
    {
        using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length is <= 0 or > MaximumBytes)
            throw new InvalidDataException("The save file size is invalid.");

        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        try
        {
            using var parsed = JsonDocument.Parse(bytes);
            var root = parsed.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schemaVersion", out var version)
                || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number))
                throw new InvalidDataException("The save file has no valid format version.");
            if (number is < 1 or > CurrentSchemaVersion)
                throw new InvalidDataException($"Save format {number} is unsupported.");

            if ((number >= 8) != (configuration.Combat is not null)
                || number < 12 && (number >= 10) != (_economicHash is not null)
                || number is 9 or 12 && _movementHash is null)
                throw new InvalidDataException("This save requires its original legacy or advanced combat profile.");
            var saved = root.Deserialize<Document<T>>(number == 3 ? Format3Json : Json)
                ?? throw new InvalidDataException("The save file is empty.");
            // Formats 6 and 7 add research and factory dispatch state without changing the configuration document.
            var expectedHash = number switch
            {
                12 => _economicHash ?? _movementHash,
                10 or 11 => _economicHash,
                9 => _movementHash,
                >= 5 => _configurationHash,
                _ => LegacyConfigurationHash(configuration, number)
            };
            if ((number < 5 && configuration.Workshop != WorkshopTechnology.LegacyRules)
                || saved.Battlefield != battlefield || saved.ConfigurationVersion != configuration.SchemaVersion
                || saved.ConfigurationHash != expectedHash)
                throw new InvalidDataException("This save requires a different battlefield or game configuration.");
            if (saved.Scenario != scenario && !(allowLegacyScenario && saved.Scenario is null))
                throw new InvalidDataException("This save requires a different scenario version or fingerprint.");
            return saved.State ?? throw new InvalidDataException("The save file has no match state.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The save file is incomplete or contains invalid data.", exception);
        }
    }

    private sealed record Document<T>(int SchemaVersion, string Battlefield, int ConfigurationVersion,
        string ConfigurationHash, T State,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ScenarioSaveIdentity? Scenario = null) where T : class;
}
