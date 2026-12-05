using Godot;

namespace IronDominion.Game;

internal sealed class DepotGroundArt
{
    private readonly Dictionary<(Vector2 HalfSize, bool Access), ShaderMaterial> _materials = new();

    public MeshInstance3D Foundation(float width, float depth, float front) =>
        Patch("GroundFoundation", new Vector2(width / 2f + 0.57f, depth / 2f + 0.63f), access: false,
            new Vector3(0f, 0.012f, 0f), front);

    public MeshInstance3D Access(float width, float length)
    {
        return Patch("GroundAccess", new Vector2(width / 2f, length / 2f), access: true,
            new Vector3(0f, 0.018f, -length / 2f), 0f);
    }

    private MeshInstance3D Patch(string name, Vector2 halfSize, bool access, Vector3 position, float front)
    {
        var key = (halfSize, access);
        if (!_materials.TryGetValue(key, out var material))
        {
            material = new ShaderMaterial
            {
                Shader = GD.Load<Shader>("res://Shaders/depot_building_ground.gdshader"),
                RenderPriority = access ? -3 : -4
            };
            material.SetShaderParameter("half_size", halfSize);
            material.SetShaderParameter("access_lane", access);
            _materials.Add(key, material);
        }
        return new MeshInstance3D
        {
            Name = name, Position = position, Rotation = Vector3.Up * front,
            Mesh = new PlaneMesh { Size = (halfSize + Vector2.One * 1.32f) * 2f },
            MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
    }
}
