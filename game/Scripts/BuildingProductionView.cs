using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed class BuildingProductionView
{
    private const int OpeningTicks = 8;
    private const int ClosingStartsAt = 22;
    private const int ClosedAt = 32;
    private static readonly Color Waiting = new("ffb754");
    private static readonly Color Dispatching = new("97f7cf");
    private static readonly Color Idle = new("61756a");

    private readonly MeshInstance3D? _shutter;
    private readonly StandardMaterial3D _lamp = new()
    {
        AlbedoColor = Idle,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

    public BuildingProductionView(Node3D body, BuildingKind kind, ConstructionDefinition plan, DepotBuildingArt art)
    {
        var factory = kind == BuildingKind.TankFactory;
        if (factory)
        {
            _shutter = art.FactoryShutter(plan);
            body.AddChild(_shutter);
        }

        body.AddChild(new MeshInstance3D
        {
            Name = "ProductionBeacon",
            Position = new Vector3(plan.Width * (factory ? -0.289f : 0.398f), factory ? 2.88f : 0.46f,
                plan.Depth * (factory ? 0.467f : 0.36f)),
            Mesh = new BoxMesh { Size = factory ? new Vector3(0.20f, 0.19f, 0.13f) : new Vector3(0.30f, 0.32f, 0.30f) },
            MaterialOverride = _lamp,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    public void Update(IReadOnlyWorld world, EntityId producer)
    {
        var queue = world.TrainingQueue(producer);
        var waiting = queue.Count > 0 && queue[0].RemainingTicks == 0;
        var elapsed = world.LastTankSpawnTick(producer) is { } spawn ? world.Tick - spawn : ClosedAt;
        var opening = 0f;
        if (_shutter is { } shutter)
        {
            if (!waiting)
            {
                var ramp = elapsed < OpeningTicks ? (elapsed + 1f) / OpeningTicks
                    : (float)(ClosedAt - elapsed) / (ClosedAt - ClosingStartsAt);
                opening = Mathf.SmoothStep(0f, 1f, Mathf.Clamp(ramp, 0f, 1f));
            }
            var scale = new Vector3(1, 1f - opening * 0.95f, 1);
            if (shutter.Scale != scale)
                shutter.Scale = scale;
        }

        var light = waiting ? Waiting : opening > 0f ? Dispatching : Idle;
        if (_lamp.AlbedoColor != light)
            _lamp.AlbedoColor = light;
    }
}
