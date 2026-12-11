using Godot;

namespace IronDominion.Game;

internal sealed class UnitArt(Color identification, bool local, bool desert = false)
{
    private InfantryArt? _engineers;
    private InfantryArt? _antiTank;
    private Mesh? _airDefense;
    private Mesh? _truck;
    private Mesh? _bulldozer;

    public bool Desert { get; } = desert;
    public Material? SupportFinish => Desert ? DesertKit.Finish(Identification) : null;

    public Mesh UtilityModel(bool builder)
    {
        if (Desert && DesertKit.Load(builder ? "support_builder" : "support_truck") is { } authored)
            return authored;
        if ((builder ? _bulldozer : _truck) is { } cached)
            return cached;
        var model = new ArtMesh();
        var paint = local ? "67736c" : "897458";
        var market = Identification.Lerp(new Color("a3a398"), 0.23f);
        model.Box(new(0, 0.67f, 0), new(2.12f, 0.50f, 4.19f), "3c4541");
        model.Box(new(0, 1.32f, -0.78f), new(1.80f, 0.86f, 1.53f), paint);
        model.Box(new(0, 1.81f, -0.73f), new(1.92f, 0.13f, 1.60f), "4b554e");
        model.Box(new(0, 1.51f, -1.56f), new(1.54f, 0.38f, 0.028f), "42555a");
        model.Box(new(0, 1.48f, -1.585f), new(0.084f, 0.36f, 0.036f), "5c6357");
        model.Box(new(0, 0.92f, -1.90f), new(1.89f, 0.36f, 0.55f), paint);
        model.Box(new(0, 0.92f, -2.19f), new(1.32f, 0.23f, 0.055f), "393d38");
        foreach (var side in new[] { -1, 1 })
        {
            model.Box(new(side * 0.919f, 1.53f, -0.82f), new(0.023f, 0.40f, 0.92f), "42555a");
            model.Box(new(side * 0.924f, 1.20f, -0.82f), new(0.024f, 0.22f, 1.01f), paint);
            model.Box(new(side * 0.939f, 1.22f, -0.93f), new(0.018f, 0.11f, 0.33f), market);
            model.Box(new(side * 0.71f, 0.95f, -2.226f), new(0.18f, 0.11f, 0.022f), "d1c5a4");
            if (builder)
            {
                model.Box(new(side * 1.14f, 0.46f, 0), new(0.53f, 0.78f, 3.57f), "343a35");
                for (var i = -2; i <= 2; i++)
                    model.Cylinder(new(side * 1.41f, 0.46f, i * 0.65f), new(0.54f, 0.10f, 0.54f),
                        new Color("555950"), new Basis(Vector3.Forward, Mathf.Pi / 2));
                model.Box(new Vector3(side * 0.91f, 0.76f, -1.7f), new Vector3(0.20f, 0.18f, 1.38f),
                    new Color("716653"), new Basis(Vector3.Right, 0.18f));
            }
            else
            {
                for (var i = 0; i < 3; i++)
                    model.Cylinder(new(side * 1.12f, 0.40f, i == 0 ? -1.48f : 1.57f - (i - 1) * 0.78f),
                        new(0.81f, 0.34f, 0.81f), new Color("353632"), new Basis(Vector3.Forward, Mathf.Pi / 2));
                model.Box(new(side * 0.995f, 1.25f, 0.94f), new(0.07f, 0.41f, 2.14f), "59665b");
            }
        }
        if (builder)
        {
            model.Box(new Vector3(0, 0.53f, -2.22f), new Vector3(2.80f, 0.72f, 0.18f),
                new Color("938063"), new Basis(Vector3.Right, -0.12f));
            model.Box(new(0, 0.22f, -2.29f), new(2.8f, 0.09f, 0.095f), "5d5b50");
            model.Box(new(0, 1.07f, 0.80f), new(1.74f, 0.67f, 1.65f), paint);
            model.Box(new(0, 1.429f, 1.21f), new(1.40f, 0.062f, 0.53f), "424b42");
        }
        else
        {
            model.Box(new(0, 0.98f, 0.93f), new(2.01f, 0.17f, 2.22f), "655e50");
            model.Box(new(0, 1.20f, 1.994f), new(1.97f, 0.44f, 0.09f), "59665b");
            for (var plank = -3; plank <= 3; plank++)
                model.Box(new(plank * 0.25f, 1.068f, 0.93f), new(0.014f, 0.014f, 2.02f), "797264");
        }
        var result = model.Build();
        if (builder) _bulldozer = result;
        else _truck = result;
        return result;
    }
    public Color Identification { get; } = identification;

    public InfantryArt Infantry { get; } = new(identification, local);
    public TankArt Tank { get; } = new(identification, local);
    public InfantryArt AntiTank => _antiTank ??= new InfantryArt(Identification, local, antiTank: true);
    public Mesh AirDefense => _airDefense ??= (Desert ? DesertKit.Load("support_defense") : null) ?? BuildAirDefense();

    private Mesh BuildAirDefense()
    {
        var mesh = new ArtMesh();
        mesh.Box(new(0, 0.9f, 0), new(3.1f, 1.05f, 4.7f), local ? "555e4e" : "7a6751");
        mesh.Box(new(0, 1.53f, -1.3f), new(2.35f, 0.75f, 1.5f), "48544a");
        mesh.Box(new(0, 1.72f, 0.6f), new(1.9f, 0.55f, 1.85f), "353d3c");
        var rack = new Basis(Vector3.Right, -0.34f);
        foreach (var side in new[] { -1, 1 })
        {
            mesh.Box(new(side * 0.73f, 2.17f, 0.5f), new(0.8f, 0.82f, 2.25f), Identification, rack);
            mesh.Box(new(side * 1.45f, 1.38f, 0), new(0.12f, 0.22f, 1.2f), Identification);
            for (var wheel = 0; wheel < 3; wheel++)
                mesh.Cylinder(new(side * 1.5f, 0.48f, -1.5f + 1.5f * wheel), new(0.94f, 0.44f, 0.94f),
                    new Color("30312e"), new Basis(Vector3.Forward, Mathf.Pi / 2));
        }
        return mesh.Build();
    }

    public InfantryArt Engineers => _engineers ??= new InfantryArt(Identification, local, engineer: true);
}
