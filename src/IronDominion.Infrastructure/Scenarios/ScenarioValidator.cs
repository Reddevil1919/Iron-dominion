using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;

namespace IronDominion.Infrastructure.Scenarios;

internal static partial class ScenarioValidator
{
    public static void Validate(ScenarioDefinition scenario, ContentRegistry content)
    {
        if (!StableId().IsMatch(scenario.Id) || scenario.Version <= 0 || string.IsNullOrWhiteSpace(scenario.Name))
            Fail("expected a stable ID, positive version and name");
        if (scenario.TerrainAsset is not (ScenarioLoader.DepotTerrain or ScenarioLoader.DesertTerrain))
            Fail($"unknown terrain asset '{scenario.TerrainAsset}'");
        if (scenario.VictoryRule != "last_headquarters")
            Fail($"unsupported victory rule '{scenario.VictoryRule}'");

        var bounds = scenario.Bounds.ToSimulation();
        var clearance = scenario.Navigation.Clearance;
        if (!float.IsFinite(clearance) || clearance < 0 || !Positive(scenario.Navigation.SpatialCellSize)
            || bounds.Maximum.X - bounds.Minimum.X <= 2 * clearance
            || bounds.Maximum.Z - bounds.Minimum.Z <= 2 * clearance)
            Fail("invalid navigation clearance or spatial cell size");
        var camera = scenario.Camera;
        if (!bounds.Contains(camera.Focus.ToSimulation()) || !Positive(camera.OffsetY) || !float.IsFinite(camera.OffsetX)
            || !float.IsFinite(camera.OffsetZ) || camera.Pitch is >= 0 or <= -MathF.PI / 2 || !float.IsFinite(camera.Pitch)
            || !float.IsFinite(camera.Yaw) || !Positive(camera.MinimumZoom) || !Positive(camera.MaximumZoom)
            || !Positive(camera.Zoom) || camera.Zoom < camera.MinimumZoom || camera.Zoom > camera.MaximumZoom)
            Fail("invalid camera defaults");

        RequireItems(scenario.Players, "players");
        RequireItems(scenario.Units, "units");
        RequireItems(scenario.Buildings, "buildings");
        RequireItems(scenario.Obstacles, "obstacles");
        RequireItems(scenario.CoverZones, "coverZones");
        RequireItems(scenario.Sectors, "sectors");
        if (scenario.Players.Length != 2 || !scenario.Players.Select(player => player.Id).ToHashSet().SetEquals([1, 2]))
            Fail("the skirmish requires exactly players 1 and 2");
        var players = scenario.Players.ToDictionary(player => player.Id);
        foreach (var player in scenario.Players)
        {
            if (!content.FactionsById.ContainsKey(player.FactionId) || !bounds.Contains(player.ConstructionZone.ToSimulation())
                || !player.ConstructionZone.ToSimulation().Contains(player.Spawn.ToSimulation()))
                Fail($"invalid faction, construction zone or spawn for player {player.Id}");
        }
        if (players[1].ConstructionZone.ToSimulation().Overlaps(players[2].ConstructionZone.ToSimulation()))
            Fail("overlapping player construction zones");

        var occupied = new List<(string Name, ConstructionBounds Area)>();
        var obstacleIds = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.Ordinal)
        {
            "Terrain", "CameraRig", "Units", "Sectors", "CoverZones", "NavigationRegion", "SelectionLayer",
            "WorldEnvironment", "Sun", "MatchMenuLayer", "FogOfWar"
        };
        if (scenario.Id == ScenarioLoader.DepotId && (scenario.TerrainAsset != ScenarioLoader.DepotTerrain
            || !scenario.Obstacles.Any(item => item.NodeName == "Roadblock")))
            Fail("Logistics Depot requires its terrain and Roadblock presentation anchor");
        var entities = new HashSet<int>();
        foreach (var obstacle in scenario.Obstacles)
        {
            CheckId(obstacle.Id, obstacleIds);
            CheckNodeName(obstacle.NodeName, names);
            if (!Positive(obstacle.Height))
                Fail($"invalid height for obstacle '{obstacle.Id}'");
            Place(obstacle.NodeName, obstacle.Bounds.ToSimulation(), bounds, occupied);
        }

