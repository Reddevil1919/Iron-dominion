using Godot;

namespace IronDominion.Game;

internal sealed record TankVisualAssets(Mesh?[][] Parts, Mesh FallbackHull, Mesh FallbackTurret, Mesh FallbackGun,
    Texture2D Albedo, Texture2D Normal, Texture2D Orm)
{
    public Mesh Part(int level, int index)
    {
        var selected = Parts[level][index] ?? Parts[0][index];
        return selected ?? (index == 0 ? FallbackHull : index == 1 ? FallbackTurret : FallbackGun);
    }
}

internal static class VisualAssetRegistry
{
    // Keys use the stable content IDs. Mesh filenames and material resources are presentation metadata.
    private static readonly IReadOnlyDictionary<string, string> Roots = new Dictionary<string, string>
    {
        ["tank"] = "res://Assets/ReferenceTank/"
    };
    private static TankVisualAssets? _tank;

    public static TankVisualAssets Tank => _tank ??= LoadTank(Roots["tank"]);

    internal static TankVisualAssets LoadTank(string root)
    {
        var pieces = new[] { "hull", "turret", "gun" };
        var parts = new Mesh?[3][];
        for (var tier = 0; tier < parts.Length; tier++)
        {
            var suffix = tier == 0 ? "" : $"-lod{tier}";
            parts[tier] = pieces.Select(part => Optional<Mesh>($"{root}tank-{part}{suffix}.obj")).ToArray();
        }

        var hull = new ArtMesh();
        hull.Box(new(0, 1.11f, 0), new(2.94f, 0.68f, 4.9f), "777c65");
        foreach (var side in new[] { -1, 1 })
            hull.Box(new(side * 1.42f, 0.46f, 0), new(0.67f, 0.73f, 4.62f), "3c3d37");
        var turret = new ArtMesh();
        turret.Box(new(0, 0.40f, 0), new(2.36f, 0.63f, 2.52f), "777c65");
        var gun = new ArtMesh();
        gun.Cylinder(new(0, 0, -1.35f), new(0.24f, 2.7f, 0.24f), new Color("565955"),
            new Basis(Vector3.Right, Mathf.Pi / 2));
        return new TankVisualAssets(parts, hull.Build(), turret.Build(), gun.Build(),
            Optional<Texture2D>(root + "armor-albedo.svg") ?? Pixel("a7a393"),
            Optional<Texture2D>(root + "armor-normal.svg") ?? Pixel("8080ff"),
            Optional<Texture2D>(root + "armor-orm.svg") ?? Pixel("ffbd24"));
    }

    private static T? Optional<T>(string path) where T : Resource =>
        ResourceLoader.Exists(path) ? ResourceLoader.Load<T>(path) : null;

    private static Texture2D Pixel(string color)
    {
        using var image = Image.CreateEmpty(1, 1, false, Image.Format.Rgba8);
        image.Fill(new Color(color));
        return ImageTexture.CreateFromImage(image);
    }
}
