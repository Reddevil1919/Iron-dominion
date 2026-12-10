using System.Collections.Immutable;
using System.Text.Json.Serialization;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Scenarios;

public sealed record ScenarioDefinition(int SchemaVersion, string Id, int Version, string Name,
    MapRectangle Bounds, string TerrainAsset, ImmutableArray<ScenarioPlayer> Players,
    ImmutableArray<ScenarioUnit> Units, ImmutableArray<ScenarioBuilding> Buildings,
    ImmutableArray<ScenarioObstacle> Obstacles, ImmutableArray<ScenarioCover> CoverZones,
    ImmutableArray<ScenarioSector> Sectors, ScenarioNavigation Navigation, string VictoryRule,
    ScenarioCamera Camera, ImmutableArray<ScenarioResource> ResourceNodes = default)
{
    [JsonIgnore]
    public string Fingerprint { get; internal init; } = "";
}

public sealed record MapPoint(float X, float Z)
{
    public SimVector ToSimulation() => new(X, Z);
}

public sealed record MapRectangle(float MinX, float MinZ, float MaxX, float MaxZ)
{
    public ConstructionBounds ToSimulation() => new(new SimVector(MinX, MinZ), new SimVector(MaxX, MaxZ));

    public static MapRectangle Centered(MapPoint center, float width, float depth) =>
        new(center.X - width / 2, center.Z - depth / 2, center.X + width / 2, center.Z + depth / 2);
}

public sealed record ScenarioPlayer(int Id, string FactionId, MapPoint Spawn, MapRectangle ConstructionZone);
public sealed record ScenarioUnit(int Id, int Owner, string ContentId, MapPoint Position);
public sealed record ScenarioBuilding(int Id, int Owner, string ContentId, string NodeName,
    MapPoint Position, int QuarterTurns, float Width, float Depth, float ColliderHeight,
    MapPoint? Exit = null, MapPoint? LegacyExit = null, bool IsStartingFactory = false, bool RelayRoof = false)
{
    public MapRectangle Footprint() => QuarterTurns % 2 == 0
        ? MapRectangle.Centered(Position, Width, Depth)
        : MapRectangle.Centered(Position, Depth, Width);
}
public sealed record ScenarioObstacle(string Id, string NodeName, MapRectangle Bounds, float Height);
public sealed record ScenarioCover(string Id, string NodeName, MapRectangle Bounds, CoverFacing Facing);
public sealed record ScenarioSector(int Id, string NodeName, string Code, string Label, MapPoint Position);
public sealed record ScenarioNavigation(float Clearance, float SpatialCellSize);
public sealed record ScenarioCamera(MapPoint Focus, float OffsetX, float OffsetY, float OffsetZ,
    float Pitch, float Yaw, float Zoom, float MinimumZoom, float MaximumZoom);
public sealed record ScenarioResource(string Id, MapPoint Position, int Stock,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] float? InteractionRadius = null);
