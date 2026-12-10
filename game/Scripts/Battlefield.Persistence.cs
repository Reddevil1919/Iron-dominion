using Godot;
using IronDominion.AI;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Persistence;

namespace IronDominion.Game;

public partial class Battlefield
{
    private void SaveMatch(MatchSaveFile file, BattlefieldFog fog) =>
        file.Write(new BattlefieldCheckpoint(_session!.Capture(), _enemyCommander?.Capture(), fog.CaptureExplored()));

    private GameSession LoadMatch(MatchSaveFile file, WorldEntities currentMap, WorldEntities? legacyMap, GameConfiguration configuration,
        BattlefieldNavigation navigation, BattlefieldSight sight, BattlefieldFog fog)
    {
        var saved = file.Read<BattlefieldCheckpoint>();
        var simulation = saved.Session.Simulation;
        // Old depot checkpoints only have authored buildings 7–10. IDs 14 and 15
        // can be player-built structures in them, so only inspect unplaced buildings.
        var usesStartingFactories = !simulation.Buildings.IsDefault && simulation.Buildings.Any(building =>
            building.Placement is null && _startingFactories.ContainsKey(building.Id));
        var map = usesStartingFactories ? currentMap : legacyMap ?? currentMap;
        var session = GameSession.Restore(map, configuration, navigation, sight, saved.Session);
        var floor = BattlefieldNavigation.BoxBounds(GetNode<CollisionShape3D>("Terrain/GroundCollision"));
        var bounds = new Rect2(floor.Position.X, floor.Position.Z, floor.Size.X, floor.Size.Z);
        bool IsOnMap(SimVector point) => point.X >= bounds.Position.X && point.X <= bounds.End.X
            && point.Z >= bounds.Position.Y && point.Z <= bounds.End.Y;
        if (simulation.Units.Any(unit => !IsOnMap(unit.SpawnPosition)
            || (unit.Position is { } position && !IsOnMap(position))
            || (unit.Route is { } route && !route.Waypoints.All(IsOnMap))))
            throw new InvalidDataException("Saved unit coordinates are outside this battlefield.");
        var enemy = saved.Enemy is { } state
            ? EnemyCommander.Restore(configuration, state,
                simulation.Units.Where(unit => unit.Owner == Opponent).Select(unit => unit.Id).ToHashSet(),
                simulation.Units.Select(unit => unit.Id).Concat(simulation.Buildings.Select(building => building.Id)).ToHashSet(),
                simulation.Sectors.Select(sector => sector.Id).ToHashSet())
            : null;

        // Stage the simulation, AI and map data before replacing the active match.
        var observation = session.Observe(LocalPlayer);
        fog.RestoreExplored(saved.Explored);
        _session = session;
        ResetTacticalHud();
        _enemyCommander = enemy;
        _enemyCommands = enemy is null ? null : session.Commands.ForPlayer(Opponent);
        _unitSelection.ResetForLoad();
        _productionPanel?.Select(null, session.World);
        _constructionMenu?.Cancel();
        _feedback?.Reset();
        _formationFeedback?.Clear();
        _casualties?.Reset();

        foreach (var view in _views)
        {
            _unitRoot.RemoveChild(view);
            view.QueueFree();
        }
        _views.Clear();
        foreach (var id in _constructedBuildings.ToArray())
            RemoveConstructedBuilding(id);
        _healthBars.Clear();

        foreach (var unit in simulation.Units.Where(unit => unit.HitPoints > 0))
        {
            AddUnitView(unit.CreateUnit());
            _healthBars[unit.Id].SetHitPoints(unit.HitPoints);
        }

        foreach (var building in simulation.Buildings)
        {
            if (building.Placement is { } placement)
            {
                if (building.HitPoints > 0)
                    AddConstructedBuilding(building.Id, placement, building.HitPoints);
                continue;
            }

            if (_startingFactories.ContainsKey(building.Id))
            {
                if (building.HitPoints > 0)
                    AddStartingFactory(building.Id, building.HitPoints);
                continue;
            }

            var body = _buildings[building.Id];
            RemoveBuildingBar(body);
            if (building.HitPoints == 0)
            {
                ShowBuildingRuin(body);
                continue;
            }

            body.GetNode<MeshInstance3D>("Base").MaterialOverride = null;
            var initial = (Building)map.Find(building.Id)!;
            body.GetNode<MeshInstance3D>("ProductionApron").Visible = initial.ProductionExit.HasValue;
            var bar = new HealthBar(body, initial.HitPoints, BuildingBarHeight(initial.Kind), 0.115f);
            _healthBars.Add(building.Id, bar);
            bar.SetHitPoints(building.HitPoints);
        }

        session.SyncRestoredConstructionNavigation();
        fog.Update(observation);
        UpdateConstructionSites(session.World, fog);
        UpdateBuildingProduction(session.World);
        foreach (var id in _productionViews.Keys)
            _buildings[id].ResetPhysicsInterpolation();
        UpdateActorVisibility(fog.VisibleActors);
        foreach (var view in _views)
        {
            if (session.World.TryGetUnitPosition(view.Id, out var position))
                view.Position = new Vector3(position.X, session.World.UnitAltitude(view.Id), position.Z);
            view.ResetPhysicsInterpolation();
        }
        UpdateUnitViews(session.World);
        _contactShadows?.Render(_views);
        _productionPanel?.Update(session.World);
        _sectorBoard?.Update(session.World, fog.CanSeeGround);
        _selectionPanel?.Update(session.World, _views);
        return session;
    }

    private static void RemoveBuildingBar(StaticBody3D building)
    {
        if (building.GetNodeOrNull<Sprite3D>("HealthBar") is not { } bar)
            return;

        building.RemoveChild(bar);
        bar.QueueFree();
    }

    private static float BuildingBarHeight(BuildingKind kind) => ConstructionModels.Height(kind) + 1.2f;

    private static void ShowBuildingRuin(StaticBody3D building)
    {
        var ruin = new StandardMaterial3D { AlbedoColor = new Color("505862") };
        building.GetNode<MeshInstance3D>("Base").MaterialOverride = ruin;
        building.GetNode<MeshInstance3D>("ProductionApron").Hide();
    }

    private sealed record BattlefieldCheckpoint(SessionCheckpoint Session, CommanderCheckpoint? Enemy, byte[] Explored);
}
