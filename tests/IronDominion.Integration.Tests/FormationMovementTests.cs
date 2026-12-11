using System.Collections.Immutable;
using System.Diagnostics;
using System.Text.Json;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;
using IronDominion.Infrastructure.Persistence;
using IronDominion.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace IronDominion.Integration.Tests;

public sealed class FormationMovementTests(ITestOutputHelper output)
{
    private static readonly PlayerId Blue = new(1);
    private static readonly PlayerId Orange = new(2);
    private static readonly ContentRegistry Catalog = ContentLoader.LoadAdvanced();
    private static readonly FormationRules Rules = MovementContentLoader.Load(Catalog);
    private static readonly GameConfiguration Config = LegacyContentAdapter.ToGameConfiguration(Catalog, Rules);

    [Theory]
    [InlineData(FormationKind.Line)]
    [InlineData(FormationKind.Column)]
    [InlineData(FormationKind.Wedge)]
    [InlineData(FormationKind.Box)]
    [InlineData(FormationKind.Spread)]
    public void SlotsAreCenteredRotateAndRespectMixedFootprints(FormationKind kind)
    {
        foreach (var count in new[] { 1, 2, 7, 20, 200 })
        {
            var center = new SimVector(30, -20);
            var first = FormationSlotGenerator.Generate(Rules.Formations[kind], count, center, new(0, 1), 3.3f);
            var second = FormationSlotGenerator.Generate(Rules.Formations[kind], count, center, new(1, 0), 3.3f);
            Assert.InRange(first.Average(point => point.X), 29.999f, 30.001f);
            Assert.InRange(first.Average(point => point.Z), -20.001f, -19.999f);
            for (var index = 0; index < count; index++)
            {
                Assert.Equal(first[index].Z - center.Z, second[index].X - center.X, 3);
                Assert.Equal(center.X - first[index].X, second[index].Z - center.Z, 3);
            }
            Assert.All(first.SelectMany((a, i) => first.Skip(i + 1).Select(b => Distance(a, b))),
                distance => Assert.True(distance >= 6.59f));
        }
    }

    [Fact]
    public void RoleAndIdAssignmentDoesNotDependOnInputEnumeration()
    {
        FormationActor[] actors = [new(new(2), new(0, 0), Rules.Units[UnitKind.InfantrySquad]),
            new(new(1), new(0, 0), Rules.Units[UnitKind.InfantrySquad]),
            new(new(3), new(0, 0), Rules.Units[UnitKind.Tank])];
        var slots = FormationSlotGenerator.Generate(Rules.Formations[FormationKind.Column], 3, new(0, 20), new(0, 1), 3.3f);
        var assigned = FormationSlotAssignment.Assign(actors, slots, new(0, 1)).ToArray();
        Assert.Equal(new[] { 3, 1, 2 }, assigned.Select(item => item.Actor.Value));
        Assert.Equal(assigned, FormationSlotAssignment.Assign(actors.Reverse(), slots.Reverse(), new(0, 1)));
    }

    [Fact]
    public void PartialOrderKeepsUnreachableActorsOldRouteAndRejectsForeignSelection()
    {
        var map = World([Actor(1, -20, 0), Actor(2, -20, 5), Actor(3, 80, 80, player: Orange)]);
        var nav = new Navigation { Reachable = (from, to) => to.X < 0 || from.Z < 2 };
        var match = new GameSimulation(map, Config, nav, new Sight());
        match.Schedule(new MoveCommand(Blue, 1, 1, [new(2)], new(-10, 5)));
        match.Tick();
        match.Schedule(new MoveCommand(Blue, 2, 2, [new(1), new(2)], new(20, 0), formation: FormationKind.Line));
        var plan = Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.Formation!;
        Assert.Contains(plan.Actors, item => item.Actor.Value == 1 && item.Status == MoveActorStatus.Accepted);
        Assert.Contains(plan.Actors, item => item.Actor.Value == 2 && item.Status == MoveActorStatus.Rejected);
        Assert.Equal(new SimVector(-10, 5), Route(match, 2)[^1]);
        match.Schedule(new MoveCommand(Blue, 3, 3, [new(1), new(3)], new(50, 0)));
        var before = nav.Requests;
        var rejected = Assert.Single(match.Tick().OfType<CommandProcessed>()).Result;
        Assert.Equal("not_owner", rejected.RejectionCode);
        Assert.Equal(before, nav.Requests);
    }

