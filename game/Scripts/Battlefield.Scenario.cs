using Godot;
using IronDominion.Domain;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

public partial class Battlefield
{
    private static string SelectScenario(string[] args)
    {
        var index = Array.IndexOf(args, "--scenario");
        if (index < 0)
            return ScenarioLoader.DepotId;
        if (index + 1 == args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal)
            || Array.LastIndexOf(args, "--scenario") != index)
            throw new InvalidDataException("Use --scenario once, followed by a scenario ID.");
        return args[index + 1];
    }

    private void BuildScenarioGeometry(ScenarioDefinition scenario)
    {
        var terrain = GetNode<StaticBody3D>("Terrain");
        var size = RectangleSize(scenario.Bounds);
        terrain.Position = Center(scenario.Bounds, -0.25f);
        var collision = terrain.GetNode<CollisionShape3D>("GroundCollision");
        var ground = terrain.GetNode<MeshInstance3D>("GroundMesh");
        var material = scenario.TerrainAsset == ScenarioLoader.DepotTerrain
            ? ground.Mesh.SurfaceGetMaterial(0)
            : new ShaderMaterial { Shader = GD.Load<Shader>(scenario.TerrainAsset) };
        ground.Mesh = new BoxMesh { Size = new Vector3(size.X, 0.5f, size.Y), Material = material };
        collision.Shape = new BoxShape3D { Size = new Vector3(size.X, 0.5f, size.Y) };
        var camera = GetNode<RtsCamera>("CameraRig");
        camera.Configure(scenario.Camera, BattlefieldNavigation.BoxBounds(collision));
        // The headless fixture and capture harnesses can still use the scenario's reference camera.
        if (scenario.Id == ScenarioLoader.EconomicId && DisplayServer.GetName() != "headless")
            camera.FrameOpening(new SimVector(-81, 52), 76);

        foreach (var sector in scenario.Sectors)
            GetNode<Node3D>("Sectors").AddChild(new Marker3D { Name = sector.NodeName, Position = Point(sector.Position) });

        foreach (var obstacle in scenario.Obstacles)
        {
            var footprint = RectangleSize(obstacle.Bounds);
            var dimensions = new Vector3(footprint.X, obstacle.Height, footprint.Y);
            var body = new StaticBody3D { Name = obstacle.NodeName, Position = Center(obstacle.Bounds, obstacle.Height / 2),
                CollisionLayer = 5 };
            body.AddChild(new CollisionShape3D { Name = "Collision", Shape = new BoxShape3D { Size = dimensions } });
            var mesh = new MeshInstance3D { Name = "Mesh" };
            if (scenario.Id != ScenarioLoader.DepotId || obstacle.NodeName != "Roadblock")
            {
                mesh.Mesh = scenario.Id == ScenarioLoader.DepotId
                    ? new BoxMesh { Size = dimensions }
                    : DesertPresentation.RockShelf(dimensions, obstacle.Height >= 5);
            }
            body.AddChild(mesh);
            AddChild(body);
        }

        var parcels = GetNode<Node3D>("CoverZones");
        var gravelMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/depot_cover.gdshader") };
        var edgeMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.19f, 0.17f, 0.13f) };
        foreach (var cover in scenario.CoverZones)
        {
            var footprint = RectangleSize(cover.Bounds);
            var patch = new MeshInstance3D
            {
                Name = cover.NodeName, Position = Center(cover.Bounds, 0.013f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Mesh = new BoxMesh { Size = new Vector3(footprint.X, 0.05f, footprint.Y), Material = gravelMaterial }
            };
            patch.SetMeta("cover_facing", cover.Facing.ToString());
            var eastWest = cover.Facing is CoverFacing.East or CoverFacing.West;
            var edge = cover.Facing switch
            {
                CoverFacing.East => new Vector3(footprint.X / 2 - 0.35f, 0.034f, 0),
                CoverFacing.West => new Vector3(-footprint.X / 2 + 0.35f, 0.034f, 0),
                CoverFacing.North => new Vector3(0, 0.034f, -footprint.Y / 2 + 0.35f),
                _ => new Vector3(0, 0.034f, footprint.Y / 2 - 0.35f)
            };
            if (cover.Facing != CoverFacing.AllDirections)
                patch.AddChild(new MeshInstance3D
                {
                    Name = "ProtectedEdge", Position = edge, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    Mesh = new BoxMesh
                    {
                        Size = eastWest ? new Vector3(0.65f, 0.02f, footprint.Y) : new Vector3(footprint.X, 0.02f, 0.65f),
                        Material = edgeMaterial
                    }
                });
            parcels.AddChild(patch);
        }
    }

    private void AddAuthoredBuilding(ScenarioBuilding item, Building building, BuildingDefinition definition)
    {
        var body = new StaticBody3D { Name = item.NodeName, Position = Point(item.Position), CollisionLayer = 6 };
        body.AddChild(new CollisionShape3D
        {
            Name = "Collision", Position = Vector3.Up * item.ColliderHeight / 2f,
            Shape = new BoxShape3D { Size = new Vector3(item.Width, item.ColliderHeight, item.Depth) }
        });
        var direction = (item.Exit ?? item.LegacyExit) is { } exit
            ? Point(exit) - Point(item.Position)
            : (item.Owner == LocalPlayer.Value ? Vector3.Left : Vector3.Right) * 14f;
        var front = Mathf.Atan2(direction.X, direction.Z);
        body.AddChild(new Marker3D { Name = "ProductionExit", Position = direction });
        var sideFacing = Mathf.Abs(direction.X) > Mathf.Abs(direction.Z);
        var plan = definition.Construction! with { Width = sideFacing ? item.Depth : item.Width,
            Depth = sideFacing ? item.Width : item.Depth };
        var team = _teamMaterials[building.Owner!.Value].AlbedoColor;
        var facade = new MeshInstance3D
        {
            Name = "Base", Rotation = Vector3.Up * front,
            Mesh = _buildingArt.Model(definition.Kind, plan, team, item.RelayRoof)
        };
        body.AddChild(facade);
        if (building.Kind == BuildingKind.Headquarters)
            TrackCommandPost(building.Id, facade, plan, team);
        body.AddChild(_buildingArt.Foundation(plan, front));
        var apron = _buildingArt.Apron(plan.Depth, direction.Length(), ApronWidth(definition.Kind, plan.Width));
        apron.Position = direction;
        apron.Rotation = Vector3.Up * front;
        apron.Visible = building.ProductionExit.HasValue;
        body.AddChild(apron);
        AddChild(body);
        _buildings.Add(building.Id, body);
        if (building.Owner == Opponent)
            _enemyBuildings.Add(body, building.Id);
        _healthBars.Add(building.Id, new HealthBar(body, building.HitPoints, BuildingBarHeight(building.Kind), 0.115f));
    }

    private static Vector2 RectangleSize(MapRectangle area) => new(area.MaxX - area.MinX, area.MaxZ - area.MinZ);
    private static Vector3 Center(MapRectangle area, float y) => new((area.MinX + area.MaxX) / 2, y, (area.MinZ + area.MaxZ) / 2);
    private static Vector3 Point(MapPoint position) => new(position.X, 0, position.Z);
}
