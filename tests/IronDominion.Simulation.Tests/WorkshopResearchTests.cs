using IronDominion.Domain;
using Xunit;

namespace IronDominion.Simulation.Tests;

public sealed class WorkshopResearchTests
{
    private static readonly PlayerId Blue = new(1);
    private static readonly PlayerId Orange = new(2);
    private static readonly EntityId Center = new(10);
    private static readonly EntityId Reserve = new(11);
    private static readonly EntityId OrangeCenter = new(12);
    private static readonly EntityId Engineers = new(1);
    private static readonly EntityId Tank = new(2);

    private static readonly GameConfiguration Configuration = new(1, 20, 500, 0, 0, 10, 6, 0.7m,
        [new(UnitKind.InfantrySquad, 400, 100, 160, 4, 12, 10, 20),
            new(UnitKind.Tank, 600, 500, 400, 3, 16, 45, 40),
            new(UnitKind.EngineerSquad, 300, 150, 200, 4, 0, 0, 0)],
        [new(BuildingKind.Headquarters, 1500), new(BuildingKind.Barracks, 700), new(BuildingKind.ResearchCenter, 750)]);

    [Fact]
    public void StartsOncePerOwnerAndImprovesAnOngoingRepairOnTheCompletionTick()
    {
        var map = new WorldEntities([
            new Unit(Engineers, Blue, new SimVector(4.65f, 0), UnitKind.EngineerSquad, 300),
            new Unit(Tank, Blue, default, UnitKind.Tank, 600),
            new Building(Center, Blue, new SimVector(-10, 15), BuildingKind.ResearchCenter, 750),
            new Building(Reserve, Blue, new SimVector(-10, -15), BuildingKind.ResearchCenter, 750),
            new Building(OrangeCenter, Orange, new SimVector(35, 35), BuildingKind.ResearchCenter, 750)
        ]);
        var terrain = new Terrain();
        var initial = new GameSimulation(map, Configuration, terrain, terrain).Capture();
        var match = GameSimulation.Restore(map, Configuration, terrain, terrain,
            initial with { Units = initial.Units.SetItem(1, initial.Units[1] with { HitPoints = 100 }) });
        match.Schedule(new ResearchWorkshopCommand(Blue, 1, 2, Reserve));
        match.Schedule(new ResearchWorkshopCommand(Blue, 1, 1, Center));
        match.Schedule(new ResearchWorkshopCommand(Blue, 1, 3, OrangeCenter));
        match.Schedule(new RepairCommand(Blue, 1, 4, [Engineers], Tank));
        match.Schedule(new ResearchWorkshopCommand(Orange, 5, 1, OrangeCenter));

        // A pending purchase keeps its producer and ordering when restored.
        match = GameSimulation.Restore(map, Configuration, terrain, terrain, match.Capture());
        Assert.Collection(match.Tick().OfType<CommandProcessed>(),
            result => Assert.True(result.Result.Accepted),
            result => Assert.Equal("research_in_progress", result.Result.RejectionCode),
            result => Assert.Equal("not_owner", result.Result.RejectionCode),
            result => Assert.True(result.Result.Accepted));
        Assert.Equal(500 - WorkshopTechnology.Cost, match.World.Credits(Blue));
        Assert.Equal(500, match.World.Credits(Orange));
        Assert.Equal(new WorkshopResearchState(Blue, Center, WorkshopTechnology.DurationTicks - 1), match.World.WorkshopResearch(Blue));

        var standard = Enumerable.Range(0, 119).SelectMany(_ => match.Tick()).OfType<TankRepaired>().ToArray();
        Assert.Equal(180, standard.Sum(pulse => pulse.RestoredHitPoints));
        Assert.All(standard, pulse => Assert.Equal(6, pulse.RestoredHitPoints));
        Assert.Equal(500 - WorkshopTechnology.Cost, match.World.Credits(Orange));
        var active = match.World.WorkshopResearch(Blue);
        match = GameSimulation.Restore(map, Configuration, terrain, terrain, match.Capture());
        Assert.Equal(active, match.World.WorkshopResearch(Blue));

        for (var i = 121; i < WorkshopTechnology.DurationTicks; i++)
            match.Tick();
        Assert.Equal(1, match.World.WorkshopResearch(Blue)!.RemainingTicks);
        Assert.Equal(7, Assert.Single(match.Tick().OfType<TankRepaired>()).RestoredHitPoints);
        Assert.Equal(new WorkshopResearchState(Blue, null, 0), match.World.WorkshopResearch(Blue));
        Assert.Equal(4, match.World.WorkshopResearch(Orange)!.RemainingTicks);

        match = GameSimulation.Restore(map, Configuration, terrain, terrain, match.Capture());
        match.Schedule(new ResearchWorkshopCommand(Blue, match.World.Tick + 1, 5, Reserve));
        Assert.Equal("research_acquired", Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.RejectionCode);
        Assert.Equal(500 - WorkshopTechnology.Cost, match.World.Credits(Blue));
        var upgraded = Enumerable.Range(0, 19).SelectMany(_ => match.Tick()).OfType<TankRepaired>().ToArray();
        Assert.Equal(35, upgraded.Sum(pulse => pulse.RestoredHitPoints));
    }