        foreach (var building in scenario.Buildings)
        {
            CheckEntity(building.Id, entities);
            CheckNodeName(building.NodeName, names);
            if (!players.TryGetValue(building.Owner, out var player)
                || !content.FactionsById[player.FactionId].BuildingIds.Contains(building.ContentId))
                Fail($"invalid owner or building reference for entity {building.Id}");
            if (!LegacyContentAdapter.TryBuildingKind(building.ContentId, out var kind))
                Fail($"no playable adapter for building '{building.ContentId}'");
            var plan = content.BuildingsById[building.ContentId].Construction;
            if (building.QuarterTurns is not (0 or 2) || building.Width != plan.Width || building.Depth != plan.Depth
                || !Positive(building.ColliderHeight))
                Fail($"invalid footprint or rotation for building {building.Id}");
            if (kind == BuildingKind.TankFactory && !building.IsStartingFactory)
                Fail($"starting tank factory {building.Id} must use the factory view");
            if (building.IsStartingFactory)
            {
                var placement = new BuildingPlacement(new PlayerId(building.Owner), kind,
                    building.Position.ToSimulation(), building.QuarterTurns);
                if (kind != BuildingKind.TankFactory || building.Exit is null
                    || placement.ProductionExit(plan) != building.Exit.ToSimulation())
                    Fail($"starting factory {building.Id} requires the standard factory exit");
            }
            if (kind == BuildingKind.Barracks && building.Exit is null)
                Fail($"barracks {building.Id} requires an exit");
            if (building.LegacyExit is not null && (scenario.Id != ScenarioLoader.DepotId || kind != BuildingKind.Headquarters))
                Fail($"unexpected legacy exit for building {building.Id}");
            Place(building.NodeName, building.Footprint().ToSimulation(), bounds, occupied);
        }

        foreach (var player in scenario.Players)
        {
            if (!scenario.Buildings.Any(building => building.Owner == player.Id && building.ContentId == "headquarters"))
                Fail($"player {player.Id} has no headquarters for the victory rule");
            CheckWalkable(player.Spawn, $"player {player.Id} spawn", bounds, clearance, occupied);
        }
        foreach (var building in scenario.Buildings)
        {
            if (building.Exit is { } exit)
                CheckWalkable(exit, $"building {building.Id} exit", bounds, clearance, occupied);
            if (building.LegacyExit is { } legacyExit)
                CheckWalkable(legacyExit, $"building {building.Id} legacy exit", bounds, clearance, occupied);
        }
        var unitPositions = new HashSet<MapPoint>();
        foreach (var unit in scenario.Units)
        {
            CheckEntity(unit.Id, entities);
            if (!players.TryGetValue(unit.Owner, out var player)
                || !content.FactionsById[player.FactionId].UnitIds.Contains(unit.ContentId))
                Fail($"invalid owner or unit reference for entity {unit.Id}");
            if (!LegacyContentAdapter.TryUnitKind(unit.ContentId, out var kind))
                Fail($"no playable adapter for unit '{unit.ContentId}'");
            if (!unitPositions.Add(unit.Position))
                Fail($"overlapping starting unit {unit.Id}");
            if (kind.IsAirborne())
            {
                if (!bounds.Contains(unit.Position.ToSimulation()))
                    Fail($"unit {unit.Id} is outside the battlefield");
            }
            else
                CheckWalkable(unit.Position, $"unit {unit.Id}", bounds, clearance, occupied);
        }