    [Fact]
    public void BoundaryClampsSlotsAndSpreadsReservationsAcrossDomains()
    {
        var match = new GameSimulation(World([Actor(1, -20, 0), Actor(2, -25, 0),
            Actor(3, -20, 0, UnitKind.ReconHelicopter)]), Config, new Navigation(), new Sight());
        match.Schedule(new MoveCommand(Blue, 1, 1, [new(1), new(2), new(3)], new(99, 0), formation: FormationKind.Line));
        var plan = Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.Formation!;
        Assert.All(plan.Actors, actor => Assert.Equal(MoveActorStatus.Accepted, actor.Status));
        var ground = plan.Actors.Where(actor => actor.Actor.Value <= 2).ToArray();
        Assert.True(Distance(ground[0].Destination, ground[1].Destination) >= 1.7f);
        Assert.All(plan.Actors, actor => Assert.True(actor.Destination.X < 100));
        Assert.False(match.Capture().Units.Single(unit => unit.Id.Value == 3).Route!.Value.AttackMove);
    }

    [Fact]
    public void BudgetDefersAfterOneQueryAndAReplacementCancelsOlderPendingSlots()
    {
        var config = LegacyContentAdapter.ToGameConfiguration(Catalog, Rules with { PathBudget = 1 });
        var nav = new Navigation();
        var world = World([Actor(1, -20, 0), Actor(2, -20, 8), Actor(3, -20, -8)]);
        var match = new GameSimulation(world, config, nav, new Sight());
        match.Schedule(new MoveCommand(Blue, 1, 1, [new(1), new(2), new(3)], new(25, 0)));
        var result = Assert.Single(match.Tick().OfType<CommandProcessed>()).Result;
        Assert.Equal(1, nav.Requests);
        Assert.Equal(2, result.Formation!.Actors.Count(actor => actor.Status == MoveActorStatus.Deferred));
        var queued = match.Capture().Movement!.Pending;
        var replace = queued[0].Actor;
        var restored = GameSimulation.Restore(world, config, new Navigation(), new Sight(), match.Capture());
        match.Schedule(new HoldPositionCommand(Blue, 2, 2, [replace]));
        restored.Schedule(new HoldPositionCommand(Blue, 2, 2, [replace]));
        for (var tick = 0; tick < 100; tick++)
        {
            match.Tick();
            restored.Tick();
        }
        Assert.Equal(new SimVector(-20, replace.Value == 1 ? 0 : replace.Value == 2 ? 8 : -8), Position(match, replace.Value));
        Assert.All(Enumerable.Range(1, 3), id => Assert.Equal(Position(match, id), Position(restored, id)));
        Assert.Empty(match.Capture().Movement!.Pending);
    }

    [Fact]
    public void DynamicBlockerForcesBoundedReplanAroundIt()
    {
        var hq = new Building(new(2), Blue, new(-40, -20), BuildingKind.Headquarters, 1500);
        var nav = new Navigation();
        var map = World([Actor(1, -20, 0), hq]);
        var match = new GameSimulation(map, Config, nav, new Sight());
        match.Schedule(new MoveCommand(Blue, 1, 1, [new(1)], new(24, 0)));
        match.Schedule(new BuildCommand(Blue, 12, 2, hq.Id, BuildingKind.Barracks, new(0, 0)));
        for (var tick = 0; tick < 350 && Position(match, 1) != new SimVector(24, 0); tick++)
        {
            match.Tick();
            var point = Position(match, 1);
            if (tick > 12)
                Assert.False(nav.Blocks(point));
        }
        Assert.Equal(new SimVector(24, 0), Position(match, 1));
        Assert.True(match.MovementMetrics.Replans > 0);
    }

    [Fact]
    public void AttackMoveStopsToFireThenReachesItsReservedEndpoint()
    {
        var match = new GameSimulation(World([Actor(1, -15, 0), Actor(2, 0, 0, UnitKind.EngineerSquad, Orange, hp: 12)]),
            Config, new Navigation(), new Sight());
        match.Schedule(new MoveCommand(Blue, 1, 1, [new(1)], new(20, 0), attackMove: true));
        var paused = false;
        var killed = false;
        for (var i = 0; i < 350; i++)
        {
            var previous = Position(match, 1);
            var events = match.Tick();
            killed |= events.OfType<EntityDestroyed>().Any(item => item.Entity.Value == 2);
            if (!killed && previous == Position(match, 1) && i > 20)
                paused = true;
            if (Position(match, 1) == new SimVector(20, 0))
                break;
        }
        Assert.True(paused && killed);
        Assert.Equal(new SimVector(20, 0), Position(match, 1));
        Assert.Empty(match.Capture().Movement!.Traveling);
    }

