using Godot;
using static IronDominion.Game.InfantryRig;

namespace IronDominion.Game;

internal sealed class InfantryArt
{
    private static readonly Basis AlongZ = new(Vector3.Right, Mathf.Pi / 2f);

    private readonly Color _fabric;
    private readonly Color _gear;
    private readonly Color _trim;
    private readonly Color _boot;
    private readonly Color _binding;
    private readonly Color _hardware;
    private readonly Color _identification;
    private readonly bool _engineer;
    private readonly bool _antiTank;

    public ArrayMesh Mesh { get; }
    public Skin Skin { get; }
    private ArrayMesh? _reduced;
    public Mesh MeshFor(int level) => level == 0 ? Mesh : _reduced ??= Build(true);
    private readonly bool _local;
    private readonly ShaderMaterial _material;

    public InfantryArt(Color identification, bool local, bool engineer = false, bool antiTank = false)
    {
        _local = local;
        _engineer = engineer;
        _antiTank = antiTank;
        _fabric = Finish(local ? "5d695a" : "866d51", 0.20f);
        _gear = Finish(local ? "454f3d" : "56503f", 0.48f);
        _trim = Finish(local ? "353c35" : "504638", 0.48f);
        _boot = Finish(local ? "3c4039" : "554938", 0.48f);
        _binding = Finish(local ? "727660" : "958067", 0.48f);
        _hardware = Finish(local ? "626c68" : "776c60", 0.77f);
        _identification = identification.Lerp(new Color("aab4a5"), 0.12f);

        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/infantry_material.gdshader") };
        _material.SetShaderParameter("canvas_shade", local ? new Vector3(0.73f, 0.80f, 0.78f)
            : new Vector3(0.80f, 0.66f, 0.53f));
        Mesh = Build(false);
        Skin = CreateSkin();
    }

    private ArrayMesh Build(bool reduced)
    {
        var mesh = new ArtMesh(reduced);
        for (var soldier = 0; soldier < Formation.Length; soldier++)
        {
            mesh.BeginSkinCopy(Offset(soldier), soldier * BonesPerSoldier);
            AddBody(mesh, soldier, _local);
            AddSleeve(mesh, LeftShoulder);
            AddSleeve(mesh, RightShoulder);
            AddLeg(mesh, LeftHip);
            AddLeg(mesh, RightHip);
            AddEquipment(mesh);
            if (!reduced && !_engineer)
            {
                mesh.BindTo(Chest);
                mesh.Box(new Vector3(0.03f, 1.36f, -0.151f), new Vector3(0.11f, 0.15f, 0.053f), _trim);
                mesh.Box(new Vector3(0.03f, 1.28f, -0.183f), new Vector3(0.106f, 0.046f, 0.027f), _binding);
                mesh.Box(new Vector3(-0.172f, 1.31f, -0.151f), new Vector3(0.071f, 0.119f, 0.046f), _gear);
                mesh.Box(new Vector3(-0.172f, 1.41f, -0.154f), new Vector3(0.014f, 0.108f, 0.016f), _trim);
                mesh.Box(new Vector3(0.116f, 1.366f, -0.185f), new Vector3(0.062f, 0.018f, 0.014f), _binding);
            }
        }
        return mesh.Build(_material);
    }

    private static Color Finish(string color, float material) => new(new Color(color), material);

