using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed partial class DepotBuildingArt
{
    private readonly Dictionary<float, ArrayMesh> _shutters = new();

    public MeshInstance3D FactoryShutter(ConstructionDefinition plan)
    {
        if (!_shutters.TryGetValue(plan.Width, out var mesh))
        {
            var slats = new ArtMesh();
            slats.Box(new(0, -1.45f, 0), new(plan.Width * 0.51f, 2.90f, 0.20f), Roof);
            for (var slat = 0; slat < 14; slat++)
                slats.Box(new(0, -2.77f + slat * 0.20f, 0.12f), new(plan.Width * 0.50f, 0.045f, 0.045f), Steel);
            mesh = slats.Build(Surface);
            _shutters.Add(plan.Width, mesh);
        }

        return new MeshInstance3D
        {
            Name = "FactoryShutter",
            Position = new Vector3(0, 3.12f, plan.Depth * 0.395f),
            Mesh = mesh
        };
    }
}
