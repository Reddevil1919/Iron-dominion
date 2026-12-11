using Godot;

namespace IronDominion.Game;

internal sealed class ArtMesh(bool reduced = false)
{
    private static readonly StandardMaterial3D Surface = new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = 0.86f
    };

    private static readonly Geometry Cube = Geometry.From(new BoxMesh());
    private static readonly Geometry Round = Geometry.From(new CylinderMesh { Height = 1f, RadialSegments = 12, Rings = 1 });
    private static readonly Geometry Sphere = Geometry.From(new SphereMesh { RadialSegments = 10, Rings = 5 });
    private static readonly Geometry RoundLow = Geometry.From(new CylinderMesh { Height = 1f, RadialSegments = 6, Rings = 0 });
    private static readonly Geometry SphereLow = Geometry.From(new SphereMesh { RadialSegments = 6, Rings = 2 });
    private static readonly Geometry Cone = Geometry.From(new CylinderMesh
    {
        Height = 1f, TopRadius = 0f, RadialSegments = 7, Rings = 1
    });

    private readonly List<Vector3> _vertices = new();
    private readonly List<Vector3> _normals = new();
    private readonly List<Color> _colors = new();
    private readonly List<int> _indices = new();
    private readonly List<Vector2> _clothCoordinates = new();
    private readonly List<Vector2> _seamCoordinates = new();
    private readonly List<int> _bones = new();
    private readonly List<float> _weights = new();
    private Vector3 _origin;
    private int _boneOffset = -1;
    private int _bone;

    public void BeginSkinCopy(Vector3 origin, int boneOffset)
    {
        _origin = origin;
        _boneOffset = boneOffset;
    }

    public void BindTo(int bone) => _bone = bone;

    public void Box(Vector3 center, Vector3 size, string color) => Box(center, size, new Color(color));

    public void Box(Vector3 center, Vector3 size, Color color, Basis? rotation = null) =>
        Add(Cube, center, size, color, rotation ?? Basis.Identity);

    public void Cylinder(Vector3 center, Vector3 size, Color color, Basis? rotation = null) =>
        Add(reduced ? RoundLow : Round, center, size, color, rotation ?? Basis.Identity);

    public void Ellipsoid(Vector3 center, Vector3 size, string color, Basis? rotation = null) =>
        Add(reduced ? SphereLow : Sphere, center, size, new Color(color), rotation ?? Basis.Identity);

    public void Ellipsoid(Vector3 center, Vector3 size, Color color, Basis? rotation = null) =>
        Add(reduced ? SphereLow : Sphere, center, size, color, rotation ?? Basis.Identity);

    // Rings are ordered from top to bottom. Blends follow the cloth across a joint.
    public void SkinnedShell(Color color, int bone, int nextBone, params Contour[] rings)
    {
        var sides = reduced ? 6 : 10;
        var ringWidth = sides + 1;
        var first = _vertices.Count;
        foreach (var ring in rings)
        {
            // Split the wrap so stitching stays in the same place as the shell bends.
            for (var side = 0; side <= sides; side++)
            {
                var angle = (side % sides) * Mathf.Tau / sides;
                var radial = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var point = ring.Center + new Vector3(radial.X * ring.Radius.X, 0f, radial.Z * ring.Radius.Y);
                var normal = new Vector3(radial.X / ring.Radius.X, 0f, radial.Z / ring.Radius.Y).Normalized();
                AddVertex(point, normal, color, bone, nextBone, ring.Blend, new Vector2((float)side / sides, 1f));
            }
        }

        for (var row = 0; row < rings.Length - 1; row++)
        for (var side = 0; side < sides; side++)
        {
            var a = first + row * ringWidth + side;
            var b = a + 1;
            _indices.AddRange([a, b, a + ringWidth, b, b + ringWidth, a + ringWidth]);
        }
    }

    public void FacetedRock(Vector3 center, Vector3 size, Color color, float phase)
    {
        const int sides = 8;
        var vertices = new Vector3[2 * sides];
        for (var side = 0; side < sides; side++)
        {
            var a = (side + 0.5f) * Mathf.Tau / sides;
            var irregular = 0.95f + Mathf.Sin(a * 3 + phase) * 0.05f;
            var radial = new Vector3(Mathf.Cos(a) * size.X, 0, Mathf.Sin(a) * size.Z) * irregular * 0.5f;
            vertices[side] = center + radial - Vector3.Up * size.Y * 0.5f;
            vertices[side + sides] = center + radial * (0.61f + 0.09f * Mathf.Cos(a + phase))
                + new Vector3(size.X * 0.10f, size.Y * (0.36f + 0.14f * Mathf.Sin(a * 2 + phase)), -size.Z * 0.06f);
        }
        var top = center + Vector3.Up * size.Y * 0.48f;
        for (var side = 0; side < sides; side++)
        {
            var next = (side + 1) % sides;
            var face = color.Lerp(color.Darkened(0.18f), (1 + Mathf.Sin(side * 2 + phase)) * 0.5f);
            Triangle(vertices[side], vertices[next], vertices[side + sides], face);
            Triangle(vertices[next], vertices[next + sides], vertices[side + sides], face);
            Triangle(vertices[side + sides], vertices[next + sides], top, color.Lightened(0.065f));
        }
    }

    private void Triangle(Vector3 first, Vector3 second, Vector3 third, Color color)
    {
        var normal = (third - first).Cross(second - first).Normalized();
        var start = _vertices.Count;
        AddVertex(first, normal, color, _bone, _bone, 0);
        AddVertex(second, normal, color, _bone, _bone, 0);
        AddVertex(third, normal, color, _bone, _bone, 0);
        _indices.AddRange([start, start + 1, start + 2]);
    }

    public readonly record struct Contour(Vector3 Center, Vector2 Radius, float Blend);

    public void Conifer(Vector3 center, Vector3 size, Color color) =>
        Add(Cone, center, size, color, Basis.Identity);

    private void Add(Geometry geometry, Vector3 center, Vector3 size, Color color, Basis rotation)
    {
        var firstVertex = _vertices.Count;
        var transform = rotation.ScaledLocal(size);
        var normalTransform = transform.Inverse().Transposed();
        for (var i = 0; i < geometry.Vertices.Length; i++)
        {
            var point = center + transform * geometry.Vertices[i];
            var normal = (normalTransform * geometry.Normals[i]).Normalized();
            AddVertex(point, normal, color, _bone, _bone, 0f);
        }

        foreach (var index in geometry.Indices)
            _indices.Add(firstVertex + index);
    }

    private void AddVertex(Vector3 point, Vector3 normal, Color color, int bone, int nextBone, float blend, Vector2 seam = default)
    {
        _vertices.Add(point + _origin);
        _normals.Add(normal);
        _colors.Add(color);
        if (_boneOffset < 0)
            return;

        _clothCoordinates.Add(new Vector2(point.X + point.Z * 0.78f, point.Y + point.Z * 0.33f));
        _seamCoordinates.Add(seam);
        _bones.AddRange([_boneOffset + bone, _boneOffset + nextBone, 0, 0]);
        _weights.AddRange([1f - blend, blend, 0f, 0f]);
    }

    public ArrayMesh Build(Material? material = null)
    {
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        if (_boneOffset >= 0)
        {
            arrays[(int)Mesh.ArrayType.TexUV] = _clothCoordinates.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _seamCoordinates.ToArray();
            arrays[(int)Mesh.ArrayType.Bones] = _bones.ToArray();
            arrays[(int)Mesh.ArrayType.Weights] = _weights.ToArray();
        }

        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material ?? Surface);
        return mesh;
    }

    private sealed record Geometry(Vector3[] Vertices, Vector3[] Normals, int[] Indices)
    {
        public static Geometry From(PrimitiveMesh mesh)
        {
            using (mesh)
            {
                using var arrays = mesh.GetMeshArrays();
                return new Geometry(arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(),
                    arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(),
                    arrays[(int)Mesh.ArrayType.Index].AsInt32Array());
            }
        }
    }
}