    private void AddBody(ArtMesh mesh, int soldier, bool local)
    {
        mesh.SkinnedShell(_fabric, Pelvis, Chest,
            Ring(0f, 1.49f, 0.01f, 0.165f, 0.094f, 1f),
            Ring(0f, 1.425f, 0f, 0.228f, 0.116f, 1f),
            Ring(0f, 1.27f, 0.015f, 0.188f, 0.116f, 0.90f),
            Ring(0f, 1.10f, 0.018f, 0.164f, 0.105f, 0.30f),
            Ring(0f, 0.965f, 0.01f, 0.174f, 0.103f, 0f),
            Ring(0f, 0.875f, 0f, 0.155f, 0.083f, 0f));

        mesh.BindTo(Pelvis);
        mesh.Ellipsoid(new(0f, 1.038f, 0.009f), new(0.352f, 0.088f, 0.244f), _trim);
        mesh.Box(new(0.127f, 1.01f, 0.10f), new(0.10f, 0.13f, 0.083f), _gear);
        mesh.Box(new(0f, 1.035f, -0.123f), new(0.065f, 0.039f, 0.018f), _hardware);

        mesh.BindTo(Chest);
        mesh.Ellipsoid(new(0f, 1.318f, -0.092f), new(0.39f, 0.35f, 0.156f), _gear);
        mesh.Ellipsoid(new(0f, 1.335f, 0.101f), new(0.385f, 0.33f, 0.151f), _gear);
        foreach (var x in new[] { -0.102f, 0.102f })
        {
            mesh.Ellipsoid(new(x, 1.428f, -0.005f), new(0.064f, 0.161f, 0.263f), _trim);
            mesh.Box(new(x, 1.238f, -0.168f), new(0.088f, 0.138f, 0.058f), _trim);
            mesh.Box(new(x, 1.296f, -0.201f), new(0.080f, 0.036f, 0.013f), _gear);
            mesh.Box(new(x, 1.248f, -0.201f), new(0.025f, 0.060f, 0.009f), _binding);
            mesh.Box(new(x, 1.267f, -0.209f), new(0.034f, 0.018f, 0.011f), _hardware);
        }

        AddPack(mesh, soldier, local);

        mesh.BindTo(Head);
        var skin = Finish(soldier % 2 == 0 ? "af8d73" : "8f6e57", 0.94f);
        mesh.Ellipsoid(new(0f, 1.574f, -0.014f), new(0.122f, 0.166f, 0.136f), skin);
        mesh.Ellipsoid(new(0f, 1.655f, -0.016f), new(0.169f, 0.203f, 0.188f), skin);
        mesh.Ellipsoid(new(0f, 1.653f, -0.104f), new(0.045f, 0.056f, 0.043f), skin);
        mesh.Ellipsoid(new(0f, 1.737f, 0.002f), new(0.212f, 0.171f, 0.238f), _gear);
        mesh.Ellipsoid(new(0f, 1.704f, -0.022f), new(0.219f, 0.078f, 0.229f), _trim);
        mesh.Ellipsoid(new(0f, 1.684f, -0.099f), new(0.158f, 0.034f, 0.090f), Finish("343b39", 0.77f));
        mesh.Box(new(0f, 1.806f, 0.022f), new(0.104f, 0.023f, 0.098f), _identification);
        foreach (var side in new[] { -1, 1 })
            mesh.Box(new(side * 0.101f, 1.742f, 0.020f), new(0.018f, 0.026f, 0.105f), _hardware);
        if (_engineer)
        {
            mesh.Box(new(0f, 1.642f, -0.111f), new(0.174f, 0.105f, 0.046f), Finish("343e42", 0.48f));
            mesh.Box(new(0f, 1.660f, -0.140f), new(0.122f, 0.039f, 0.014f), Finish("406a6c", 0.77f));
        }
    }