    [Fact]
    public void DestroyedActorsReleaseRoutesAndPendingSlots()
    {
        var config = LegacyContentAdapter.ToGameConfiguration(Catalog, Rules with { PathBudget = 1 });
        var map = World([Actor(1, -15, 0), Actor(2, -20, 5, hp: 1),
            Actor(3, -23, 5, player: Orange)]);
        var match = new GameSimulation(map, config, new Navigation(), new Sight());
        match.Schedule(new MoveCommand(Blue, 1, 1, [new(1), new(2)], new(20, 0)));
        var events = match.Tick();
        Assert.Contains(events.OfType<EntityDestroyed>(), item => item.Entity.Value == 2);
        var saved = match.Capture();
        Assert.DoesNotContain(saved.Movement!.Pending, item => item.Actor.Value == 2);
        Assert.DoesNotContain(saved.Movement.Traveling, item => item.Actor.Value == 2);
        var resumed = GameSimulation.Restore(map, config, new Navigation(), new Sight(), saved);
        Assert.False(resumed.World.TryGetUnitPosition(new(2), out _));
    }

    [Fact]
    public void FocusedAttackAndEngineerRepairStillReachWorkingRange()
    {
        var map = World([Actor(1, -25, 0, UnitKind.Tank, hp: 600),
            Actor(2, -34, -10, UnitKind.EngineerSquad, hp: 300),
            Actor(3, 0, 0, UnitKind.EngineerSquad, Orange, hp: 300)]);
        var match = new GameSimulation(map, Config, new Navigation(), new Sight());
        var initial = match.Capture();
        var wounded = initial with
        {
            Units = initial.Units.Select(unit => unit.Id.Value == 1 ? unit with { HitPoints = 450 } : unit).ToImmutableArray()
        };
        match = GameSimulation.Restore(map, Config, new Navigation(), new Sight(), wounded);
        match.Schedule(new AttackCommand(Blue, 1, 1, [new(1)], new(3)));
        match.Schedule(new RepairCommand(Blue, 1, 2, [new(2)], new(1)));
        var fired = false;
        var repaired = false;
        for (var i = 0; i < 260; i++)
        {
            var events = match.Tick();
            fired |= events.OfType<WeaponFired>().Any(evt => evt.Attacker.Value == 1 && evt.Target.Value == 3);
            repaired |= events.OfType<TankRepaired>().Any(evt => evt.Engineer.Value == 2);
        }
        Assert.True(fired && repaired);
    }

    [Fact]
    public void FormatsSevenThroughNineLoadAndNewAdvancedSavesWriteTwelve()
    {
        var map = World([Actor(1, -20, 0)]);
        var oldConfig = LegacyContentAdapter.ToGameConfiguration(Catalog);
        var legacy = LegacyContentAdapter.ToGameConfiguration(ContentLoader.LoadDefault());
        var old = new GameSimulation(map, oldConfig, new Navigation(), new Sight());
        old.Schedule(new MoveCommand(Blue, 1, 1, [new(1)], new(30, 0)));
        old.Tick();
        var path = Path.Combine(Path.GetTempPath(), $"formation-{Guid.NewGuid()}.json");
        try
        {
            new MatchSaveFile(path, "arena", oldConfig).Write(old.Capture());
            var newFile = new MatchSaveFile(path, "arena", Config);
            var migrated = GameSimulation.Restore(map, Config, new Navigation(), new Sight(), newFile.Read<SimulationCheckpoint>());
            Assert.Null(old.Capture().Movement);
            Assert.Equal(Route(old, 1).ToArray(), Route(migrated, 1).ToArray());
            newFile.Write(migrated.Capture());
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            Assert.Equal(12, doc.RootElement.GetProperty("schemaVersion").GetInt32());
            Assert.NotNull(newFile.Read<SimulationCheckpoint>().Movement);
            var v9 = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            v9["schemaVersion"] = 9;
            File.WriteAllText(path, v9.ToJsonString());
            var priorFormation = GameSimulation.Restore(map, Config, new Navigation(), new Sight(), newFile.Read<SimulationCheckpoint>());
            Assert.Equal(Route(migrated, 1).ToArray(), Route(priorFormation, 1).ToArray());
            var legacyFile = new MatchSaveFile(path, "arena", legacy);
            legacyFile.Write(new GameSimulation(map, legacy, new Navigation(), new Sight()).Capture());
            Assert.Null(legacyFile.Read<SimulationCheckpoint>().Movement);
        }
        finally { File.Delete(path); }
    }

