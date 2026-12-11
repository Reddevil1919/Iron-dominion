using Godot;
using IronDominion.Domain;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

public partial class Battlefield
{
    private readonly DepotBuildingArt _buildingArt = new();
    private readonly Dictionary<BuildingPlacement, ConstructionSiteView> _siteViews = new();
    private readonly Dictionary<EntityId, BuildingProductionView> _productionViews = new();
    private readonly HashSet<EntityId> _constructedBuildings = [];
    private readonly Dictionary<EntityId, ScenarioBuilding> _startingFactories = new();
    private IReadOnlyDictionary<BuildingKind, BuildingDefinition> _buildingDefinitions = null!;
    private ConstructionMenu? _constructionMenu;
    private float _constructionGround;

    private Vector3 ConstructionPosition(BuildingPlacement placement) =>
        new(placement.Position.X, _constructionGround, placement.Position.Z);

    private void UpdateConstructionSites(IReadOnlyWorld world, BattlefieldFog fog)
    {
        if (world.ConstructionSites.IsEmpty && _siteViews.Count == 0)
            return;

        foreach (var placement in _siteViews.Keys.ToArray())
        {
            if (world.ConstructionSites.Any(site => site.Placement == placement))
                continue;
            var retired = _siteViews[placement].Root;
            RemoveChild(retired);
            retired.QueueFree();
            _siteViews.Remove(placement);
        }
        foreach (var site in world.ConstructionSites)
        {
            var placement = site.Placement;
            var plan = _buildingDefinitions[placement.Kind].Construction!;
            if (!_siteViews.TryGetValue(placement, out var view))
            {
                view = new ConstructionSiteView(_buildingArt, placement.Kind, plan,
                    _teamMaterials[placement.Owner].AlbedoColor);
                if (_economyReadout is not null && placement.Owner == LocalPlayer)
                {
                    var picker = new StaticBody3D { Name = "SitePicker", CollisionLayer = UnitView.PickingLayer, CollisionMask = 0 };
                    picker.AddChild(new CollisionShape3D { Position = Vector3.Up * 0.4f,
                        Shape = new BoxShape3D { Size = new Vector3(plan.Width, 0.8f, plan.Depth) } });
                    view.Root.AddChild(picker);
                }
                view.Root.Position = ConstructionPosition(placement);
                view.Root.Rotation = Vector3.Up * (placement.QuarterTurns * Mathf.Pi / 2);
                AddChild(view.Root, forceReadableName: true);
                _siteViews.Add(placement, view);
            }
            view.Root.Visible = placement.Owner == LocalPlayer || fog.CanSeeGround(placement.Position);
            view.Update(site.RemainingTicks, _economyReadout is not null && !site.Builder.HasValue);
        }
    }

    private void AddStartingFactory(EntityId id, int hitPoints)
    {
        var item = _startingFactories[id];
        var placement = new BuildingPlacement(new PlayerId(item.Owner), BuildingKind.TankFactory,
            item.Position.ToSimulation(), item.QuarterTurns);
        AddConstructedBuilding(id, placement, hitPoints, item.NodeName, item.ColliderHeight);
    }

    private void AddConstructedBuilding(EntityId id, BuildingPlacement placement, int hitPoints, string? name = null,
        float? colliderHeight = null)
    {
        var definition = _buildingDefinitions[placement.Kind];
        var plan = definition.Construction!;
        var height = ConstructionModels.Height(placement.Kind);
        var body = new StaticBody3D
        {
            Name = name ?? $"Building{id.Value}", Position = ConstructionPosition(placement),
            Rotation = new Vector3(0, placement.QuarterTurns * Mathf.Pi / 2, 0), CollisionLayer = 6
        };
        var team = _teamMaterials[placement.Owner].AlbedoColor;
        var facade = new MeshInstance3D { Name = "Base", Mesh = _buildingArt.Model(placement.Kind, plan, team) };
        body.AddChild(facade);
        if (placement.Kind == BuildingKind.Headquarters)
            TrackCommandPost(id, facade, plan, team);
        body.AddChild(_buildingArt.Foundation(plan));
        var hasPad = placement.Kind == BuildingKind.Airport;
        if (placement.Kind is BuildingKind.TankFactory or BuildingKind.Airport)
            _productionViews.Add(id, new BuildingProductionView(body, placement.Kind, plan, _buildingArt));
        if (!hasPad && DepotBuildingArt.LocalProductionExit(placement.Kind, plan) is { } exit)
            body.AddChild(_buildingArt.Apron(plan.Depth, exit.Z, ApronWidth(placement.Kind, plan.Width)));
        var baseHeight = colliderHeight ?? (hasPad ? 0.28f : height);
        body.AddChild(new CollisionShape3D { Name = "Collision", Position = Vector3.Up * baseHeight / 2,
            Shape = new BoxShape3D { Size = new Vector3(plan.Width, baseHeight, plan.Depth) } });
        if (hasPad)
            body.AddChild(new CollisionShape3D { Position = new Vector3(-plan.Width * 0.35f, height / 2, -plan.Depth / 3),
                Shape = new BoxShape3D { Size = new Vector3(plan.Width * 0.23f, height, plan.Depth / 4) } });
        AddChild(body);
        _constructedBuildings.Add(id);
        _buildings.Add(id, body);
        if (placement.Owner == Opponent)
            _enemyBuildings.Add(body, id);
        var bar = new HealthBar(body, definition.MaxHp, BuildingBarHeight(placement.Kind), 0.115f);
        bar.SetHitPoints(hitPoints);
        _healthBars.Add(id, bar);
    }

    private void UpdateBuildingProduction(IReadOnlyWorld world)
    {
        foreach (var (id, view) in _productionViews)
            view.Update(world, id);
    }

    private static float ApronWidth(BuildingKind kind, float width) =>
        width * (kind == BuildingKind.Barracks ? 0.27f : 0.55f);

    private bool RemoveConstructedBuilding(EntityId id)
    {
        if (!_constructedBuildings.Remove(id))
            return false;
        var body = _buildings[id];
        _buildings.Remove(id);
        _commandPosts.Remove(id);
        _productionViews.Remove(id);
        _enemyBuildings.Remove(body);
        _healthBars.Remove(id);
        RemoveChild(body);
        body.QueueFree();
        return true;
    }
}
