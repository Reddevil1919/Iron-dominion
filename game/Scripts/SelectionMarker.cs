using Godot;

namespace IronDominion.Game;

internal static class SelectionMarker
{
    private static readonly Dictionary<float, Mesh> Shapes = new();

    public static Mesh Mesh(float radius)
    {
        if (Shapes.TryGetValue(radius, out var cached))
            return cached;

        using var buffer = new SurfaceTool();
        buffer.Begin(Godot.Mesh.PrimitiveType.Triangles);
        var inner = radius - 0.14f;
        for (var arc = 0; arc < 4; arc++)
        for (var i = 0; i < 8; i++)
        {
            var start = arc * Mathf.Pi / 2f - 0.39f + i * 0.0975f;
            var end = start + 0.0975f;
            var a = Point(start, radius);
            var b = Point(end, radius);
            var c = Point(start, inner);
            var d = Point(end, inner);
            foreach (var vertex in new[] { a, c, b, b, c, d })
                buffer.AddVertex(vertex);
        }
        var mesh = buffer.Commit();
        Shapes.Add(radius, mesh);
        return mesh;

        static Vector3 Point(float angle, float distance) =>
            new(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
    }
}
