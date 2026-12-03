using System.Collections.Immutable;
using Godot;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Simulation;

namespace IronDominion.Game;

internal static class DepotBenchmarkScenario
{
    public const int WarmupTicks = GameConfiguration.FixedTickRate * 2;
    public static readonly EntityId Tank = new(100);
    public static readonly EntityId Engineer = new(101);
    public static readonly EntityId Scout = new(102);
    public static readonly EntityId Barracks = new(9);
    public static readonly EntityId Factory = new(14);
    public static EntityId Airport(int rosterSize) => new(100 + rosterSize);
    private static readonly PlayerId Blue = new(1);

    public static void PlaceSupportUnits(Unit[] roster)
    {
        roster[0] = new Unit(Tank, Blue, new SimVector(-35, 9), UnitKind.Tank, 600);
        roster[1] = new Unit(Engineer, Blue, new SimVector(-39.6f, 9), UnitKind.EngineerSquad, 300);
        roster[2] = new Unit(Scout, Blue, new SimVector(-18, -29), UnitKind.ReconHelicopter, 250);
    }

    public static Building[] Buildings(int rosterSize, IReadOnlyDictionary<BuildingKind, BuildingDefinition> definitions)
    {
        var airport = new BuildingPlacement(Blue, BuildingKind.Airport, new SimVector(-33, -43), 0);
        var research = new BuildingPlacement(Blue, BuildingKind.ResearchCenter, new SimVector(-50, 5), 1);
        var reserve = new BuildingPlacement(Blue, BuildingKind.Headquarters, new SimVector(-48, -41), 0);
        var barracks = new BuildingPlacement(new PlayerId(2), BuildingKind.Barracks, new SimVector(41, 40), 2);
        var first = Airport(rosterSize);
        return [Create(first, airport), Create(new EntityId(first.Value + 1), research),
            Create(new EntityId(first.Value + 2), reserve), Create(new EntityId(first.Value + 3), barracks)];

        Building Create(EntityId id, BuildingPlacement placement)
        {
            var definition = definitions[placement.Kind];
            return new Building(id, placement.Owner, placement.Position, placement.Kind, definition.MaxHp,
                placement.ProductionExit(definition.Construction!), placement);
        }
    }

    public static GameSession Start(GameSession session, WorldEntities map, GameConfiguration configuration,
        BattlefieldNavigation navigation, BattlefieldSight sight, Building[] completed)
    {
        var checkpoint = session.Capture();
        var simulation = checkpoint.Simulation;
        var units = simulation.Units.Select(unit => unit.Id == Tank ? unit with { HitPoints = 120 } : unit).ToImmutableArray();
        var players = simulation.Players.Select(player => player.Id == Blue ? player with { Credits = 1200 } : player).ToImmutableArray();
        var buildings = simulation.Buildings.AddRange(completed.Select(building =>
            new BuildingCheckpoint(building.Id, building.HitPoints, [], building.Placement)));
        session = GameSession.Restore(map, configuration, navigation, sight,
            checkpoint with { Simulation = simulation with { Units = units, Players = players, Buildings = buildings } });
        session.SyncRestoredConstructionNavigation();
        session.Commands.ScheduleTraining(Blue, Barracks, UnitKind.InfantrySquad);
        session.Commands.ScheduleTraining(Blue, Factory, UnitKind.Tank);
        session.Commands.ScheduleTraining(Blue, completed[0].Id, UnitKind.ReconHelicopter);
        session.Commands.ScheduleRepair(Blue, [Engineer], Tank);
        session.Commands.ScheduleMove(Blue, [Scout], new SimVector(8, -15));
        return session;
    }

    public static void SetCamera(Node3D rig, Camera3D camera)
    {
        rig.SetProcess(false);
        var point = new Vector3(-9, 0, 1);
        camera.LookAtFromPosition(point + new Vector3(36, 74, 64), point);
        camera.Size = 89;
        camera.ResetPhysicsInterpolation();
    }
}
