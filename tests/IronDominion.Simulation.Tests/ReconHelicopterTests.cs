using System.Collections.Immutable;
using IronDominion.Domain;
using Xunit;

namespace IronDominion.Simulation.Tests;

public sealed class ReconHelicopterTests
{
    private static readonly PlayerId Blue = new(1);
    private static readonly PlayerId Orange = new(2);
    private static readonly EntityId BlueAirport = new(10);
    private static readonly EntityId OrangeAirport = new(11);
    private static readonly SimVector Pad = new(-30, 0);
    private static readonly SimVector Target = new(16, 0);

    private static readonly GameConfiguration Configuration = new(1, 20, 400, 5, 2, 10, 6, 0.7m,
        [new(UnitKind.InfantrySquad, 400, 100, 160, 4, 12, 10, 20),
            new(UnitKind.Tank, 600, 500, 400, 3, 16, 45, 40),
            new(UnitKind.ReconHelicopter, 250, 180, 2, 12, 0, 0, 0, 55)],
        [new(BuildingKind.Headquarters, 1500), new(BuildingKind.Barracks, 700), new(BuildingKind.Airport, 900)]);

    [Fact]
    public void AirfieldsTrainForBothTeamsAndSaveAFlightWithItsBlockedQueue()
    {
        var bounds = new ConstructionBounds(new SimVector(-60, -60), new SimVector(60, 60));
        var map = new WorldEntities([
            new Unit(new EntityId(1), Orange, Target, UnitKind.InfantrySquad, 400),
            new Building(BlueAirport, Blue, Pad, BuildingKind.Airport, 900, Pad),
            new Building(OrangeAirport, Orange, new SimVector(50, 20), BuildingKind.Airport, 900, new SimVector(50, 20))
        ], construction: new ConstructionLayout(bounds, ImmutableDictionary<PlayerId, ConstructionBounds>.Empty, []));
        var terrain = new GroundBlocked();
        var simulation = new GameSimulation(map, Configuration, terrain, terrain);
        simulation.Schedule(new TrainUnitCommand(Blue, 1, 1, BlueAirport, UnitKind.ReconHelicopter));
        simulation.Schedule(new TrainUnitCommand(Blue, 1, 2, BlueAirport, UnitKind.ReconHelicopter));
        simulation.Schedule(new TrainUnitCommand(Orange, 1, 1, OrangeAirport, UnitKind.ReconHelicopter));

        simulation.Tick();
        var scouts = simulation.Tick().OfType<UnitSpawned>().Select(spawn => spawn.Unit).ToArray();
        Assert.Equal(new PlayerId?[] { Blue, Orange }, scouts.Select(scout => scout.Owner));
        var scout = scouts[0];
        Assert.Equal(0, simulation.World.UnitAltitude(scout.Id));
        Assert.Equal(250, scout.HitPoints);
        Assert.Empty(simulation.Observe(Blue).Contacts);
        Assert.Equal(40, simulation.World.Credits(Blue));

        var waypoint = new SimVector(10, 0);
        simulation.Schedule(new MoveCommand(Blue, 3, 3, [scout.Id], waypoint));
        simulation.Schedule(new MoveCommand(Blue, 3, 4, [scout.Id], new SimVector(61, 0)));
        Assert.Collection(simulation.Tick().OfType<CommandProcessed>(),
            result => Assert.True(result.Result.Accepted),
            result => Assert.Equal("unreachable_destination", result.Result.RejectionCode));
        for (var ticks = 0; ticks < 23; ticks++)
            simulation.Tick();
        Assert.True(simulation.World.TryGetUnitPosition(scout.Id, out var hovering));
        Assert.Equal(Pad, hovering);
        var altitude = simulation.World.UnitAltitude(scout.Id);
        Assert.InRange(altitude, 6, Unit.CruiseAltitude);
        Assert.Contains(simulation.Observe(Blue).Contacts, contact => contact.Id == new EntityId(1));
        Assert.Equal(0, Assert.Single(simulation.World.TrainingQueue(BlueAirport)).RemainingTicks);

        var restored = GameSimulation.Restore(map, Configuration, terrain, terrain, simulation.Capture());
        Assert.Equal(altitude, restored.World.UnitAltitude(scout.Id));
        Assert.Equal(0, Assert.Single(restored.World.TrainingQueue(BlueAirport)).RemainingTicks);
        var resumed = Enumerable.Range(0, 90).SelectMany(_ => restored.Tick()).OfType<UnitSpawned>().ToArray();
        Assert.Equal(Pad, Assert.Single(resumed).Unit.Position);
        Assert.Equal(Unit.CruiseAltitude, restored.World.UnitAltitude(scout.Id));
        Assert.True(restored.World.TryGetUnitPosition(scout.Id, out var reached));
        Assert.Equal(waypoint, reached);
        Assert.Contains(restored.Observe(Blue).Contacts,
            contact => contact.Id == scouts[1].Id && contact.Kind == EnemyContactKind.Aircraft);
    }

    private sealed class GroundBlocked : INavigationService, ILineOfSightService
    {
        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int movementMask) => [];
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => false;
        public bool HasElevatedLineOfSight(SimVector origin, SimVector target, EntityId targetId,
            float originAltitude, float targetAltitude, float? visionRangeMeters) => originAltitude > 6;
    }
}