        var coverIds = new HashSet<string>(StringComparer.Ordinal);
        var coverNames = new HashSet<string>(StringComparer.Ordinal);
        var coverAreas = new List<(string Name, ConstructionBounds Area)>();
        foreach (var cover in scenario.CoverZones)
        {
            CheckId(cover.Id, coverIds);
            CheckNodeName(cover.NodeName, coverNames);
            var area = cover.Bounds.ToSimulation();
            if (occupied.Any(item => item.Area.Overlaps(area)))
                Fail($"cover '{cover.Id}' overlaps a solid object");
            Place(cover.NodeName, area, bounds, coverAreas);
        }

        var sectorNames = new HashSet<string>(StringComparer.Ordinal);
        var sectorAreas = new List<(string Name, ConstructionBounds Area)>();
        var sectorCodes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var sector in scenario.Sectors)
        {
            CheckEntity(sector.Id, entities);
            CheckNodeName(sector.NodeName, sectorNames);
            if (string.IsNullOrWhiteSpace(sector.Code) || string.IsNullOrWhiteSpace(sector.Label) || !sectorCodes.Add(sector.Code))
                Fail($"invalid or duplicate sector label/code for {sector.Id}");
            CheckWalkable(sector.Position, $"sector {sector.Id}", bounds, clearance, occupied);
            var radius = content.Rules.CaptureRadiusMeters;
            if (radius > 0)
                Place(sector.NodeName, MapRectangle.Centered(sector.Position, radius * 2, radius * 2).ToSimulation(), bounds, sectorAreas);
        }

        if (!scenario.ResourceNodes.IsDefault)
        {
            RequireItems(scenario.ResourceNodes, "resourceNodes");
            var resourceIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var resource in scenario.ResourceNodes)
            {
                CheckId(resource.Id, resourceIds);
                if (resource.Stock < 0 || !bounds.Contains(resource.Position.ToSimulation())
                    || resource.InteractionRadius is { } radius && (!float.IsFinite(radius) || radius is < 1 or > 12))
                    Fail($"invalid resource node '{resource.Id}'");
            }
        }
    }

    private static void RequireItems<T>(ImmutableArray<T> items, string name) where T : class
    {
        if (items.IsDefault || items.Any(item => item is null))
            Fail($"{name} must be an array without null entries");
    }

    private static bool Positive(float value) => float.IsFinite(value) && value > 0;

    private static void CheckId(string id, HashSet<string> ids)
    {
        if (!StableId().IsMatch(id) || !ids.Add(id))
            Fail($"invalid or duplicate ID '{id}'");
    }

    private static void CheckNodeName(string name, HashSet<string> names)
    {
        if (!NodeLabel().IsMatch(name) || !names.Add(name))
            Fail($"invalid or duplicate node name '{name}'");
    }

    private static void CheckEntity(int id, HashSet<int> ids)
    {
        if (id <= 0 || !ids.Add(id))
            Fail($"invalid or duplicate entity ID {id}");
    }

    private static void Place(string name, ConstructionBounds area, ConstructionBounds bounds,
        List<(string Name, ConstructionBounds Area)> occupied)
    {
        if (!bounds.Contains(area) || occupied.Any(item => item.Area.Overlaps(area)))
            Fail($"placement '{name}' overlaps another placement or is outside the battlefield");
        occupied.Add((name, area));
    }

    private static void CheckWalkable(MapPoint position, string name, ConstructionBounds bounds, float clearance,
        List<(string Name, ConstructionBounds Area)> occupied)
    {
        var point = position.ToSimulation();
        // A point on the edge of a navigation cut-out is on the mesh boundary.
        if (!bounds.Contains(point, -clearance)
            || occupied.Any(item => item.Area.Contains(point, MathF.Max(0, clearance - 0.001f))))
            Fail($"{name} is outside the walkable area");
    }

    [DoesNotReturn]
    private static void Fail(string message) => throw new InvalidDataException($"Invalid scenario: {message}.");

    [GeneratedRegex("^[a-z][a-z0-9_]*\\z", RegexOptions.CultureInvariant)]
    private static partial Regex StableId();

    [GeneratedRegex("^[a-zA-Z][a-zA-Z0-9_]*\\z", RegexOptions.CultureInvariant)]
    private static partial Regex NodeLabel();
}
