using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal static class ConstructionModels
{
    public static float Height(BuildingKind kind) => kind switch
    {
        BuildingKind.Headquarters => 6f,
        BuildingKind.TankFactory => 4.8f,
        BuildingKind.Airport => 3f,
        BuildingKind.ResearchCenter => 4.6f,
        _ => 3.4f
    };

    public static void Box(Node3D parent, Vector3 position, Vector3 size, Material material)
    {
        parent.AddChild(new MeshInstance3D
        {
            Position = position,
            Mesh = new BoxMesh { Size = size },
            MaterialOverride = material,
            CastShadow = material is StandardMaterial3D { ShadingMode: BaseMaterial3D.ShadingModeEnum.Unshaded }
                ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On
        });
    }
}
