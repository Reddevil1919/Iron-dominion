using Godot;
using IronDominion.Domain;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

public partial class Battlefield
{
    private GraphicsSettings _graphics = null!;
    private DesertPresentation? _desertArt;
    private float _graphicsRefresh;
    private int _graphicsLevel = -1;
    private readonly Dictionary<EntityId, (MeshInstance3D View, Mesh Close, Mesh Far)> _commandPosts = new();
    private bool _desert;

    private void SetUpGraphics(ScenarioDefinition scenario)
    {
        var lighting = GetNode<WorldEnvironment>("WorldEnvironment");
        _desert = scenario.Id != ScenarioLoader.DepotId;
        if (_desert)
        {
            using var profile = GD.Load<Godot.Environment>("res://Assets/Graphics/desert-survey.tres");
            var environment = lighting.Environment;
            environment.AmbientLightColor = profile.AmbientLightColor;
            environment.AmbientLightEnergy = profile.AmbientLightEnergy;
            environment.BackgroundColor = profile.BackgroundColor;
            environment.TonemapMode = profile.TonemapMode;
            environment.FogEnabled = profile.FogEnabled;
            environment.FogLightColor = profile.FogLightColor;
            environment.FogDensity = profile.FogDensity;
            environment.FogSkyAffect = profile.FogSkyAffect;
            var sun = GetNode<DirectionalLight3D>("Sun");
            sun.Rotation = new Vector3(-0.61f, -1.14f, 0);
            sun.LightColor = new Color("ffdfb9");
            sun.LightEnergy = 1.06f;
            _desertArt = DesertPresentation.Create(this, scenario);
        }
        else if (_graphics.Preset == GraphicsPreset.High)
            DepotLighting.Configure(this, lighting);
        ApplyGraphics();
    }

    private void ApplyGraphics()
    {
        var quality = _graphics.Quality;
        var sun = GetNode<DirectionalLight3D>("Sun");
        var viewport = GetViewport();
        sun.DirectionalShadowMaxDistance = quality.ShadowDistance;
        sun.DirectionalShadowMode = _graphics.Preset == GraphicsPreset.Low
            ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits;
        viewport.Msaa3D = _graphics.Preset == GraphicsPreset.High && DisplayServer.GetName() != "headless"
            ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
        var environment = GetNode<WorldEnvironment>("WorldEnvironment").Environment;
        environment.SsaoEnabled = RenderingServer.GetCurrentRenderingMethod() == "forward_plus"
            && _graphics.Preset == GraphicsPreset.High;
        if (!_desert && environment.VolumetricFogEnabled)
            environment.VolumetricFogEnabled = _graphics.Preset == GraphicsPreset.High;
        environment.SsaoIntensity = 0.9f;
        environment.SsaoRadius = 0.8f;
        _desertArt?.SetDetail(quality.Detail);
        RefreshGraphics(0, force: true);
    }

    private void RefreshGraphics(double delta, bool force = false)
    {
        _graphicsRefresh -= (float)delta;
        if (!force && _graphicsRefresh > 0)
            return;
        _graphicsRefresh = 0.14f;
        var camera = GetViewport().GetCamera3D();
        if (camera is null)
            return;
        var level = _graphics.Quality.Level(camera.Size);
        if (!force && level == _graphicsLevel)
            return;
        _graphicsLevel = level;
        foreach (var view in _views)
            view.SetVisualLod(level);
        foreach (var (_, (view, close, far)) in _commandPosts)
            view.Mesh = level == 2 ? far : close;
    }

    private void PresentBuildingDamage(IReadOnlyWorld world)
    {
        if (_feedback is null)
            return;

        foreach (var (id, body) in _buildings)
        {
            if (!body.Visible || (world.Tick + id.Value) % 12 != 0
                || !_healthBars.TryGetValue(id, out var bar) || bar.Remaining is <= 0 or > 0.33)
                continue;
            var height = body.GetNode<MeshInstance3D>("Base").GetAabb().Size.Y;
            _feedback.BuildingSmoke(id, world.Tick, body.GlobalPosition + Vector3.Up * (height * 0.78f));
        }
    }

