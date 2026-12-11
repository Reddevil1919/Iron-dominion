using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal static class DesertKit
{
    private const string Root = "res://Assets/DesertKit/";
    private static readonly Dictionary<Color, ShaderMaterial> Finishes = new();

    public static ArrayMesh? Building(BuildingKind kind, ConstructionDefinition plan, Color team, bool reduced)
    {
        var key = kind switch
        {
            BuildingKind.Headquarters => reduced ? "headquarters-far" : "headquarters",
            BuildingKind.Barracks => "barracks",
            BuildingKind.TankFactory => "tank_factory",
            BuildingKind.Airport => "airport",
            BuildingKind.ResearchCenter => "research_center",
            BuildingKind.SupplyCenter => "supply_center",
            BuildingKind.PowerPlant => "power_plant",
            _ => null
        };
        if (key is null || Load(key) is not { } source)
            return null;

        using var arrays = source.SurfaceGetArrays(0);
        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var scale = new Vector3(plan.Width / 10, 1, plan.Depth / 10);
        for (var index = 0; index < vertices.Length; index++)
        {
            vertices[index] *= scale;
            normals[index] = (normals[index] / scale).Normalized();
        }
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        // Palette coordinates carry a surface ID. Tangent space is not sampled.
        arrays[(int)Mesh.ArrayType.Tangent] = default;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, Finish(team));
        return mesh;
    }

    internal static Mesh? Load(string key)
    {
        var path = Root + key + ".obj";
        return ResourceLoader.Exists(path) ? ResourceLoader.Load<Mesh>(path) : null;
    }

    internal static ShaderMaterial Finish(Color team)
    {
        if (Finishes.TryGetValue(team, out var material))
            return material;
        material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/desert_kit.gdshader") };
        material.SetShaderParameter("team", team.Lerp(new Color("7e8374"), 0.34f));
        Finishes.Add(team, material);
        return material;
    }
}
