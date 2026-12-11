using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using IronDominion.AI;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;
using IronDominion.Infrastructure.Persistence;
using IronDominion.Infrastructure.Scenarios;
using IronDominion.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace IronDominion.Integration.Tests;

public sealed class EconomicProfileTests(ITestOutputHelper output)
{
    private static readonly PlayerId Blue = new(1);
    private static readonly PlayerId Orange = new(2);
    private static readonly ContentRegistry Content = ContentLoader.LoadEconomic();
    private static readonly GameConfiguration Config = LegacyContentAdapter.ToGameConfiguration(Content,
        MovementContentLoader.Load(Content), EconomicContentLoader.Load(Content));
    private static readonly Sight Visibility = new();

    [Fact]
    public void AuthoredOpeningIsSymmetricAndStockCanBeReached()
    {
        var scenario = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.EconomicId);
        var world = WorldFactory.Create(scenario, Content);
        Assert.Equal(4, world.Units.Count());
        Assert.Equal(2, world.Buildings.Count());
        Assert.Equal(5, world.Sectors.Count());
        Assert.Equal(5, world.Resources.Length);
        Assert.All(world.Resources, node => Assert.Equal(5000, node.InitialStock));
        Assert.Equal(2000, Make(world).World.Credits(Blue));
        var left = world.Units.Single(unit => unit.Owner == Blue && unit.Kind == UnitKind.ConstructionBulldozer);
        var right = world.Units.Single(unit => unit.Owner == Orange && unit.Kind == UnitKind.ConstructionBulldozer);
        Assert.Equal(new SimVector(-left.Position.X, -left.Position.Z), right.Position);
    }

    [Fact]
    public void FiniteStockConservesWithConcurrentTrucksAndAutomaticReassignment()
    {
        var world = LogisticsWorld(secondTruck: true);
        var sim = Make(world);
        sim.Schedule(new LogisticsOrder(Blue, 1, 1, new(1), "near"));
        sim.Schedule(new LogisticsOrder(Blue, 1, 2, new(2), "near"));
        var delivered = new List<int>();
        for (var t = 0; t < 1500; t++)
        {
            delivered.AddRange(sim.Tick().OfType<ResourceTransaction>().Where(evt => evt.Operation == "delivery").Select(evt => evt.Amount));
            AssertConservation(world, sim);
        }

        Assert.Equal(385, delivered.Sum());
        Assert.All(delivered, amount => Assert.InRange(amount, 1, 100));
        Assert.All(sim.Observe(Blue).Economy!.Stocks, stock => Assert.True(stock.Exhausted));
        var observed = sim.Observe(Blue).Economy!;
        Assert.Equal(2000 + 385 + observed.HeadquartersCredits + observed.SectorCredits, sim.World.Credits(Blue));
        Assert.True(observed.Ledger.Deliveries >= 4);
    }

    [Theory]
    [InlineData(LogisticsPhase.Idle)]
    [InlineData(LogisticsPhase.ToSource)]
    [InlineData(LogisticsPhase.Loading)]
    [InlineData(LogisticsPhase.Reassigning)]
    [InlineData(LogisticsPhase.ToDepot)]
    [InlineData(LogisticsPhase.Unloading)]
    [InlineData(LogisticsPhase.Blocked)]
    public void CheckpointsReplayEveryLogisticsPhase(LogisticsPhase phase)
    {
        var world = LogisticsWorld();
        var sim = Make(world);
        if (phase != LogisticsPhase.Idle)
            sim.Schedule(new LogisticsOrder(Blue, 1, 1, new(1), "near"));
        var observed = sim.Observe(Blue).Economy!;
        for (var t = 0; t < 1500 && observed.Trucks.Single().Phase != phase; t++)
        {
            sim.Tick();
            observed = sim.Observe(Blue).Economy!;
        }

        Assert.Equal(phase, observed.Trucks.Single().Phase);
        var path = Path.Combine(Path.GetTempPath(), $"iron-supply-{Guid.NewGuid():N}.json");
        try
        {
            var slot = new MatchSaveFile(path, "economy", Config);
            slot.Write(sim.Capture());
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(12, document.RootElement.GetProperty("schemaVersion").GetInt32());
            var resumed = GameSimulation.Restore(world, Config, new Navigation(), Visibility, slot.Read<SimulationCheckpoint>());
            for (var t = 0; t < 220; t++)
                Assert.Equal(sim.Tick().ToArray(), resumed.Tick().ToArray());
            Assert.Equal(sim.Observe(Blue).Economy!.Ledger, resumed.Observe(Blue).Economy!.Ledger);
            AssertConservation(world, resumed);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TruckDestructionReleasesReservedStockOrLosesCargo(bool loaded)
    {
        var world = LogisticsWorld(threat: true);
        var sim = Make(world);
        sim.Schedule(new LogisticsOrder(Blue, 1, 1, new(1), "near"));
        while (sim.Observe(Blue).Economy!.Trucks.Single().Phase != (loaded ? LogisticsPhase.ToDepot : LogisticsPhase.Loading)
            && sim.World.Tick < 500)
            sim.Tick();

        var checkpoint = sim.Capture();
        var truck = checkpoint.Logistics!.Trucks.Single();
        Assert.Equal(loaded ? 100 : 0, truck.Cargo);
        var position = checkpoint.Units.Single(unit => unit.Id.Value == 1).Position!.Value;
        var attacked = checkpoint with { Units = checkpoint.Units.Select(unit => unit.Id.Value switch
        {
            1 => unit with { HitPoints = 1 },
            3 => unit with { Position = new(position.X + 8, position.Z) },
            _ => unit
        }).ToImmutableArray() };
        var match = GameSimulation.Restore(world, Config, new Navigation(), Visibility, attacked);
        var events = match.Tick();
        Assert.Contains(events.OfType<EntityDestroyed>(), death => death.Entity.Value == 1);
        Assert.Empty(match.Observe(Blue).Economy!.Trucks);
        Assert.Equal(loaded ? 100 : 0, match.Observe(Blue).Economy!.Ledger.Lost);
        Assert.Equal(0, match.Observe(Blue).Economy!.Ledger.Delivered);
        AssertConservation(world, match);
    }

    [Fact]
    public void InvalidOwnershipAndCancellationPreserveConservation()
    {
        var world = LogisticsWorld(threat: true);
        var sim = Make(world);
        sim.Schedule(new LogisticsOrder(Orange, 1, 1, new(1), "near"));
        sim.Schedule(new LogisticsOrder(Blue, 1, 1, new(1), Depot: new(8)));
        Assert.Equal(new[] { "invalid_supply_center", "not_owner" }, sim.Tick().OfType<CommandProcessed>()
            .Select(evt => evt.Result.RejectionCode));
        sim.Schedule(new LogisticsOrder(Blue, 2, 2, new(1), "near"));
        sim.Tick();
        Assert.Equal(100, sim.Observe(Blue).Economy!.Stocks.Single(node => node.Id == "near").Reserved);
        sim.Schedule(new MoveCommand(Blue, 3, 3, [new(1)], new(-20, 10)));
        sim.Tick();
        Assert.Equal(LogisticsPhase.Idle, sim.Observe(Blue).Economy!.Trucks.Single().Phase);
        Assert.Equal(0, sim.Observe(Blue).Economy!.Stocks.Single(node => node.Id == "near").Reserved);
        AssertConservation(world, sim);
        sim.Schedule(new LogisticsOrder(Blue, 4, 4, new(1)));
        sim.Tick();
        Assert.NotNull(sim.Observe(Blue).Economy!.Trucks.Single().Assignment);
    }

    [Fact]
    public void DestroyedDepotReassignsLoadedTruckToAnotherAlliedDepot()
    {
        var world = LogisticsWorld(threat: true);
        var sim = Make(world);
        sim.Schedule(new LogisticsOrder(Blue, 1, 1, new(1), "near", new(5)));
        while (sim.Observe(Blue).Economy!.Trucks.Single().Phase != LogisticsPhase.ToDepot && sim.World.Tick < 500)
            sim.Tick();
        Assert.Equal(new EntityId(5), sim.Observe(Blue).Economy!.Trucks.Single().Depot);
        var state = sim.Capture();
        var attacked = state with
        {
            Buildings = state.Buildings.Select(building => building.Id.Value == 5 ? building with { HitPoints = 1 } : building).ToImmutableArray(),
            Units = state.Units.Select(unit => unit.Id.Value == 3 ? unit with { Position = new(31, 0) } : unit).ToImmutableArray()
        };
        var resumed = GameSimulation.Restore(world, Config, new Navigation(), Visibility, attacked);
        resumed.Schedule(new AttackCommand(Orange, state.Tick + 1, 1, [new(3)], new(5)));
        Assert.Contains(resumed.Tick().OfType<EntityDestroyed>(), item => item.Entity.Value == 5);
        Assert.Equal(100, resumed.Observe(Blue).Economy!.Trucks.Single().Cargo);
        for (var t = 0; t < 600 && resumed.Observe(Blue).Economy!.Ledger.Delivered == 0; t++)
            resumed.Tick();
        Assert.Equal(100, resumed.Observe(Blue).Economy!.Ledger.Delivered);
        AssertConservation(world, resumed);
    }

    [Fact]
    public void BrownoutHalvesTrainingAndResearchAndBuilderRestoresPower()
    {
        var world = BaseWorld();
        var sim = Make(world);
        sim.Schedule(new TrainUnitCommand(Blue, 1, 1, new(6), UnitKind.InfantrySquad));
        sim.Schedule(new ResearchWorkshopCommand(Blue, 1, 2, new(7)));
        sim.Schedule(new TrainUnitCommand(Blue, 1, 3, new(4), UnitKind.ConstructionBulldozer));
        Advance(sim, 41);
        Assert.Equal(new PowerBalance(0, 40), sim.Observe(Blue).Economy!.Power);
        Assert.Equal(140, sim.World.TrainingQueue(new(6))[0].RemainingTicks);
        Assert.Equal(1, sim.World.TrainingQueue(new(6))[0].HalfProgress);
        Assert.Equal(280, sim.World.WorkshopResearch(Blue)!.RemainingTicks);
        Assert.Equal(199, sim.World.TrainingQueue(new(4))[0].RemainingTicks);
        var path = Make(world);
        path = GameSimulation.Restore(world, Config, new Navigation(), Visibility, sim.Capture());
        path.Schedule(new BuildCommand(Blue, 42, 4, new(4), BuildingKind.PowerPlant, new(-36, 32)));
        var normal = false;
        var builderSpawned = false;
        for (var i = 0; i < 560; i++)
        {
            var events = path.Tick();
            builderSpawned |= events.OfType<UnitSpawned>().Any(spawn => spawn.Unit.Kind == UnitKind.ConstructionBulldozer);
            normal |= events.OfType<PowerChanged>().Any(evt => evt.Player == Blue && !evt.Power.Deficit);
        }
        Assert.True(builderSpawned && normal);
        Assert.Equal(new PowerBalance(100, 40), path.Observe(Blue).Economy!.Power);
        Assert.Equal(0, path.World.WorkshopResearch(Blue)!.RemainingTicks);
    }

    [Fact]
    public void DestroyedBuilderPausesConstructionAndReplacementResumesWithoutSecondCharge()
    {
        var world = BaseWorld(threat: true);
        var match = Make(world);
        var point = new SimVector(-36, 32);
        match.Schedule(new BuildCommand(Blue, 1, 1, new(4), BuildingKind.PowerPlant, point));
        match.Schedule(new BuildCommand(Blue, 1, 2, new(4), BuildingKind.Barracks, point));
        Assert.Equal("building_location_occupied", match.Tick().OfType<CommandProcessed>().Last().Result.RejectionCode);
        for (var i = 0; i < 220 && match.World.ConstructionSites.Single().RemainingTicks >= 290; i++)
            match.Tick();
        var saved = match.Capture();
        var work = match.World.ConstructionSites.Single();
        Assert.Equal(new EntityId(1), work.Builder);
        Assert.InRange(work.RemainingTicks, 1, 289);
        var position = saved.Units.Single(unit => unit.Id.Value == 1).Position!.Value;
        var attacked = saved with { Units = saved.Units.Select(unit => unit.Id.Value switch
        {
            1 => unit with { HitPoints = 1 },
            3 => unit with { Position = new(position.X + 8, position.Z) },
            _ => unit
        }).ToImmutableArray() };
        var resumed = GameSimulation.Restore(world, Config, new Navigation(), Visibility, attacked);
        resumed.Tick();
        Assert.Null(resumed.World.ConstructionSites.Single().Builder);
        Assert.Equal(work.RemainingTicks, resumed.World.ConstructionSites.Single().RemainingTicks);
        var safe = resumed.Capture();
        resumed = GameSimulation.Restore(world, Config, new Navigation(), Visibility, safe with
        {
            Units = safe.Units.Select(unit => unit.Id.Value == 3 ? unit with { Position = new(115, 100) } : unit).ToImmutableArray()
        });
        resumed.Schedule(new TrainUnitCommand(Blue, resumed.World.Tick + 1, 3, new(4), UnitKind.ConstructionBulldozer));
        Advance(resumed, 760);
        Assert.Empty(resumed.World.ConstructionSites);
        Assert.Equal(100, resumed.Observe(Blue).Economy!.Power.Supply);
        Assert.Equal(1500 + resumed.Observe(Blue).Economy!.HeadquartersCredits, resumed.World.Credits(Blue));
    }

    [Fact]
    public void CancellingUnstartedSiteRefundsHalfAndInvalidPlacementIsFree()
    {
        var sim = Make(BaseWorld());
        sim.Schedule(new BuildCommand(Blue, 1, 1, new(4), BuildingKind.PowerPlant, new(-300, 30)));
        sim.Schedule(new BuildCommand(Blue, 1, 2, new(4), BuildingKind.PowerPlant, new(-36, 32)));
        sim.Schedule(new SiteOrder(Blue, 1, 3, new(-36, 32), Cancel: true));
        var orders = sim.Tick().OfType<CommandProcessed>().ToArray();
        Assert.Equal("invalid_building_location", orders[0].Result.RejectionCode);
        Assert.All(orders.Skip(1), order => Assert.True(order.Result.Accepted));
        Assert.Empty(sim.World.ConstructionSites);
        Assert.Equal(1850, sim.World.Credits(Blue));
    }

    [Fact]
    public void FormationEconomyRunsWithoutHiddenEnemyAccess()
    {
        var scenario = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.EconomicId);
        var world = WorldFactory.Create(scenario, Content);
        var setup = new GameSession(world, Config, new Navigation(), new CloselyVisible());
        var commander = new EnemyCommander(Config);
        for (var t = 0; t < 2700; t++)
        {
            setup.AdvanceOneTick();
            commander.Plan(setup.Observe(Orange), setup.Commands.ForPlayer(Orange));
        }
        var ai = setup.Observe(Orange);
        Assert.Contains(ai.Buildings, building => building.Kind == BuildingKind.SupplyCenter);
        Assert.Contains(ai.Buildings, building => building.Kind == BuildingKind.PowerPlant);
        Assert.Contains(ai.Units, unit => unit.Kind == UnitKind.SupplyTruck);
        Assert.True(ai.Economy!.Ledger.Delivered > 0);
        Assert.True(ai.Units.Count(unit => unit.Kind == UnitKind.InfantrySquad || unit.Kind == UnitKind.Tank) >= 2);
    }

    [Fact]
    public void CancelsProductionExactlyOnceAndDispatchesFromRotatedExitAfterRestore()
    {
        var world = BaseWorld(threat: true);
        var setup = Make(world);
        var placement = new BuildingPlacement(Blue, BuildingKind.Barracks, new(-57, 51), 1);
        var barracks = new EntityId(8);
        var producer = new BuildingCheckpoint(barracks, 700, [], placement);
        var checkpoint = setup.Capture();
        var match = GameSimulation.Restore(world, Config, new Navigation(), Visibility,
            checkpoint with { Buildings = checkpoint.Buildings.Add(producer) });

        match.Schedule(new TrainUnitCommand(Blue, 1, 1, barracks, UnitKind.InfantrySquad));
        match.Schedule(new TrainUnitCommand(Blue, 1, 2, barracks, UnitKind.EngineerSquad));
        match.Schedule(new TrainUnitCommand(Blue, 1, 3, barracks, UnitKind.InfantrySquad));
        var rally = new SimVector(-45, 4);
        match.Schedule(new SetRallyPointCommand(Blue, 1, 4, barracks, rally));
        Assert.All(match.Tick().OfType<CommandProcessed>(), order => Assert.True(order.Result.Accepted));
        var reserved = match.World.Credits(Blue);
        Assert.Equal(new long[] { 1, 2, 3 }, match.World.TrainingQueue(barracks).Select(order => order.Id));

        match.Schedule(new CancelTrainingCommand(Blue, 2, 5, barracks, 2));
        match.Schedule(new CancelTrainingCommand(Blue, 2, 6, barracks, 1));
        match.Schedule(new CancelTrainingCommand(Blue, 2, 7, barracks, 2));
        match.Schedule(new CancelTrainingCommand(Orange, 2, 1, barracks, 3));
        var saved = match.Capture();
        var restored = GameSimulation.Restore(world, Config, new Navigation(), Visibility, saved);
        var results = restored.Tick().OfType<CommandProcessed>().ToArray();
        Assert.Equal(new string?[] { null, null, "unknown_training_order", "invalid_managed_producer" },
            results.Select(order => order.Result.RejectionCode));
        var definitions = Config.Units.ToDictionary(unit => unit.Kind);
        Assert.Equal(reserved + definitions[UnitKind.EngineerSquad].Cost + definitions[UnitKind.InfantrySquad].Cost / 2,
            restored.World.Credits(Blue));
        Assert.Equal(3, Assert.Single(restored.World.TrainingQueue(barracks)).Id);
        Assert.Equal(rally, restored.World.RallyPoint(barracks));

        var exit = placement.ProductionExit(Config.Buildings.Single(building => building.Kind == BuildingKind.Barracks).Construction!);
        var spawns = new List<Unit>();
        for (var i = 0; i < 900; i++)
            spawns.AddRange(restored.Tick().OfType<UnitSpawned>().Select(evt => evt.Unit));
        var spawned = Assert.Single(spawns);
        Assert.Equal(exit, spawned.Position);
        Assert.True(restored.World.TryGetUnitPosition(spawned.Id, out var destination));
        Assert.Equal(rally, destination);
    }

    [Fact]
    public void ManagedQueueCapacityAndInvalidRallyDoNotSpendCredits()
    {
        var match = Make(BaseWorld());
        var barracks = new EntityId(6);
        for (var i = 1; i <= ProductionRules.ManagedQueueCapacity + 1; i++)
            match.Schedule(new TrainUnitCommand(Blue, 1, i, barracks, UnitKind.InfantrySquad));
        match.Schedule(new SetRallyPointCommand(Blue, 1, 10, barracks, new(-400, 0)));
        match.Schedule(new SetRallyPointCommand(Blue, 1, 11, barracks, new(-68, -9)));
        var results = match.Tick().OfType<CommandProcessed>().ToArray();
        Assert.All(results.Take(8), order => Assert.True(order.Result.Accepted));
        Assert.Equal(new[] { "production_queue_full", "invalid_rally_destination", "invalid_rally_destination" },
            results.Skip(8).Select(order => order.Result.RejectionCode));
        Assert.Equal(8, match.World.TrainingQueue(barracks).Count);
        Assert.Equal(2000 - 8 * Config.Units.Single(unit => unit.Kind == UnitKind.InfantrySquad).Cost,
            match.World.Credits(Blue));
        Assert.Null(match.World.RallyPoint(barracks));
    }

    [Fact]
    public void CancellationBeforeSameTickProducerDestructionRefundsOnlyTheCancelledOrder()
    {
        var world = BaseWorld(threat: true);
        var simulation = Make(world);
        var barracks = new EntityId(6);
        simulation.Schedule(new TrainUnitCommand(Blue, 1, 1, barracks, UnitKind.InfantrySquad));
        simulation.Schedule(new TrainUnitCommand(Blue, 1, 2, barracks, UnitKind.EngineerSquad));
        simulation.Tick();
        var saved = simulation.Capture();
        var loaded = GameSimulation.Restore(world, Config, new Navigation(), Visibility, saved with
        {
            Units = saved.Units.Select(unit => unit.Owner == Orange
                ? unit with { Position = new SimVector(-60, -20) } : unit).ToImmutableArray(),
            Buildings = saved.Buildings.Select(building => building.Id == barracks
                ? building with { HitPoints = 1 } : building).ToImmutableArray()
        });
        loaded.Schedule(new CancelTrainingCommand(Blue, 2, 3, barracks, 1));
        var before = loaded.World.Credits(Blue);
        var events = loaded.Tick();
        Assert.True(Assert.Single(events.OfType<CommandProcessed>()).Result.Accepted);
        Assert.Contains(events.OfType<EntityDestroyed>(), evt => evt.Entity == barracks);
        Assert.Empty(loaded.World.TrainingQueue(barracks));
        Assert.Equal(before + Config.Units.Single(unit => unit.Kind == UnitKind.InfantrySquad).Cost / 2,
            loaded.World.Credits(Blue));
    }

    [Fact]
    public void NewConstructionKeepsAssignedBuilderAccessClear()
    {
        var scenario = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.EconomicId);
        var world = WorldFactory.Create(scenario, Content);
        var match = Make(world);
        var hq = new EntityId(7);
        match.Schedule(new BuildCommand(Blue, 1, 1, hq, BuildingKind.TankFactory, new(-99, 37), 2));
        Assert.True(Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.Accepted);
        Advance(match, 9);
        Assert.Equal(new SimVector(-85, 37), Assert.Single(match.World.ConstructionSites).WorkPosition);

        var credits = match.World.Credits(Blue);
        match.Schedule(new BuildCommand(Blue, 11, 2, hq, BuildingKind.SupplyCenter, new(-87, 37), 1));
        Assert.Equal("construction_access_in_use", Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.RejectionCode);
        Assert.Equal(credits, match.World.Credits(Blue));
        Assert.Single(match.World.ConstructionSites);
    }

    [Fact]
    public void RestoredBuilderFindsAnotherWorkPositionWhenPriorAccessIsBlocked()
    {
        var scenario = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.EconomicId);
        var world = WorldFactory.Create(scenario, Content);
        var original = Make(world);
        original.Schedule(new BuildCommand(Blue, 1, 1, new(7), BuildingKind.TankFactory, new(-99, 37), 2));
        Advance(original, 10);
        var captured = original.Capture();
        var site = Assert.Single(captured.ConstructionSites!.Value);
        var builder = site.Builder!.Value;
        var stuck = captured with
        {
            Tick = 90,
            Units = captured.Units.Select(unit => unit.Id == builder ? unit with
            {
                Position = new SimVector(site.WorkPosition!.Value.X + 1, site.WorkPosition.Value.Z)
            } : unit).ToImmutableArray(),
            Movement = captured.Movement! with { Traveling = captured.Movement.Traveling
                .Select(route => route.Actor == builder ? route with { BlockedTicks = 60 } : route).ToImmutableArray() }
        };
        var resumed = GameSimulation.Restore(world, Config, new BlockBuilderSite(site.WorkPosition!.Value), Visibility, stuck);
        Advance(resumed, 10);
        Assert.NotEqual(site.WorkPosition, Assert.Single(resumed.World.ConstructionSites).WorkPosition);
        for (var i = 0; i < 700 && !resumed.World.ConstructionSites.IsEmpty; i++)
            resumed.Tick();
        Assert.Empty(resumed.World.ConstructionSites);
        Assert.Contains(resumed.Observe(Blue).Buildings, building => building.Kind == BuildingKind.TankFactory);
    }

    private sealed class BlockBuilderSite(SimVector blocked) : ILocalMovementNavigation
    {
        public bool CanTraverse(SimVector start, SimVector end) =>
            !(start.Z == blocked.Z && end.Z == blocked.Z && end.X < start.X);
        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int movementMask) =>
            destination == blocked ? [] : [destination];
    }

    [Fact]
    public void FailedBudgetedFiringSearchResumesAndReportsOnce()
    {
        var world = World([
            Actor(1, Blue, UnitKind.Tank, -30, 0), Actor(2, Blue, UnitKind.ReconHelicopter, 0, 7),
            new Building(new(3), Orange, new(0, 0), BuildingKind.Headquarters, 1500)
        ], []);
        var match = new GameSimulation(world, Config, new RallyNavigation(false), Visibility);
        match.Schedule(new AttackCommand(Blue, 1, 1, [new EntityId(1)], new EntityId(3)));
        Assert.True(Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.Accepted);
        Assert.Single(match.Capture().AttackRecovery!.Value);
        Assert.True(match.AttackApproachMetrics.Deferred > 0);
        var resumed = GameSimulation.Restore(world, Config, new RallyNavigation(false), Visibility, match.Capture());
        var failures = 0;
        for (var tick = 0; tick < 100; tick++)
        {
            var lhs = match.Tick().OfType<FiringPositionUnavailable>().ToArray();
            var rhs = resumed.Tick().OfType<FiringPositionUnavailable>().ToArray();
            Assert.Equal(lhs, rhs);
            failures += rhs.Length;
        }
        Assert.Equal(1, failures);
        Assert.Null(resumed.World.FocusedTarget(new(1)));
        Assert.Null(resumed.Capture().AttackRecovery);
    }

    [Theory]
    [InlineData("resume")]
    [InlineData("hold")]
    [InlineData("clear")]
    [InlineData("destroy")]
    public void PendingRallySurvivesRestoreOrYieldsToNewerOrders(string action)
    {
        var world = BaseWorld(threat: true);
        var original = Make(world).Capture();
        var producer = new EntityId(4);
        var rally = new SimVector(-91, 46);
        var saved = original with
        {
            Buildings = original.Buildings.Select(building => building.Id == producer
                ? building with { Rally = rally, Queue = [new(UnitKind.ConstructionBulldozer, 1)] }
                : building).ToImmutableArray()
        };
        var match = GameSimulation.Restore(world, Config, new RallyNavigation(false), Visibility, saved);
        var spawned = Assert.Single(match.Tick().OfType<UnitSpawned>()).Unit;
        var queued = match.Capture();
        Assert.Equal(spawned.Id, Assert.Single(queued.PendingRallies!.Value).Unit);
        var adapter = new RallyNavigation(true);
        if (action == "destroy")
            queued = queued with
            {
                Buildings = queued.Buildings.Select(building => building.Id == producer
                    ? building with { HitPoints = 1 } : building).ToImmutableArray(),
                Units = queued.Units.Select(unit => unit.Owner == Orange
                    ? unit with { Position = new SimVector(-60, 16) } : unit).ToImmutableArray()
            };
        var resumed = GameSimulation.Restore(world, Config, adapter, Visibility, queued);
        switch (action)
        {
            case "hold":
                resumed.Schedule(new HoldPositionCommand(Blue, 2, 1, [spawned.Id]));
                break;
            case "clear":
                resumed.Schedule(new SetRallyPointCommand(Blue, 2, 1, producer, default, Clear: true));
                break;
        }
        var events = resumed.Tick();
        if (action == "destroy")
        {
            Assert.Contains(events.OfType<EntityDestroyed>(), item => item.Entity == producer);
            Assert.Null(resumed.Capture().PendingRallies);
            return;
        }
        for (var i = 0; i < 330; i++)
            resumed.Tick();
        Assert.Null(resumed.Capture().PendingRallies);
        Assert.True(resumed.World.TryGetUnitPosition(spawned.Id, out var actual));
        Assert.Equal(action == "resume" ? rally : spawned.Position, actual);
    }

    private sealed class RallyNavigation(bool open) : INavigationService
    {
        public IReadOnlyList<SimVector> FindPath(SimVector from, SimVector to, int movementMask) =>
            open || from == to ? [to] : [];
    }

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    public void PriorEconomyQueuesMigrateWithStableNoncollidingIds(int format)
    {
        var world = BaseWorld();
        var setup = Make(world);
        var checkpoint = setup.Capture();
        var headquarters = checkpoint.Buildings.Single(building => building.Id.Value == 4);
        var old = checkpoint with { Buildings = checkpoint.Buildings.Replace(headquarters, headquarters with
        {
            Queue = [new(UnitKind.ConstructionBulldozer, 100), new(UnitKind.ConstructionBulldozer, 240)]
        }) };
        var path = Path.Combine(Path.GetTempPath(), $"iron-economy-format10-{Guid.NewGuid():N}.json");
        try
        {
            var slot = new MatchSaveFile(path, "economy", Config);
            slot.Write(old);
            var saved = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            saved["schemaVersion"] = format;
            File.WriteAllText(path, saved.ToJsonString());
            var restored = GameSimulation.Restore(world, Config, new Navigation(), Visibility, slot.Read<SimulationCheckpoint>());
            Assert.Equal(new long[] { -1, -2 }, restored.World.TrainingQueue(headquarters.Id).Select(order => order.Id));
            restored.Schedule(new CancelTrainingCommand(Blue, 1, 1, headquarters.Id, -2));
            Assert.True(Assert.Single(restored.Tick().OfType<CommandProcessed>()).Result.Accepted);
            Assert.Equal(-1, Assert.Single(restored.World.TrainingQueue(headquarters.Id)).Id);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreshEconomyMatchRunsWithoutScriptedCheckpoints(bool bothCommanders)
    {
        var scenario = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.EconomicId);
        var session = new GameSession(WorldFactory.Create(scenario, Content), Config, new Navigation(), new CloselyVisible());
        var blue = new EnemyCommander(Config);
        var orange = new EnemyCommander(Config);
        var blueOrders = session.Commands.ForPlayer(Blue);
        var orangeOrders = session.Commands.ForPlayer(Orange);
        var rejected = new Dictionary<string, int>();
        var trained = new HashSet<(PlayerId, UnitKind)>();
        while (session.World.Tick < 20 * 60 * 15 && session.World.Result == MatchResult.Running)
        {
            foreach (var evt in session.AdvanceOneTick())
            {
                if (evt is CommandProcessed { Result.Accepted: false } order)
                {
                    var reason = order.Result.RejectionCode ?? "unknown";
                    rejected[reason] = rejected.GetValueOrDefault(reason) + 1;
                }
                if (evt is UnitSpawned spawn)
                    trained.Add((spawn.Unit.Owner!.Value, spawn.Unit.Kind));
            }
            if (bothCommanders)
                blue.Plan(session.Observe(Blue), blueOrders);
            orange.Plan(session.Observe(Orange), orangeOrders);
        }
        var current = session.Observe(Orange);
        output.WriteLine($"Fresh economy, two commanders={bothCommanders}: {session.World.Result} after {session.World.Tick} ticks. " +
            $"Orange deliveries {current.Economy!.Ledger.Deliveries}. Rejections {string.Join(", ", rejected.Select(pair => $"{pair.Key}={pair.Value}"))}.");
        output.WriteLine($"Trained: {string.Join(", ", trained.OrderBy(item => item.Item1.Value).ThenBy(item => item.Item2))}");
        Assert.Contains((Orange, UnitKind.Tank), trained);
        Assert.Contains((Orange, UnitKind.InfantrySquad), trained);
        if (bothCommanders)
        {
            Assert.Contains((Blue, UnitKind.Tank), trained);
            Assert.Contains((Blue, UnitKind.InfantrySquad), trained);
            Assert.NotEqual(MatchResult.Running, session.World.Result);
        }
        else
            Assert.Equal(MatchResult.PlayerTwoWon, session.World.Result);
    }

    [Fact]
    public void RestoreRejectsCreatedCargoAndUnaffordableConstructionLeavesCreditsUntouched()
    {
        var world = LogisticsWorld();
        var sim = Make(world);
        var saved = sim.Capture();
        var forged = saved with { Logistics = saved.Logistics! with
            { Trucks = [saved.Logistics!.Trucks[0] with { Cargo = 100 }] } };
        Assert.Throws<InvalidDataException>(() => GameSimulation.Restore(world, Config, new Navigation(), Visibility, forged));

        var baseWorld = BaseWorld();
        var match = Make(baseWorld);
        var start = match.Capture();
        match = GameSimulation.Restore(baseWorld, Config, new Navigation(), Visibility,
            start with { Players = [start.Players[0] with { Credits = 299 }] });
        match.Schedule(new BuildCommand(Blue, 1, 1, new(4), BuildingKind.PowerPlant, new(-36, 32)));
        var denied = Assert.Single(match.Tick().OfType<CommandProcessed>());
        Assert.Equal("insufficient_credits", denied.Result.RejectionCode);
        Assert.Equal(299, match.World.Credits(Blue));
        Assert.Empty(match.World.ConstructionSites);
    }

    [Fact]
    public void CommanderRebuildsAfterLosingItsDepotAndBuilder()
    {
        var scenario = ScenarioLoader.LoadBuiltIn(Content).Get(ScenarioLoader.EconomicId);
        var world = WorldFactory.Create(scenario, Content);
        var nav = new Navigation();
        var simulation = Make(world);
        var original = simulation.Capture();
        // Begin at an AI decision after a prior depot and builder were lost.
        var deadBuilder = original.Units.Select(unit => unit.Owner == Orange && unit.Kind == UnitKind.ConstructionBulldozer
            ? unit with { HitPoints = 0, Position = null } : unit).ToImmutableArray();
        var broken = original with
        {
            Tick = 40, Units = deadBuilder,
            Buildings = original.Buildings.Add(new BuildingCheckpoint(new(18), 0, [],
                new BuildingPlacement(Orange, BuildingKind.SupplyCenter, new(94, -76), 0)))
        };
        var checkpoint = new SessionCheckpoint(broken, [], false);
        var aiSession = GameSession.Restore(world, Config, nav, new CloselyVisible(), checkpoint);
        var commander = new EnemyCommander(Config);
        var commands = aiSession.Commands.ForPlayer(Orange);
        commander.Plan(aiSession.Observe(Orange), commands);
        var replacementOrder = Assert.Single(aiSession.AdvanceOneTick().OfType<CommandProcessed>(), order => order.Command is TrainUnitCommand);
        Assert.Equal(UnitKind.ConstructionBulldozer, Assert.IsType<TrainUnitCommand>(replacementOrder.Command).Kind);
        for (var i = 0; i < 1600; i++)
        {
            aiSession.AdvanceOneTick();
            commander.Plan(aiSession.Observe(Orange), commands);
        }
        Assert.Contains(aiSession.Observe(Orange).Buildings, building => building.Kind == BuildingKind.SupplyCenter);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(50)]
    public void LogisticsWorkload(int count)
    {
        if (Environment.GetEnvironmentVariable("IRON_LOGISTICS_BENCH") != "1" && count != 10)
            return;
        var actors = new List<WorldEntity>();
        var resources = new List<ResourceNodeDefinition>();
        var depots = Math.Max(2, count / 5);
        for (var i = 0; i < depots; i++)
        {
            var z = -100 + i * 20;
            actors.Add(new Building(new(100 + i), Blue, new(20, z), BuildingKind.SupplyCenter, 900, new(20, z + 10)));
            resources.Add(new($"cache{i:D2}", new(-31, z), 5000, 5));
        }
        for (var i = 0; i < count; i++)
            actors.Add(Actor(i + 1, Blue, UnitKind.SupplyTruck, -48 - i % 5 * 4, -100 + i / 5 * 20 + 5));
        if (count == 50)
        {
            actors.Add(new Building(new(201), Blue, new(85, 40), BuildingKind.PowerPlant, 800));
            actors.Add(new Building(new(202), Blue, new(85, 55), BuildingKind.Barracks, 700, new(97, 55)));
            actors.AddRange(Enumerable.Range(0, 6).Select(i => Actor(220 + i, Blue, UnitKind.InfantrySquad, 50, 35 + i * 4)));
        }
        var world = World(actors, resources);
        var match = Make(world);
        for (var i = 0; i < count; i++)
            match.Schedule(new LogisticsOrder(Blue, 1, 1 + i, new(1 + i), $"cache{i / 5:D2}"));
        if (count == 50)
        {
            match.Schedule(new TrainUnitCommand(Blue, 1, 65, new(202), UnitKind.InfantrySquad));
            match.Schedule(new MoveCommand(Blue, 20, 66, Enumerable.Range(220, 6).Select(id => new EntityId(id)).ToArray(), new(90, 80)));
        }
        var samples = new double[1200];
        for (var i = 0; i < samples.Length; i++)
        {
            var timer = Stopwatch.GetTimestamp();
            match.Tick();
            samples[i] = Stopwatch.GetElapsedTime(timer).TotalMilliseconds;
        }
        Array.Sort(samples);
        var ledger = match.Observe(Blue).Economy!.Ledger;
        var movement = match.MovementMetrics;
        output.WriteLine($"{count} trucks · p50/p95/p99 {samples[599]:F3}/{samples[1139]:F3}/{samples[1187]:F3} ms · "
            + $"transactions {ledger.Transactions} · deliveries {ledger.Deliveries} · cycle {ledger.CycleTicks / Math.Max(1d, ledger.Deliveries) / 20:F2} s · "
            + $"idle {ledger.IdleTicks} ticks · failures {ledger.Failed} · paths {movement.Paths} · replans {movement.Replans} · "
            + $"congestion {movement.Congestion} · credits {ledger.Delivered} · working set {Environment.WorkingSet / 1048576d:F1} MiB");
        Assert.True(ledger.Deliveries >= depots);
        AssertConservation(world, match);
    }

    private static WorldEntities LogisticsWorld(bool secondTruck = false, bool threat = false)
    {
        var actors = new List<WorldEntity> { Actor(1, Blue, UnitKind.SupplyTruck, -22, 0),
            new Building(new(4), Blue, new(-80, 45), BuildingKind.Headquarters, 1500, new(-80, 58)),
            new Building(new(5), Blue, new(23, 0), BuildingKind.SupplyCenter, 900, new(23, 11)) };
        if (secondTruck)
            actors.Add(Actor(2, Blue, UnitKind.SupplyTruck, -22, 6));
        if (threat)
        {
            actors.Add(Actor(3, Orange, UnitKind.Tank, 115, 100));
            actors.Add(new Building(new(6), Blue, new(28, -35), BuildingKind.SupplyCenter, 900, new(28, -24)));
            actors.Add(new Building(new(8), Orange, new(110, 80), BuildingKind.SupplyCenter, 900, new(110, 92)));
        }
        return World(actors, [new("near", new(-10, 0), 150, 5), new("far", new(-10, -20), 235, 5)]);
    }

    private static WorldEntities BaseWorld(bool threat = false)
    {
        var actors = new List<WorldEntity> { Actor(1, Blue, UnitKind.ConstructionBulldozer, -52, 31),
            new Building(new(4), Blue, new(-67, 16), BuildingKind.Headquarters, 1500, new(-67, 29)),
            new Building(new(6), Blue, new(-68, -20), BuildingKind.Barracks, 700, new(-68, -9)),
            new Building(new(7), Blue, new(-25, -30), BuildingKind.ResearchCenter, 750) };
        if (threat)
            actors.Add(Actor(3, Orange, UnitKind.Tank, 115, 100));
        return World(actors, []);
    }

    private static Unit Actor(int id, PlayerId owner, UnitKind kind, float x, float z) =>
        new(new(id), owner, new(x, z), kind, Config.Units.Single(unit => unit.Kind == kind).MaxHp);
    private static WorldEntities World(IEnumerable<WorldEntity> actors, IEnumerable<ResourceNodeDefinition> resources) =>
        new(actors, construction: new(new(new(-125, -125), new(125, 125)),
            ImmutableDictionary<PlayerId, ConstructionBounds>.Empty.Add(Blue, new(new(-123, -123), new(123, 123))), []),
            resources: resources);
    private static GameSimulation Make(WorldEntities world) => new(world, Config, new Navigation(), Visibility);
    private static void Advance(GameSimulation sim, int ticks) { for (var t = 0; t < ticks; t++) sim.Tick(); }
    private static void AssertConservation(WorldEntities world, GameSimulation sim)
    {
        var state = sim.Capture().Logistics!;
        Assert.Equal(world.Resources.Sum(node => (long)node.InitialStock), state.Nodes.Sum(node => (long)node.Available + node.Reserved)
            + state.Trucks.Sum(truck => (long)truck.Cargo) + state.Ledgers.Sum(ledger => ledger.Delivered + ledger.Lost));
    }

    private sealed class Navigation : INavigationService
    {
        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int mask) => [destination];
    }
    private sealed class Sight : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => true;
    }
    private sealed class CloselyVisible : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) =>
            MathF.Abs(origin.X - target.X) < 35 && MathF.Abs(origin.Z - target.Z) < 35;
    }
}