    public Godot.Collections.Dictionary GetGraphicsDiagnostics()
    {
        var visible = _views.Where(view => view.IsVisibleInTree()).ToArray();
        return new Godot.Collections.Dictionary
        {
            ["preset"] = _graphics.Preset.ToString(),
            ["renderer"] = RenderingServer.GetCurrentRenderingMethod(),
            ["lod"] = _graphicsLevel,
            ["visible_actors"] = visible.Length,
            ["actors_in_lod0"] = visible.Count(view => view.VisualLevel == 0),
            ["actors_in_lod1"] = visible.Count(view => view.VisualLevel == 1),
            ["actors_in_lod2"] = visible.Count(view => view.VisualLevel == 2),
            ["active_effects"] = _feedback?.ActiveParticles ?? 0,
            ["draw_calls"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
            ["visible_meshes"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame),
            ["primitives"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
            ["texture_bytes"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TextureMemUsed),
            ["video_bytes"] = RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.VideoMemUsed)
        };
    }

#if DEBUG
    public void RefreshGraphicsFixture() => RefreshGraphics(0, force: true);

    public bool ValidateDesertKit()
    {
        if (!_buildingArt.DesertKitEnabled)
            return false;
        foreach (var (kind, definition) in _buildingDefinitions)
        {
            if (definition.Construction is not { } plan
                || DesertKit.Building(kind, plan, _teamMaterials[LocalPlayer].AlbedoColor, reduced: false) is not { } mesh)
                return false;
            using (mesh)
            {
                var bounds = mesh.GetAabb();
                if (bounds.Position.X < -plan.Width * 0.5f || bounds.End.X > plan.Width * 0.5f
                    || bounds.Position.Z < -plan.Depth * 0.5f || bounds.End.Z > plan.Depth * 0.5f
                    || mesh.GetSurfaceCount() != 1)
                    return false;
            }
        }
        var scenery = GetNode<Node3D>("DesertDressing");
        return scenery.GetChildCount() > 80 && scenery.GetChildren().All(child => child is not CollisionObject3D)
            && new[] { "support_truck", "support_builder", "support_defense", "support_helicopter", "namaqualand_rock" }
                .All(key => DesertKit.Load(key) is not null);
    }

    public Godot.Collections.Dictionary ValidateGraphicsAssets()
    {
        var fallback = VisualAssetRegistry.LoadTank("res://Assets/Graphics/missing/");
        return new Godot.Collections.Dictionary
        {
            ["fallback"] = fallback.Part(0, 0).GetAabb().Size.X > 0 && fallback.Albedo.GetWidth() == 1,
            ["tank_close"] = TriangleCount(VisualAssetRegistry.Tank, 0),
            ["tank_mid"] = TriangleCount(VisualAssetRegistry.Tank, 1),
            ["tank_far"] = TriangleCount(VisualAssetRegistry.Tank, 2),
            ["rifle_close"] = Triangles(_unitArt[LocalPlayer].Infantry.MeshFor(0)),
            ["rifle_far"] = Triangles(_unitArt[LocalPlayer].Infantry.MeshFor(2)),
            ["hq_close"] = Triangles(_commandPosts.Values.First().Close),
            ["hq_far"] = Triangles(_commandPosts.Values.First().Far)
        };

        static int TriangleCount(TankVisualAssets tank, int level) =>
            Triangles(tank.Part(level, 0)) + Triangles(tank.Part(level, 1)) + Triangles(tank.Part(level, 2));

        static int Triangles(Mesh mesh)
        {
            using var arrays = mesh.SurfaceGetArrays(0);
            var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            return (indices.Length > 0 ? indices.Length : arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length) / 3;
        }
    }
#endif

    private void TrackCommandPost(EntityId id, MeshInstance3D view, ConstructionDefinition plan, Color team)
    {
        var close = view.Mesh;
        var far = _buildingArt.Model(BuildingKind.Headquarters, plan, team, reduced: true);
        _commandPosts[id] = (view, close, far);
        if (_graphicsLevel == 2)
            view.Mesh = far;
    }
}
