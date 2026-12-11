using Godot;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

internal sealed class DesertPresentation
{
    private readonly List<(MultiMesh Instances, int Count, bool Extended)> _batches = [];
    private static Mesh? _stockpile;

    public static DesertPresentation Create(Node3D battlefield, ScenarioDefinition scenario)
    {
        var art = new DesertPresentation();
        var terrain = battlefield.GetNode<MeshInstance3D>("Terrain/GroundMesh");
        if (terrain.Mesh.SurfaceGetMaterial(0) is ShaderMaterial ground)
        {
            var supply = scenario.Id == ScenarioLoader.EconomicId;
            ground.SetShaderParameter("supply_routes", supply);
            if (supply)
                ground.SetShaderParameter("resource_pads", scenario.ResourceNodes
                    .Select(stock => new Vector2(stock.Position.X, stock.Position.Z)).ToArray());
        }

        var decorations = new Node3D { Name = "DesertDressing" };
        battlefield.AddChild(decorations);
        DesertBackdrop.Add(decorations, scenario.Bounds, terrain.Mesh.SurfaceGetMaterial(0));
        terrain.Hide();
        var random = new Random(72104);
        var stone = new ArtMesh();
        stone.FacetedRock(new(0, 0.16f, 0), new(0.72f, 0.35f, 0.55f),
            new Color("81766a"), 0.5f);
        var shrub = new ArtMesh();
        for (var branch = 0; branch < 7; branch++)
        {
            var angle = branch * 2.39996f;
            var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            shrub.Conifer(direction * 0.14f + Vector3.Up * (0.13f + branch * 0.012f),
                new Vector3(0.20f, 0.33f, 0.19f), new Color(branch % 2 == 0 ? "72745a" : "87856a"));
        }
        var stoneMesh = stone.Build();
        var shrubMesh = shrub.Build();
        var scan = DesertKit.Load("namaqualand_rock");
        var scanFinish = new StandardMaterial3D { AlbedoColor = new Color("786649"), Roughness = 0.91f };
        var bounds = scenario.Bounds;
        var cellX = (bounds.MaxX - bounds.MinX) / 4f;
        var cellZ = (bounds.MaxZ - bounds.MinZ) / 4f;
        for (var x = 0; x < 4; x++)
        for (var z = 0; z < 4; z++)
        {
            var rocks = new List<Transform3D>();
            var bushes = new List<Transform3D>();
            for (var index = 0; index < 45; index++)
            {
                var px = bounds.MinX + (x + random.NextSingle()) * cellX;
                var pz = bounds.MinZ + (z + random.NextSingle()) * cellZ;
                var edge = Math.Min(Math.Min(px - bounds.MinX, bounds.MaxX - px),
                    Math.Min(pz - bounds.MinZ, bounds.MaxZ - pz));
                if (edge > 27 && !scenario.Obstacles.Any(o => px > o.Bounds.MinX - 3 && px < o.Bounds.MaxX + 3
                    && pz > o.Bounds.MinZ - 3 && pz < o.Bounds.MaxZ + 3))
                    continue;
                var size = 0.66f + random.NextSingle() * (edge < 3 ? 1.70f : 0.62f);
                var pose = new Transform3D(new Basis(Vector3.Up, random.NextSingle() * Mathf.Tau)
                    .ScaledLocal(Vector3.One * size), new Vector3(px, 0, pz));
                (index % 3 == 0 ? bushes : rocks).Add(pose);
            }
            if (scan is not null && rocks.Count >= 4)
            {
                var accents = rocks.Where((_, index) => index % 7 == 0).ToList();
                rocks.RemoveAll(accents.Contains);
                art.AddBatch(decorations, scan, accents, extended: false, finish: scanFinish);
            }
            art.AddBatch(decorations, stoneMesh, rocks, extended: false);
            art.AddBatch(decorations, shrubMesh, bushes, extended: true);
        }

        // Grade stakes sit outside the transit lane and are visual reference marks.
        var stakes = new ArtMesh();
        foreach (var side in new[] { -1f, 1f })
        for (var i = 0; i < 5; i++)
        {
            var point = new Vector3(side * (47 + i * 7), 0, side * (-50 - i * 0.8f));
            stakes.Box(point + Vector3.Up * 0.26f, new(0.10f, 0.52f, 0.10f), "716759");
            stakes.Box(point + Vector3.Up * 0.45f, new(0.104f, 0.12f, 0.104f), "d3bc83");
        }
        decorations.AddChild(new MeshInstance3D { Name = "RoadStakes", Mesh = stakes.Build(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddRoadFurniture(decorations, scenario.Id == ScenarioLoader.EconomicId);
        return art;
    }

    private static void AddRoadFurniture(Node3D root, bool supply)
    {
        if (!supply)
            return;
        var mesh = new ArtMesh();
        foreach (var side in new[] { -1f, 1f })
        foreach (var location in new[] { new Vector2(101, -37), new Vector2(63, -34), new Vector2(31, -20) })
        {
            var x = side * location.X;
            var z = side * location.Y;
            for (var post = 0; post < 3; post++)
            {
                mesh.Box(new Vector3(x + post * 0.48f, 0.23f, z), new Vector3(0.08f, 0.46f, 0.10f), "52554b");
                mesh.Box(new Vector3(x + post * 0.48f, 0.42f, z), new Vector3(0.089f, 0.08f, 0.11f), "a58050");
            }
            mesh.Box(new Vector3(x + 0.48f, 0.31f, z), new Vector3(1.19f, 0.09f, 0.06f), "85776a");
            for (var item = 0; item < 3; item++)
                mesh.FacetedRock(new(x + item * 0.49f, 0.05f, z - 0.4f + item * 0.11f),
                    new(0.52f, 0.14f, 0.36f), new Color("6e5e49"), item * 0.69f);
        }
        root.AddChild(new MeshInstance3D { Name = "RoadsideDebris", Mesh = mesh.Build() });
    }

    public void SetDetail(int detail)
    {
        foreach (var (instances, count, extended) in _batches)
            instances.VisibleInstanceCount = extended
                ? detail switch { 2 => count, 1 => count / 2, _ => 0 }
                : detail switch { 2 => count, 1 => Math.Max(1, count * 2 / 3), _ => count / 4 };
    }

    private void AddBatch(Node3D root, Mesh mesh, List<Transform3D> transforms, bool extended, Material? finish = null)
    {
        if (transforms.Count == 0)
            return;
        var instances = new MultiMesh
        {
            Mesh = mesh, TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = transforms.Count
        };
        for (var i = 0; i < transforms.Count; i++)
            instances.SetInstanceTransform(i, transforms[i]);
        root.AddChild(new MultiMeshInstance3D { Multimesh = instances, MaterialOverride = finish,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _batches.Add((instances, transforms.Count, extended));
    }

    public static Mesh RockShelf(Vector3 size, bool ridge)
    {
        var rock = new ArtMesh();
        var layers = ridge ? 4 : 3;
        for (var row = 0; row < layers; row++)
        {
            var v = row / (float)(layers - 1);
            var y = Mathf.Lerp(-0.31f, 0.34f, v) * size.Y;
            var scale = 0.99f - v * 0.28f;
            rock.FacetedRock(new Vector3(v * size.X * 0.05f, y, -v * size.Z * 0.04f),
                new Vector3(size.X * scale, size.Y * (ridge ? 0.36f : 0.41f), size.Z * scale),
                new Color(row % 2 == 0 ? "877765" : "9b8c77"), 0.54f + row * 0.34f);
        }
        return rock.Build();
    }

    public static Mesh Stockpile()
    {
        if (_stockpile is not null)
            return _stockpile;
        var mesh = new ArtMesh();
        mesh.Box(new(0, 0.08f, 0), new(5.6f, 0.16f, 4.7f), "837e6c");
        foreach (var side in new[] { -1f, 1f })
        {
            mesh.Box(new(side * 2.25f, 0.52f, -0.12f), new(0.28f, 0.91f, 3.75f), "898878");
            mesh.Box(new(side * 2.24f, 1.02f, -0.12f), new(0.32f, 0.13f, 3.80f), "b5ab93");
            for (var pair = 0; pair < 3; pair++)
            {
                var x = side * (0.54f + pair * 0.60f);
                var z = -0.28f + pair % 2 * 0.19f;
                var c = pair == 1 ? "5e665a" : "737665";
                mesh.Box(new(x, 0.27f, z), new(0.55f, 0.19f, 2.5f), "635643");
                mesh.Box(new(x, 0.65f, z), new(0.56f, 0.62f, 2.18f), c);
                mesh.Box(new(x, 0.98f, z - 0.56f), new(0.52f, 0.055f, 0.11f), "b1a181");
                mesh.Box(new(x, 0.98f, z + 0.56f), new(0.52f, 0.055f, 0.11f), "b1a181");
                mesh.Box(new(x, 0.70f, z + 1.10f), new(0.25f, 0.13f, 0.026f), "caba96");
            }
        }
        for (var stripe = -3; stripe <= 3; stripe++)
            mesh.Box(new Vector3(stripe * 0.54f, 0.167f, 2.02f), new Vector3(0.24f, 0.015f, 0.32f),
                new Color("c3a56f"), new Basis(Vector3.Up, -0.42f));
        return _stockpile = mesh.Build();
    }
}