    [Fact]
    public void DestructionOnTheLastTickPausesResearchAndAnotherCenterResumesForFree()
    {
        var map = new WorldEntities([
            new Building(Center, Blue, default, BuildingKind.ResearchCenter, 45),
            new Building(Reserve, Blue, new SimVector(-30, 0), BuildingKind.ResearchCenter, 750),
            new Unit(Tank, Orange, new SimVector(10, 0), UnitKind.Tank, 600)
        ]);
        var terrain = new Terrain { CenterExposed = false };
        var match = new GameSimulation(map, Configuration, terrain, terrain);
        match.Schedule(new ResearchWorkshopCommand(Blue, 1, 1, Center));
        for (var i = 1; i < WorkshopTechnology.DurationTicks; i++)
            match.Tick();

        terrain.CenterExposed = true;
        var interruption = Assert.Single(match.Tick().OfType<WorkshopResearchInterrupted>());
        Assert.Equal(Blue, interruption.Player);
        var paused = new WorkshopResearchState(Blue, null, 1);
        Assert.Equal(paused, match.World.WorkshopResearch(Blue));
        match.Tick();
        Assert.Equal(paused, match.World.WorkshopResearch(Blue));

        match = GameSimulation.Restore(map, Configuration, terrain, terrain, match.Capture());
        Assert.Equal(paused, match.World.WorkshopResearch(Blue));
        match.Schedule(new ResearchWorkshopCommand(Blue, match.World.Tick + 1, 2, Center));
        match.Schedule(new ResearchWorkshopCommand(Blue, match.World.Tick + 1, 3, Reserve));
        Assert.Collection(match.Tick().OfType<CommandProcessed>(),
            result => Assert.Equal("actor_destroyed", result.Result.RejectionCode),
            result => Assert.True(result.Result.Accepted));
        Assert.Equal(new WorkshopResearchState(Blue, null, 0), match.World.WorkshopResearch(Blue));
        Assert.Equal(500 - WorkshopTechnology.Cost, match.World.Credits(Blue));
    }

    [Fact]
    public void ConfiguredWorkshopRulesSurviveRestoreAndApplyOnCompletion()
    {
        var rules = new WorkshopRules(120, 4, 2);
        var configuration = new GameConfiguration(1, 20, 500, 0, 0, 10, 6, 0.7m,
            Configuration.Units, Configuration.Buildings, workshop: rules);
        var map = new WorldEntities([
            new Unit(Engineers, Blue, new SimVector(4.65f, 0), UnitKind.EngineerSquad, 300),
            new Unit(Tank, Blue, default, UnitKind.Tank, 600),
            new Building(Center, Blue, new SimVector(-10, 15), BuildingKind.ResearchCenter, 750)
        ]);
        var terrain = new Terrain();
        var initial = new GameSimulation(map, configuration, terrain, terrain).Capture();
        var match = GameSimulation.Restore(map, configuration, terrain, terrain,
            initial with { Units = initial.Units.SetItem(1, initial.Units[1] with { HitPoints = 100 }) });
        match.Schedule(new ResearchWorkshopCommand(Blue, 1, 1, Center));
        match.Schedule(new RepairCommand(Blue, 1, 2, [Engineers], Tank));

        match.Tick();
        Assert.Equal(380, match.World.Credits(Blue));
        Assert.Equal(3, match.World.WorkshopResearch(Blue)!.RemainingTicks);
        match = GameSimulation.Restore(map, configuration, terrain, terrain, match.Capture());
        match.Tick();
        match.Tick();
        Assert.Equal(8, Assert.Single(match.Tick().OfType<TankRepaired>()).RestoredHitPoints);
    }

    private sealed class Terrain : INavigationService, ILineOfSightService
    {
        public bool CenterExposed { get; set; } = true;
        public IReadOnlyList<SimVector> FindPath(SimVector origin, SimVector destination, int movementMask) => [destination];
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => targetId != Center || CenterExposed;
    }
}
