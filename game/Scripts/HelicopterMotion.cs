using Godot;

namespace IronDominion.Game;

internal sealed class HelicopterMotion
{
    private readonly Node3D _airframe = new() { Name = "Airframe" };
    private readonly Node3D _rotor = new() { Name = "MainRotor", Position = new Vector3(0, 2.8f, 0) };
    private readonly Node3D _tailRotor = new() { Name = "TailRotor", Position = new Vector3(0.24f, 2.25f, 3.55f) };

    public HelicopterMotion(Node3D model, Color identification, bool desert)
    {
        model.AddChild(_airframe);
        _airframe.AddChild(_rotor);
        _airframe.AddChild(_tailRotor);

        var shell = Surface("606b62", 0.24f);
        var frame = Surface("222a30", 0.55f);
        var glazing = Surface("294153", 0.3f, roughness: 0.26f);
        var marking = new StandardMaterial3D { AlbedoColor = identification, Roughness = 0.75f };

        if (desert && DesertKit.Load("support_helicopter") is { } fuselage)
            _airframe.AddChild(new MeshInstance3D { Name = "Fuselage", Mesh = fuselage, MaterialOverride = DesertKit.Finish(identification) });
        else
        {
            AddFallbackFuselage();
        }

        for (var blade = 0; blade < 4; blade++)
        {
            var pivot = new Node3D { Rotation = Vector3.Up * (blade * Mathf.Pi / 2f) };
            _rotor.AddChild(pivot);
            Box(pivot, Vector3.Right * 1.94f, new Vector3(3.48f, 0.053f, 0.25f), frame);
            Box(pivot, Vector3.Right * 3.57f, new Vector3(0.31f, 0.06f, 0.25f), marking);
        }
        Box(_tailRotor, Vector3.Zero, new Vector3(0.09f, 1.34f, 0.14f), frame);
        Box(_tailRotor, Vector3.Zero, new Vector3(0.09f, 0.14f, 1.34f), frame);

        void AddFallbackFuselage()
        {
            Oval(_airframe, new Vector3(0, 1.27f, -0.32f), new Vector3(1.23f, 0.71f, 1.93f), shell);
            Oval(_airframe, new Vector3(0, 1.56f, -1.31f), new Vector3(0.98f, 0.57f, 0.99f), glazing);
            Oval(_airframe, new Vector3(0, 1.01f, -1.98f), new Vector3(0.26f, 0.26f, 0.28f), frame);
            Box(_airframe, new Vector3(0, 1.45f, 2.44f), new Vector3(0.42f, 0.41f, 2.9f), shell, new Vector3(-0.13f, 0, 0));
            Box(_airframe, new Vector3(0, 2.04f, 3.56f), new Vector3(0.17f, 1.18f, 0.45f), shell, new Vector3(-0.35f, 0, 0));
            Box(_airframe, new Vector3(0, 1.64f, 2.98f), new Vector3(1.62f, 0.12f, 0.42f), shell);
            Box(_airframe, new Vector3(0, 2.09f, 0.34f), new Vector3(1.22f, 0.57f, 1.67f), shell);
            Box(_airframe, new Vector3(0, 2.53f, 0), new Vector3(0.17f, 0.55f, 0.17f), frame);
            foreach (var side in new[] { -1f, 1f })
            {
                Box(_airframe, new Vector3(side * 1.04f, 1.3f, 0.34f), new Vector3(0.22f, 0.23f, 1.06f), marking);
                Box(_airframe, new Vector3(side * 1.05f, 0.39f, -0.15f), new Vector3(0.13f, 0.13f, 3.22f), frame);
                foreach (var z in new[] { -0.94f, 0.96f })
                    Box(_airframe, new Vector3(side * 0.91f, 0.63f, z), new Vector3(0.13f, 0.74f, 0.13f), frame,
                        new Vector3(0, 0, side * 0.29f));
            }
        }
    }

    public void UpdateRotors(double seconds)
    {
        const double spinUp = 0.9;
        const double initialRate = 8;
        const double flightRate = 26;
        var ramp = Math.Min(spinUp, seconds);
        // Integrate the spin-up curve from the launch tick so a load restores the blade position.
        var phase = initialRate * ramp + (flightRate - initialRate) * ramp * ramp / (2 * spinUp)
            + flightRate * (seconds - ramp);
        _rotor.Rotation = Vector3.Up * (float)(phase % Math.Tau);
        _tailRotor.Rotation = Vector3.Right * (float)(phase * 1.35 % Math.Tau);
    }

    public void UpdateTilt(float delta, float speed)
    {
        var tilt = Mathf.Clamp(speed * -0.012f, -0.18f, 0);
        _airframe.Rotation = Vector3.Right * Mathf.Lerp(_airframe.Rotation.X, tilt, 1f - Mathf.Exp(-5f * delta));
    }

    private static StandardMaterial3D Surface(string color, float metallic, float roughness = 0.65f) =>
        new() { AlbedoColor = new Color(color), Metallic = metallic, Roughness = roughness };

    private static void Box(Node3D parent, Vector3 offset, Vector3 size, Material material, Vector3 rotation = default) =>
        parent.AddChild(new MeshInstance3D { Position = offset, Rotation = rotation,
            Mesh = new BoxMesh { Size = size }, MaterialOverride = material });

    private static void Oval(Node3D parent, Vector3 offset, Vector3 size, Material material) =>
        parent.AddChild(new MeshInstance3D { Position = offset, Scale = size,
            Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 16, Rings = 8 },
            MaterialOverride = material });
}
