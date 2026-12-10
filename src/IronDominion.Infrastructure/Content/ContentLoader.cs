using System.Collections.Immutable;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace IronDominion.Infrastructure.Content;

public static class ContentLoader
{
    public const int CurrentSchemaVersion = 3;
    private const string DefaultResource = "IronDominion.DefaultContent.json";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        Converters = { new CanonicalDecimalConverter(), new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static ContentRegistry LoadDefault() => LoadEmbedded(DefaultResource);

    public static ContentRegistry LoadEconomic() => LoadEmbedded("IronDominion.EconomicContent.json");

    public static ContentRegistry LoadAdvanced() => LoadEmbedded("IronDominion.AdvancedContent.json");

    private static ContentRegistry LoadEmbedded(string resource)
    {
        using var stream = typeof(ContentLoader).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidDataException($"Missing embedded content: {resource}.");
        return Load(stream);
    }

    public static ContentRegistry Load(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            using var source = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            if (source.RootElement.ValueKind != JsonValueKind.Object
                || !source.RootElement.TryGetProperty("schemaVersion", out var version)
                || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var schema))
                throw new InvalidDataException("Content schemaVersion must be an integer.");

            if (schema is not (2 or CurrentSchemaVersion))
                throw new InvalidDataException($"Unsupported content schemaVersion {schema}; expected 2 or {CurrentSchemaVersion}.");

            var document = source.RootElement.Deserialize<ContentDocument>(Json)!;
            ContentValidator.Validate(document);
            var canonical = document with
            {
                Armors = document.Armors.IsDefault ? default : Sort(document.Armors, item => item.Id),
                Units = Sort(document.Units, item => item.Id),
                Buildings = Sort(document.Buildings, item => item.Id),
                Weapons = Sort(document.Weapons, item => item.Id),
                Factions = Sort(document.Factions, item => item.Id).Select(item => item with
                {
                    UnitIds = Sort(item.UnitIds, id => id),
                    BuildingIds = Sort(item.BuildingIds, id => id),
                    TechnologyIds = Sort(item.TechnologyIds, id => id)
                }).ToImmutableArray(),
                Technologies = Sort(document.Technologies, item => item.Id).Select(item => item with
                {
                    PrerequisiteIds = Sort(item.PrerequisiteIds, id => id)
                }).ToImmutableArray()
            };

            var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(canonical, Json)));
            return new ContentRegistry(canonical, fingerprint);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid content JSON at {exception.Path ?? "$"}: {exception.Message}", exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid content value: {exception.Message}", exception);
        }
    }

    private static ImmutableArray<T> Sort<T>(ImmutableArray<T> items, Func<T, string> id) =>
        items.OrderBy(id, StringComparer.Ordinal).ToImmutableArray();

    private sealed class CanonicalDecimalConverter : JsonConverter<decimal>
    {
        public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType != JsonTokenType.Number || !reader.TryGetDecimal(out var value))
                throw new JsonException("Expected a representable decimal JSON number.");
            return value;
        }

        public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
            writer.WriteRawValue(value.ToString("G29", CultureInfo.InvariantCulture));
    }
}
