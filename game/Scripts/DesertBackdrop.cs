using Godot;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

/// <summary>Continuous visual landscape around the unchanged, flat tactical ground.</summary>
internal static class DesertBackdrop
{
    private const int TileLength = 140;
    private const int Divisions = 14;

    public static void Add(Node3D dressing, MapRectangle bounds, Material material)
    {
        // 1.26 km of backed terrain keeps the outside of the playable square out of view.
        for (var row = -4; row <= 4; row++)
        for (var column = -4; column <= 4; column++)
            AddTile(dressing, new Vector2(column * TileLength, row * TileLength), material, bounds);
    }

    private static void AddTile(Node3D root, Vector2 center, Material material, MapRectangle bounds)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (var z = 0; z <= Divisions; z++)
        for (var x = 0; x <= Divisions; x++)
        {
            var point = center + new Vector2(x - Divisions * 0.5f, z - Divisions * 0.5f) * (TileLength / Divisions);
            var height = Elevation(point, bounds);
            var dx = Elevation(point + Vector2.Right, bounds) - Elevation(point - Vector2.Right, bounds);
            var dz = Elevation(point + Vector2.Down, bounds) - Elevation(point - Vector2.Down, bounds);
            surface.SetNormal(new Vector3(-dx * 0.5f, 1, -dz * 0.5f).Normalized());
            surface.AddVertex(new Vector3(point.X - center.X, height, point.Y - center.Y));
        }

        var stride = Divisions + 1;
        for (var z = 0; z < Divisions; z++)
        for (var x = 0; x < Divisions; x++)
        {
            var first = z * stride + x;
            surface.AddIndex(first);
            surface.AddIndex(first + 1);
            surface.AddIndex(first + stride);
            surface.AddIndex(first + 1);
            surface.AddIndex(first + stride + 1);
            surface.AddIndex(first + stride);
        }

        root.AddChild(new MeshInstance3D
        {
            Name = "LandscapeTile",
            Position = new Vector3(center.X, 0, center.Y),
            Mesh = surface.Commit(),
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        }, forceReadableName: true);
    }

    private static float Elevation(Vector2 point, MapRectangle bounds)
    {
        var outside = Math.Max(Math.Max(bounds.MinX - point.X, point.X - bounds.MaxX),
            Math.Max(bounds.MinZ - point.Y, point.Y - bounds.MaxZ));
        var transition = Mathf.SmoothStep(7, 110, outside);
        if (transition <= 0)
            return -0.007f;

        var u = point.X;
        var v = point.Y;
        // A nearer eroded escarpment and a more broken ridge behind it give different silhouettes.
        var foldedNorth = -236 + 29 * Mathf.Sin(u * 0.019f) + 14 * Mathf.Sin(u * 0.046f);
        var foldedWest = -238 + 24 * Mathf.Sin(v * 0.018f) - 11 * Mathf.Sin(v * 0.032f);
        var north = Ridge(v - foldedNorth, 51) * (38 + 24 * Mathf.Sin(u * 0.024f) + 10 * Mathf.Cos(u * 0.094f));
        var west = Ridge(u - foldedWest, 43) * (33 + 19 * Mathf.Cos(v * 0.027f) + 9 * Mathf.Sin(v * 0.12f));
        var mountains = Ridge(v + 387 + 26 * Mathf.Sin(u * 0.015f), 84)
            * (52 + 32 * Mathf.Sin(u * 0.018f) + 21 * Mathf.Sin(u * 0.053f));
        var dunes = 6 * Mathf.Sin(u * 0.023f - v * 0.043f) + 4 * Mathf.Sin(u * 0.065f + v * 0.039f);
        return (Math.Max(mountains, Math.Max(north, west)) + dunes - 3) * transition - 0.007f;
    }

    private static float Ridge(float offset, float width)
    {
        var profile = Math.Max(0, 1 - Math.Abs(offset) / width);
        return profile * profile;
    }
}