    private void AddPack(ArtMesh mesh, int soldier, bool local)
    {
        const float packCenter = 0.17f;
        var packDepth = local ? 0.155f : 0.113f;
        var face = packCenter + packDepth;
        if (_engineer)
        {
            var canvas = Finish(local ? "9c743f" : "ad814b", 0.48f);
            var tape = Finish("e4b662", 0.48f);
            mesh.Ellipsoid(new(0f, 1.316f, 0.243f), new(0.36f, 0.33f, 0.205f), canvas);
            mesh.Box(new(0f, 1.352f, 0.343f), new(0.234f, 0.103f, 0.025f), _trim);
            mesh.Box(new(0f, 1.358f, 0.358f), new(0.206f, 0.068f, 0.015f), _identification);
            mesh.Box(new(0f, 1.276f, 0.336f), new(0.236f, 0.042f, 0.023f), tape);
            foreach (var side in new[] { -1, 1 })
            {
                mesh.Cylinder(new(side * 0.153f, 1.291f, 0.271f), new(0.104f, 0.25f, 0.104f), _gear);
                mesh.Cylinder(new(side * 0.153f, 1.365f, 0.271f), new(0.112f, 0.043f, 0.112f), tape);
                mesh.Cylinder(new(side * 0.153f, 1.423f, 0.271f), new(0.042f, 0.039f, 0.042f), _hardware);
            }
            return;
        }

        mesh.Ellipsoid(new(0f, 1.285f, packCenter), new(0.31f, 0.332f, packDepth * 2f), _gear);
        mesh.Box(new(0f, 1.351f, face - 0.019f), new(0.223f, 0.107f, 0.052f), _trim);
        mesh.Box(new(0f, 1.357f, face + 0.009f), new(0.185f, 0.061f, 0.016f), _identification);
        for (var row = 0; row < 3; row++)
            mesh.Box(new(0f, 1.216f + row * 0.033f, face - 0.028f + row * 0.007f),
                new(0.219f, 0.015f, 0.037f), _binding);
        foreach (var side in new[] { -1, 1 })
            mesh.Ellipsoid(new(side * 0.132f, 1.283f, 0.199f), new(0.047f, 0.219f, 0.12f), _trim);
        if (soldier % 2 == 0)
            mesh.Cylinder(new(0.151f, 1.298f, 0.234f), new(0.073f, 0.143f, 0.080f), _gear);
    }

    private void AddSleeve(ArtMesh mesh, int shoulder)
    {
        var x = Joints[shoulder].BindPosition.X;
        var y = ShoulderHeight;
        mesh.SkinnedShell(_fabric, shoulder, shoulder + 1,
            Ring(x, y + 0.055f, 0f, 0.060f, 0.066f, 0f),
            Ring(x, y - 0.065f, 0f, 0.067f, 0.064f, 0f),
            Ring(x, y - 0.20f, 0f, 0.050f, 0.051f, 0.1f),
            Ring(x, y - UpperArmLength, 0f, 0.050f, 0.048f, 0.5f),
            Ring(x, y - 0.36f, 0f, 0.048f, 0.043f, 0.9f),
            Ring(x, y - 0.51f, 0f, 0.043f, 0.034f, 1f),
            Ring(x, y - 0.554f, 0f, 0.034f, 0.030f, 1f));
        mesh.BindTo(shoulder);
        var side = Mathf.Sign(x);
        mesh.Ellipsoid(new(x + side * 0.057f, y - 0.079f, 0f), new(0.047f, 0.118f, 0.107f), _trim);
        mesh.Ellipsoid(new(x + side * 0.078f, y - 0.079f, 0f), new(0.023f, 0.083f, 0.078f), _identification);
        mesh.BindTo(shoulder + 1);
        mesh.Ellipsoid(new(x, y - 0.326f, 0.043f), new(0.094f, 0.105f, 0.049f), _binding);
        mesh.BindTo(shoulder + 2);
        mesh.Ellipsoid(new(x, y - 0.563f, -0.012f), new(0.072f, 0.113f, 0.073f), _trim);
    }

