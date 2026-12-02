using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed partial class DepotBuildingArt
{
    public (Mesh Foundation, Mesh Frame, Mesh Cladding) ConstructionLayers(
        BuildingKind kind, ConstructionDefinition plan, Color team)
    {
        var foundation = new ModelBuilder(plan.Width, plan.Depth);
        var frame = new ModelBuilder(plan.Width, plan.Depth);
        var cladding = new ModelBuilder(plan.Width, plan.Depth);

        foundation.Box(0, 0.08f, 0, 0.98f, 0.16f, 0.98f, Footing);
        foundation.Box(0, 0.15f, -0.04f, 0.84f, 0.16f, 0.78f, Concrete);
        foreach (var x in new[] { -0.455f, 0.455f })
        foreach (var z in new[] { -0.44f, 0.44f })
        {
            foundation.Box(x, 0.28f, z, 0.025f, 0.55f, 0.028f, Iron);
            foundation.Box(x, 0.52f, z, 0.026f, 0.10f, 0.029f, team);
        }

        switch (kind)
        {
            case BuildingKind.Barracks:
                ErectBay(-0.25f, -0.035f, 0.37f, 0.74f, 2.5f);
                ErectBay(0.25f, -0.035f, 0.37f, 0.74f, 2.5f);
                break;
            case BuildingKind.Airport:
                ErectBay(-0.35f, -1f / 3, 0.17f, 0.20f, 2.4f);
                var pad = LocalProductionExit(kind, plan)!.Value.X / plan.Width;
                frame.Box(pad, 0.22f, 0, 0.52f, 0.04f, 0.76f, Steel);
                cladding.Box(pad, 0.26f, 0, 0.52f, 0.05f, 0.76f, Roof);
                foreach (var side in new[] { -1f, 1f })
                    cladding.Box(pad + side * 0.25f, 0.29f, 0, 0.013f, 0.02f, 0.72f, Paint);
                break;
            default:
                var top = kind switch
                {
                    BuildingKind.TankFactory => 3.45f,
                    BuildingKind.Headquarters => 3.1f,
                    _ => 2.85f
                };
                ErectBay(0, -0.04f, 0.86f, 0.78f, top);
                break;
        }

        return (foundation.Mesh.Build(Surface), frame.Mesh.Build(Surface), cladding.Mesh.Build(Surface));

        void ErectBay(float x, float z, float width, float depth, float height)
        {
            foreach (var side in new[] { -1f, 1f })
            {
                var sideX = x + side * width / 2;
                frame.Box(sideX, height, z, 0.024f, 0.22f, depth + 0.026f, Frame);
                cladding.Box(sideX, height * 0.44f + 0.20f, z - depth * 0.19f,
                    0.024f, height * 0.88f, depth * 0.57f, Steel);
                foreach (var column in new[] { -1f, 0f, 1f })
                    frame.Box(sideX, height / 2 + 0.1f, z + column * depth / 2,
                        0.026f, height, 0.032f, Iron);
            }
            foreach (var bay in new[] { -1f, 0f, 1f })
                frame.Box(x, height + 0.05f, z + bay * depth / 2, width, 0.19f, 0.03f, Frame);
            cladding.Box(x, height + 0.18f, z - depth * 0.19f, width + 0.032f, 0.14f, depth * 0.59f, Roof);
            for (var rib = -2; rib <= 2; rib++)
                cladding.Box(x + rib * width / 5, height + 0.25f, z - depth * 0.19f,
                    0.010f, 0.04f, depth * 0.59f, Steel);
        }
    }
}
