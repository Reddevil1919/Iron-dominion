using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

/// <summary>Depot kit authored with the front facing local +Z.</summary>
internal sealed partial class DepotBuildingArt
{
    private static readonly Color Concrete = Weathered("9a9a88");
    private static readonly Color Footing = Weathered("686f65");
    private static readonly Color Steel = Weathered("778277");
    private static readonly Color Roof = Weathered("505e56");
    private static readonly Color Frame = Weathered("a6aa98");
    private static readonly Color Iron = Weathered("404b46");
    private static readonly Color Glass = new("415a62");
    private static readonly Color Paint = new("e9ce80");

    private readonly Dictionary<(BuildingKind Kind, float Width, float Depth, Color Team, bool Relay), ArrayMesh> _models = new();
    private ShaderMaterial? _surface;
    private readonly DepotGroundArt _ground = new();

    private ShaderMaterial Surface
    {
        get
        {
            if (_surface is null)
            {
                _surface = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/depot_scenery.gdshader") };
                // Actor visibility is resolved by Battlefield, separately from static scenery.
                _surface.SetShaderParameter("use_ground_visibility", false);
            }
            return _surface;
        }
    }

    public ArrayMesh Model(BuildingKind kind, ConstructionDefinition plan, Color team, bool relay = false)
    {
        var key = (kind, plan.Width, plan.Depth, team, relay);
        if (_models.TryGetValue(key, out var cached))
            return cached;

        var model = new ModelBuilder(plan.Width, plan.Depth);
        model.Box(0, 0.09f, 0, 0.98f, 0.18f, 0.98f, Footing);
        switch (kind)
        {
            case BuildingKind.Headquarters: Headquarters(model, team); break;
            case BuildingKind.Barracks: Barracks(model, team); break;
            case BuildingKind.TankFactory: Factory(model, team); break;
            case BuildingKind.Airport:
                Airport(model, team, LocalProductionExit(kind, plan)!.Value.X / plan.Width);
                break;
            case BuildingKind.ResearchCenter: Research(model, team); break;
            case BuildingKind.SupplyCenter:
                model.Box(0, 1.3f, -0.15f, 0.9f, 2.6f, 0.61f, team);
                model.Box(0, 2.7f, -0.15f, 0.96f, 0.25f, 0.67f, Footing);
                model.Box(0, 0.4f, 0.3f, 0.77f, 0.8f, 0.27f, Footing);
                break;
            case BuildingKind.PowerPlant:
                model.Box(0, 1.4f, 0, 0.88f, 2.8f, 0.86f, Footing);
                model.Box(-0.24f, 2.6f, -0.18f, 0.2f, 5.2f, 0.24f, team);
                model.Box(0.24f, 2.6f, -0.18f, 0.2f, 5.2f, 0.24f, team);
                break;
        }
        if (relay)
            AddRelay(model);
        var mesh = model.Mesh.Build(Surface);
        _models.Add(key, mesh);
        return mesh;
    }

    // Canonical position and rotation let the simulation's offsets be used in model space.
    public static SimVector? LocalProductionExit(BuildingKind kind, ConstructionDefinition plan) =>
        new BuildingPlacement(default, kind, default, 0).ProductionExit(plan);

    public MeshInstance3D Foundation(ConstructionDefinition plan, float front = 0f) =>
        _ground.Foundation(plan.Width, plan.Depth, front);

