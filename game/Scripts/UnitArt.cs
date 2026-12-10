using Godot;

namespace IronDominion.Game;

internal sealed class UnitArt(Color identification, bool local)
{
    private InfantryArt? _engineers;
    private InfantryArt? _antiTank;
    private Mesh? _airDefense;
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