    private void AddLeg(ArtMesh mesh, int joint)
    {
        var x = Joints[joint].BindPosition.X;
        mesh.SkinnedShell(_fabric, joint, joint + 1,
            Ring(x * 0.88f, 1.00f, 0.009f, 0.091f, 0.100f, 0f),
            Ring(x, 0.824f, 0.014f, 0.094f, 0.103f, 0f),
            Ring(x, 0.65f, 0.009f, 0.073f, 0.078f, 0.08f),
            Ring(x, 0.51f, -0.004f, 0.066f, 0.068f, 0.50f),
            Ring(x, 0.38f, 0.012f, 0.065f, 0.072f, 0.96f),
            Ring(x, 0.255f, 0.018f, 0.061f, 0.060f, 1f),
            Ring(x, 0.142f, 0.008f, 0.048f, 0.054f, 1f));

        mesh.BindTo(joint);
        mesh.Ellipsoid(new(x * 1.54f, 0.783f, -0.025f), new(0.083f, 0.179f, 0.106f), _gear);
        mesh.BindTo(joint + 1);
        mesh.Ellipsoid(new(x, 0.486f, -0.069f), new(0.135f, 0.162f, 0.064f), _trim);
        mesh.Ellipsoid(new(x, 0.481f, -0.088f), new(0.101f, 0.115f, 0.048f), _binding);
        mesh.Box(new(x, 0.446f, -0.107f), new(0.063f, 0.015f, 0.013f), _hardware);
        mesh.BindTo(joint + 2);
        mesh.Ellipsoid(new(x, 0.089f, -0.065f), new(0.124f, 0.157f, 0.257f), _boot);
        mesh.Ellipsoid(new(x, 0.121f, 0.009f), new(0.112f, 0.188f, 0.131f), _boot);
        mesh.Box(new(x, 0.027f, -0.065f), new(0.117f, 0.038f, 0.231f), _trim);
        for (var eyelet = 0; eyelet < 3; eyelet++)
            mesh.Box(new(x, 0.153f - 0.009f * eyelet, -0.055f - 0.023f * eyelet),
                new(0.057f, 0.014f, 0.018f), _binding);
    }

    private void AddEquipment(ArtMesh mesh)
    {
        mesh.BindTo(Equipment);
        var origin = EquipmentPosition;
        var metal = Finish("343a37", 0.77f);
        if (_engineer)
        {
            mesh.Box(origin + new Vector3(0f, 0f, -0.085f), new(0.074f, 0.083f, 0.26f), Finish("b57f3c", 0.48f));
            mesh.Box(origin + new Vector3(0f, -0.047f, 0.023f), new(0.075f, 0.123f, 0.099f), _trim);
            mesh.Cylinder(origin + new Vector3(0f, 0.005f, -0.279f), new(0.049f, 0.139f, 0.049f), metal, AlongZ);
            mesh.Cylinder(origin + new Vector3(0f, 0.005f, -0.366f), new(0.023f, 0.068f, 0.023f), Finish("bb985f", 0.77f), AlongZ);
            return;
        }
        if (_antiTank)
        {
            mesh.Cylinder(origin + new Vector3(0f, 0.048f, -0.13f), new(0.143f, 0.84f, 0.143f), metal, AlongZ);
            mesh.Cylinder(origin + new Vector3(0f, 0.048f, -0.49f), new(0.19f, 0.12f, 0.19f), _identification, AlongZ);
            mesh.Box(origin + new Vector3(0f, -0.04f, 0f), new(0.083f, 0.15f, 0.11f), _trim);
            return;
        }
        mesh.Box(origin + new Vector3(0f, 0f, -0.105f), new(0.058f, 0.087f, 0.333f), metal);
        mesh.Box(origin + new Vector3(0f, -0.016f, 0.169f), new(0.060f, 0.075f, 0.236f), _trim);
        mesh.Ellipsoid(origin + new Vector3(0f, -0.059f, -0.015f), new(0.056f, 0.127f, 0.080f), _trim);
        mesh.Cylinder(origin + new Vector3(0f, 0.005f, -0.330f), new(0.035f, 0.138f, 0.035f), metal, AlongZ);
        mesh.Box(origin + new Vector3(0f, 0.068f, -0.075f), new(0.038f, 0.046f, 0.075f), metal);
    }

    private static ArtMesh.Contour Ring(float x, float y, float z, float radiusX, float radiusZ, float blend) =>
        new(new Vector3(x, y, z), new Vector2(radiusX, radiusZ), blend);
}