    internal static Unit Actor(int id, float x, float z, UnitKind kind = UnitKind.InfantrySquad,
        PlayerId? player = null, int hp = 400) => new(new(id), player ?? Blue, new(x, z), kind, hp);

    internal static WorldEntities World(IEnumerable<WorldEntity> units) => new(units, construction:
        new ConstructionLayout(new(new(-100, -100), new(100, 100)),
            ImmutableDictionary<PlayerId, ConstructionBounds>.Empty.Add(Blue, new(new(-95, -95), new(95, 50))), []));

    internal static SimVector Position(GameSimulation match, int id) =>
        match.World.TryGetUnitPosition(new(id), out var result) ? result : throw new InvalidOperationException();

    private static ImmutableArray<SimVector> Route(GameSimulation match, int id) =>
        match.Capture().Units.Single(unit => unit.Id.Value == id).Route!.Value.Waypoints;

    internal static float Distance(SimVector a, SimVector b) =>
        MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Z - b.Z, 2));

    internal sealed class Sight : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => true;
    }

    internal sealed class Navigation : ILocalMovementNavigation, IConstructionNavigation
    {
        private IReadOnlyList<ConstructionBounds> _obstacles = [];
        public int Requests { get; private set; }
        public Func<SimVector, SimVector, bool>? Reachable { get; init; }
        public void SetConstructionObstacles(IReadOnlyList<ConstructionBounds> footprints) => _obstacles = footprints;
        public bool Blocks(SimVector point) => _obstacles.Any(area => area.Contains(point));
        public bool CanTraverse(SimVector from, SimVector to)
        {
            var samples = (int)MathF.Ceiling(Distance(from, to) * 2) + 1;
            return !_obstacles.Any(obstacle => Enumerable.Range(0, samples + 1).Any(index =>
                obstacle.Contains(new SimVector(from.X + (to.X - from.X) * index / samples, from.Z + (to.Z - from.Z) * index / samples))));
        }

        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int movementMask)
        {
            Requests++;
            if (Reachable?.Invoke(start, destination) == false)
                return [];
            if (CanTraverse(start, destination))
                return [destination];
            var a = new SimVector(start.X, 10);
            var b = new SimVector(destination.X, 10);
            return CanTraverse(start, a) && CanTraverse(a, b) && CanTraverse(b, destination)
                ? [a, b, destination] : [];
        }
    }

    [Theory]
    [InlineData(20)]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(200)]
    public void FixedMovementWorkload(int count)
    {
        if (Environment.GetEnvironmentVariable("IRON_MOVEMENT_BENCH") != "1" && count != 20)
            return;
        var nav = new Navigation();
        var roster = Enumerable.Range(0, count).Select(index => Actor(index + 1,
            -55 + (index / 10) * 2, (index % 10 - 4.5f) * 3)).ToArray();
        var match = new GameSimulation(World(roster), Config, nav, new Sight());
        var timer = new List<double>(800);
        for (var tick = 1; tick <= 800 && match.MovementMetrics.Completed < count; tick++)
        {
            if (tick == 1)
                for (var index = 0; index < count; index++)
                {
                    var origin = roster[index].Position;
                    match.Schedule(new MoveCommand(Blue, tick, index + 1, [new(index + 1)], new(origin.X + 85, origin.Z)));
                }
            var now = Stopwatch.GetTimestamp();
            match.Tick();
            timer.Add(Stopwatch.GetElapsedTime(now).TotalMilliseconds);
        }
        timer.Sort();
        double Percentile(double percentile) => timer[(int)Math.Ceiling(timer.Count * percentile) - 1];
        var result = match.MovementMetrics;
        output.WriteLine($"{count} actors · ticks {timer.Count} · p50/p95/p99 {Percentile(.5):F3}/{Percentile(.95):F3}/{Percentile(.99):F3} ms · "
            + $"paths {result.Paths} · deferred {result.Deferred} · replans {result.Replans} · spatial {result.Candidates} · "
            + $"congestion {result.Congestion} · recovered {result.Recoveries} · completed {result.Completed}/{count} · "
            + $"mean travel {result.TravelTicks / Math.Max(1d, result.Completed) / 20:F2}s · working set {Environment.WorkingSet / 1048576d:F1} MiB");
        Assert.Equal(count, result.Completed);
    }
}