    public MeshInstance3D Apron(float depth, float exit, float width)
    {
        var start = depth / 2 - 0.55f;
        var length = exit - start;
        var mesh = new ArtMesh();
        // Paint and surfacing outside the building footprint are purely decorative.
        foreach (var side in new[] { -1, 1 })
        {
            mesh.Box(new(side * width * 0.43f, 0.043f, -length / 2), new(0.12f, 0.014f, length), Paint);
            mesh.Box(new(side * width * 0.21f, 0.047f, -0.18f), new(width * 0.45f, 0.017f, 0.14f),
                Paint, new Basis(Vector3.Up, -side * 0.55f));
        }
        mesh.Box(new(0, 0.05f, 0), new(0.17f, 0.015f, 0.17f), Paint);
        var apron = new MeshInstance3D
        {
            Name = "ProductionApron", Position = Vector3.Back * exit, Mesh = mesh.Build(Surface),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        apron.AddChild(_ground.Access(width, length));
        return apron;
    }

    private static void Headquarters(ModelBuilder m, Color team)
    {
        m.Box(0, 1.64f, -0.025f, 0.88f, 2.92f, 0.79f, Concrete);
        m.Box(0, 3.16f, -0.025f, 0.94f, 0.24f, 0.84f, Steel);
        m.Box(-0.08f, 3.70f, -0.10f, 0.63f, 0.92f, 0.57f, Iron);
        m.Box(-0.08f, 4.25f, -0.10f, 0.69f, 0.25f, 0.63f, Roof);
        for (var pane = -2; pane <= 2; pane++)
            m.Box(-0.08f + pane * 0.122f, 3.76f, 0.187f, 0.112f, 0.61f, 0.012f, Glass);
        for (var pane = -1; pane <= 1; pane++)
            m.Box(0.237f, 3.76f, -0.10f + pane * 0.166f, 0.014f, 0.61f, 0.15f, Glass);
        m.Box(-0.08f, 3.40f, 0.192f, 0.61f, 0.10f, 0.014f, Frame);
        foreach (var side in new[] { -1, 1 })
        {
            m.Box(side * 0.32f, 1.65f, 0.376f, 0.045f, 2.94f, 0.051f, Frame);
            m.Box(side * 0.25f, 2.47f, 0.377f, 0.11f, 0.38f, 0.018f, Glass);
        }
        Entrance(m, 0, 0.378f, 0.23f, 2.22f);
        m.Box(0, 2.59f, 0.402f, 0.38f, 0.20f, 0.17f, Roof);
        m.Box(0, 2.61f, 0.489f, 0.24f, 0.10f, 0.012f, team);
        m.Box(-0.24f, 4.45f, -0.23f, 0.11f, 0.19f, 0.14f, Frame);
        m.Box(-0.24f, 5.17f, -0.23f, 0.018f, 1.50f, 0.020f, Iron);
        m.Box(-0.24f, 5.60f, -0.23f, 0.23f, 0.065f, 0.026f, Frame);
        m.Box(-0.24f, 5.34f, -0.23f, 0.15f, 0.063f, 0.024f, Frame);
        m.Box(0.28f, 3.71f, -0.19f, 0.028f, 0.82f, 0.034f, Iron);
        m.Mesh.Ellipsoid(m.At(0.28f, 4.22f, -0.19f), new(1.42f, 0.32f, 1.30f), Frame,
            new Basis(Vector3.Right, -0.52f));
    }

    private static void Barracks(ModelBuilder m, Color team)
    {
        foreach (var side in new[] { -1, 1 })
        {
            var x = side * 0.25f;
            m.Box(x, 1.36f, -0.035f, 0.39f, 2.36f, 0.74f, Steel);
            m.Box(x, 2.55f, -0.035f, 0.43f, 0.24f, 0.79f, Frame);
            m.Box(x, 2.74f, -0.035f, 0.38f, 0.24f, 0.74f, Roof);
            m.Box(x, 2.92f, -0.035f, 0.22f, 0.23f, 0.71f, Roof);
            for (var bay = -2; bay <= 2; bay++)
            {
                m.Box(x, 2.88f, bay * 0.143f, 0.39f, 0.053f, 0.009f, Steel);
                var outer = x + side * 0.197f;
                m.Box(outer, 1.73f, bay * 0.136f, 0.010f, 0.67f, 0.089f, Iron);
                m.Box(outer + side * 0.006f, 1.75f, bay * 0.136f, 0.012f, 0.48f, 0.070f, Glass);
            }
            Entrance(m, x - side * 0.09f, 0.340f, 0.13f, 1.97f);
            m.Box(x + side * 0.09f, 1.77f, 0.341f, 0.12f, 0.65f, 0.018f, Glass);
            m.Box(x, 2.22f, 0.38f, 0.31f, 0.13f, 0.10f, Roof);
            m.Box(x, 2.23f, 0.433f, 0.19f, 0.08f, 0.01f, team);
            m.Box(x, 3.11f, -0.19f, 0.07f, 0.22f, 0.09f, Frame);
        }
        m.Box(0, 0.19f, 0.137f, 0.09f, 0.04f, 0.68f, Concrete);
    }

    private static void AddRelay(ModelBuilder m)
    {
        m.Box(0.25f, 3.12f, 0.09f, 0.10f, 0.23f, 0.13f, Iron);
        m.Box(0.25f, 3.58f, 0.09f, 0.023f, 0.90f, 0.024f, Iron);
        m.Box(0.25f, 3.95f, 0.09f, 0.19f, 0.07f, 0.025f, Frame);
        foreach (var panel in new[] { -1, 0, 1 })
            m.Box(0.25f + panel * 0.07f, 3.89f, 0.102f, 0.026f, 0.38f, 0.026f, Frame);
        var slope = new Basis(Vector3.Right, -0.20f);
        for (var panel = -1; panel <= 1; panel++)
        {
            var center = m.At(-0.25f, 3.12f, panel * 0.16f);
            m.Mesh.Box(center, new(1.55f, 0.10f, 1.15f), Glass, slope);
            for (var cell = -1; cell <= 1; cell++)
                m.Mesh.Box(center + slope * new Vector3(0, 0.056f, cell * 0.32f),
                    new(1.51f, 0.014f, 0.024f), Steel, slope);
        }
    }

    private static void Factory(ModelBuilder m, Color team)
    {
        // The opening is a recessed bay so the shutter can reveal actual depth.
        m.Box(0, 1.82f, -0.158f, 0.89f, 3.28f, 0.60f, Steel);
        foreach (var side in new[] { -1, 1 })
            m.Box(side * 0.361f, 1.82f, 0.245f, 0.168f, 3.28f, 0.21f, Steel);
        m.Box(0, 1.67f, 0.144f, 0.56f, 2.98f, 0.015f, Iron);
        m.Box(0, 3.30f, 0.245f, 0.56f, 0.26f, 0.21f, Steel);
        m.Box(0, 3.50f, -0.053f, 0.94f, 0.21f, 0.84f, Roof);
        m.Box(-0.03f, 3.99f, -0.17f, 0.82f, 0.85f, 0.25f, Iron);
        m.Box(-0.03f, 4.54f, -0.17f, 0.86f, 0.23f, 0.30f, Frame);
        for (var bay = -3; bay <= 3; bay++)
        {
            m.Box(-0.03f + bay * 0.113f, 4.02f, -0.039f, 0.102f, 0.51f, 0.014f, Glass);
            foreach (var side in new[] { -1, 1 })
                m.Box(side * 0.45f, 1.93f, bay * 0.105f - 0.056f, 0.022f, 2.92f, 0.022f, Concrete);
        }
        foreach (var side in new[] { -1, 1 })
        {
            m.Box(side * 0.289f, 1.62f, 0.403f, 0.045f, 2.91f, 0.105f, Frame);
            for (var stripe = 0; stripe < 4; stripe++)
                m.Box(side * 0.289f, 0.41f + stripe * 0.22f, 0.461f, 0.039f, 0.09f, 0.019f, Paint);
        }
        m.Box(0, 3.26f, 0.395f, 0.68f, 0.20f, 0.16f, Iron);
        m.Box(0, 3.28f, 0.478f, 0.40f, 0.095f, 0.013f, team);
        Entrance(m, 0.375f, 0.356f, 0.095f, 1.94f);
    }

    private static void Airport(ModelBuilder m, Color team, float offset)
    {
        m.Box(0, 0.21f, 0, 0.95f, 0.15f, 0.95f, Concrete);
        m.Box(offset, 0.29f, 0, 0.53f, 0.025f, 0.76f, Roof);
        foreach (var side in new[] { -1, 1 })
        {
            m.Box(offset + side * 0.25f, 0.309f, 0, 0.013f, 0.02f, 0.72f, Paint);
            m.Box(offset, 0.31f, side * 0.36f, 0.50f, 0.02f, 0.013f, Paint);
            m.Box(offset + side * 0.085f, 0.32f, 0, 0.029f, 0.02f, 0.29f, Paint);
            for (var light = -1; light <= 1; light++)
                m.Box(offset + side * 0.273f, 0.34f, light * 0.30f, 0.020f, 0.12f, 0.026f, Paint);
        }
        m.Box(offset, 0.319f, 0, 0.18f, 0.02f, 0.036f, Paint);
        m.Box(-0.35f, 1.08f, -1f / 3, 0.17f, 1.60f, 0.18f, Steel);
        m.Box(-0.35f, 1.89f, -1f / 3, 0.22f, 0.16f, 0.24f, Concrete);
        m.Box(-0.35f, 2.26f, -1f / 3, 0.211f, 0.66f, 0.224f, Glass);
        m.Box(-0.35f, 2.65f, -1f / 3, 0.229f, 0.18f, 0.248f, Roof);
        m.Box(-0.35f, 2.70f, -0.208f, 0.16f, 0.08f, 0.008f, team);
        m.Box(-0.39f, 2.85f, -0.39f, 0.012f, 0.29f, 0.014f, Iron);
        Entrance(m, -0.35f, -0.239f, 0.10f, 1.48f);
    }

    private static void Research(ModelBuilder m, Color team)
    {
        m.Box(0, 1.50f, -0.021f, 0.88f, 2.70f, 0.80f, Concrete);
        m.Box(0, 2.87f, -0.021f, 0.93f, 0.22f, 0.84f, Roof);
        m.Box(-0.19f, 3.39f, -0.17f, 0.43f, 1.00f, 0.39f, Steel);
        m.Box(-0.19f, 3.94f, -0.17f, 0.45f, 0.15f, 0.43f, Frame);
        foreach (var x in new[] { -0.30f, -0.10f, 0.21f })
        {
            var tall = x < 0;
            var y = tall ? 4.10f : 3.61f;
            var z = tall ? -0.16f : -0.24f;
            m.Mesh.Cylinder(m.At(x, y - 0.28f, z), new(1.28f, tall ? 0.46f : 0.66f, 1.28f), Frame);
            m.Mesh.Cylinder(m.At(x, y, z), new(1.43f, 0.16f, 1.43f), Iron);
            for (var grille = -2; grille <= 2; grille++)
                m.Mesh.Box(m.At(x, y + 0.09f, z) + Vector3.Right * (grille * 0.21f),
                    new(0.07f, 0.045f, 0.96f), Steel);
        }
        m.Box(0.31f, 3.55f, 0.08f, 0.095f, 1.20f, 0.11f, Steel);
        m.Box(0.31f, 4.23f, 0.08f, 0.136f, 0.18f, 0.14f, Iron);
        m.Box(-0.19f, 1.49f, 0.394f, 0.43f, 1.08f, 0.025f, Glass);
        for (var post = -2; post <= 2; post++)
            m.Box(-0.19f + post * 0.103f, 1.50f, 0.412f, 0.013f, 1.08f, 0.021f, Frame);
        Entrance(m, 0.22f, 0.387f, 0.24f, 2.10f);
        m.Box(0.22f, 2.39f, 0.421f, 0.35f, 0.18f, 0.13f, Iron);
        m.Box(0.22f, 2.40f, 0.488f, 0.26f, 0.09f, 0.013f, team);
    }

    private static void Entrance(ModelBuilder m, float x, float z, float width, float height)
    {
        m.Box(x, height / 2 + 0.19f, z, width + 0.036f, height + 0.12f, 0.025f, Frame);
        m.Box(x, height / 2 + 0.19f, z + 0.016f, width, height, 0.020f, Iron);
        m.Box(x, 0.23f, z + 0.039f, width + 0.063f, 0.15f, 0.057f, Concrete);
        m.Box(x + width * 0.29f, height * 0.50f, z + 0.033f, 0.022f, 0.055f, 0.018f, Frame);
    }

    private static Color Weathered(string hex) => new(hex) { A = 0.57f };

    // X and Z are fractions of the legal footprint, Y is authored in metres.
    private sealed class ModelBuilder(float width, float depth)
    {
        public ArtMesh Mesh { get; } = new();
        public Vector3 At(float x, float y, float z) => new(x * width, y, z * depth);

        public void Box(float x, float y, float z, float w, float h, float d, Color color) =>
            Mesh.Box(At(x, y, z), At(w, h, d), color);
    }
}
