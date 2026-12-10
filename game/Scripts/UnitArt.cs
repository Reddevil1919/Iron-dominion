using Godot;

namespace IronDominion.Game;

internal sealed class UnitArt(Color identification, bool local)
{
    private InfantryArt? _engineers;
    private InfantryArt? _antiTank;
    private Mesh? _airDefense;
    private Mesh? _truck;
    private Mesh? _bulldozer;

    public Mesh UtilityModel(bool builder)
    {
        if ((builder ? _bulldozer : _truck) is { } cached)
            return cached;
        var model = new ArtMesh();
        model.Box(new(0, 0.65f, 0), new(2.3f, 0.75f, 4.2f), "3b403b");
        model.Box(new(0, 1.48f, -0.85f), new(1.9f, 1.15f, 1.55f), Identification);
        if (builder)
        {
            model.Box(new(0, 0.64f, -2.1f), new(3, 0.85f, 0.34f), "c08249");
            model.Box(new(0, 1.05f, 0.8f), new(1.74f, 0.65f, 1.4f), "9b7454");
        }
        else
            model.Box(new(0, 1.13f, 0.85f), new(2, 0.45f, 2.3f), "647463");
        foreach (var side in new[] { -1, 1 })
            model.Box(new(side * 1.12f, 0.4f, 0), new(0.5f, 0.7f, 3.4f), "282a28");
        var result = model.Build();
        if (builder) _bulldozer = result;
        else _truck = result;
        return result;
    }
    public Color Identification { get; } = identification;

    public InfantryArt Infantry { get; } = new(identification, local);
    public TankArt Tank { get; } = new(identification, local);
    public InfantryArt AntiTank => _antiTank ??= new InfantryArt(Identification, local, antiTank: true);
    public Mesh AirDefense => _airDefense ??= BuildAirDefense();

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
