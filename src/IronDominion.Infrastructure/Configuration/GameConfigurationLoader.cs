using System.Text.Json;
using System.Text.Json.Serialization;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;

namespace IronDominion.Infrastructure.Configuration;

public static class GameConfigurationLoader
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        Converters =
        {
            new JsonStringEnumConverter<UnitKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false),
            new JsonStringEnumConverter<BuildingKind>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    };

    public static GameConfiguration LoadDefault() => LegacyContentAdapter.ToGameConfiguration(ContentLoader.LoadDefault());

    public static GameConfiguration Load(Stream json)
    {
        ArgumentNullException.ThrowIfNull(json);

        try
        {
            return JsonSerializer.Deserialize<GameConfiguration>(json, Options)
                ?? throw new InvalidDataException("The game configuration must be a JSON object.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid game configuration JSON: {exception.Message}", exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException($"Invalid game configuration value: {exception.Message}", exception);
        }
    }
}
