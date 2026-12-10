using System.Text.Json.Nodes;
using IronDominion.AI;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;
using IronDominion.Infrastructure.Persistence;
using IronDominion.Simulation;
using Xunit;

namespace IronDominion.Integration.Tests;

public sealed class AdvancedCombatTests
{
    private static readonly PlayerId Blue = new(1);
    private static readonly PlayerId Orange = new(2);
    private static readonly EntityId First = new(1);
    private static readonly EntityId Second = new(2);
    private static readonly GameConfiguration Configuration = LegacyContentAdapter.ToGameConfiguration(ContentLoader.LoadAdvanced());
    private static readonly Navigation Nav = new();

    [Fact]
    public void BothCatalogFormatsPreserveTheirOwnTankConfiguration()
    {
        var legacy = ContentLoader.LoadDefault();
        var advanced = ContentLoader.LoadAdvanced();
        Assert.Equal(2, legacy.SchemaVersion);
        Assert.Equal(3, advanced.SchemaVersion);
        Assert.Null(LegacyContentAdapter.ToGameConfiguration(legacy).Combat);
        Assert.Equal(new[] { "tank_cannon", "coaxial_burst" }, Configuration.Combat!.Units[UnitKind.Tank].Weapons.Select(weapon => weapon.Id));
        Assert.Equal(2, Configuration.Combat.Units[UnitKind.Tank].Armor.Against(DamageType.AntiTank));
        Assert.Equal(0.1m, Configuration.Combat.Units[UnitKind.Tank].Armor.Against(DamageType.Rifle));
        Assert.Equal(3, DamageResolver.Resolve(5, 0.5m));
        Assert.Equal(4, DamageResolver.Resolve(14, 0.5m, 0.5m));
        Assert.Equal(0, DamageResolver.Resolve(10, 0));
    }

    [Theory]
    [InlineData("armorId", "\"missing_armor\"")]
    [InlineData("weaponIds", "[\"missing_weapon\"]")]
    [InlineData("producerId", "\"missing_factory\"")]
    public void AdvancedCatalogRejectsBrokenReferences(string field, string value)
    {
        using var source = typeof(ContentLoader).Assembly.GetManifestResourceStream("IronDominion.AdvancedContent.json")!;
        var doc = JsonNode.Parse(source)!;
        doc["units"]![0]![field] = JsonNode.Parse(value);
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(doc.ToJsonString()));
        Assert.Contains(field, Assert.Throws<InvalidDataException>(() => ContentLoader.Load(stream)).Message);
    }

    [Theory]
    [InlineData(UnitKind.AntiTankSquad, UnitKind.Tank, 15)]
    [InlineData(UnitKind.InfantrySquad, UnitKind.AntiTankSquad, 8)]
    [InlineData(UnitKind.MobileAirDefense, UnitKind.ReconHelicopter, 15)]
    public void ControlledCounterEncounters(UnitKind winner, UnitKind loser, float distance)
    {
        var match = Match(Actor(1, Blue, winner, 0), Actor(2, Orange, loser, distance));
        for (var i = 0; i < 800 && Hp(match, Second) > 0; i++)
            match.Tick();
        Assert.Equal(0, Hp(match, Second));
        Assert.True(Hp(match, First) > 0);
    }

    [Fact]
    public void WeaponsRespectRangeAndUseIndependentCooldowns()
    {
        var match = Match(Actor(1, Blue, UnitKind.Tank, 0), Actor(2, Orange, UnitKind.EngineerSquad, 8));
        var fired = Enumerable.Range(0, 42).SelectMany(_ => match.Tick().OfType<WeaponFired>()).ToArray();
        Assert.Equal(new long[] { 1, 41 }, fired.Where(shot => shot.WeaponId == "tank_cannon").Select(shot => shot.Tick));
        Assert.Equal(new long[] { 1, 16, 31 }, fired.Where(shot => shot.WeaponId == "coaxial_burst").Select(shot => shot.Tick));
        var tooClose = Match(Actor(1, Blue, UnitKind.AntiTankSquad, 0), Actor(2, Orange, UnitKind.Tank, 3));
        Assert.DoesNotContain(tooClose.Tick(), item => item is WeaponFired shot && shot.Attacker == First);
    }

    [Fact]
    public void IncompatibleMixedSelectionIsRejectedBeforeAnyFocusChanges()
    {
        var match = Match(Actor(1, Blue, UnitKind.InfantrySquad, 0), Actor(2, Orange, UnitKind.ReconHelicopter, 9),
            Actor(3, Blue, UnitKind.MobileAirDefense, 0, 5), Actor(4, Blue, UnitKind.EngineerSquad, 0, -5));
        match.Schedule(new AttackCommand(Blue, 1, 1, [First, new(3)], Second));
        match.Schedule(new AttackCommand(Blue, 1, 2, [new(4)], Second));
        var events = match.Tick();
        Assert.Equal(new[] { "incompatible_target_domain", "unit_cannot_attack" }, events.OfType<CommandProcessed>()
            .Select(order => order.Result.RejectionCode));
        var shot = Assert.Single(events.OfType<WeaponFired>());
        Assert.Equal(new EntityId(3), shot.Attacker);
        Assert.Equal(Second, shot.Target);
        Assert.Null(match.World.FocusedTarget(First));
    }

    [Fact]
    public void ObstructedAirTargetsStayHiddenAndEquidistantTargetsUseIdOrder()
    {
        var map = new WorldEntities([Actor(1, Blue, UnitKind.MobileAirDefense, 0),
            Actor(3, Orange, UnitKind.ReconHelicopter, 10), Actor(2, Orange, UnitKind.ReconHelicopter, -10)]);
        var sight = new Sight { Clear = false };
        var match = new GameSimulation(map, Configuration, Nav, sight);
        match.Schedule(new AttackCommand(Blue, 1, 1, [First], Second));
        Assert.Equal("target_not_visible", Assert.Single(match.Tick().OfType<CommandProcessed>()).Result.RejectionCode);
        sight.Clear = true;
        Assert.Equal(Second, Assert.Single(match.Tick().OfType<WeaponFired>()).Target);
    }

    [Fact]
    public void DirectionalCoverReducesDamageAndAppliesSuppression()
    {
        var target = Actor(2, Orange, UnitKind.EngineerSquad, 0);
        var cover = new CoverZone(new(-2, -2), new(2, 2), CoverFacing.East);
        var east = new GameSimulation(new WorldEntities([Actor(1, Blue, UnitKind.InfantrySquad, 5), target], [cover]),
            Configuration, Nav, new Sight());
        var west = new GameSimulation(new WorldEntities([Actor(1, Blue, UnitKind.InfantrySquad, -5), target], [cover]),
            Configuration, Nav, new Sight());
        Assert.Equal(7, Assert.Single(east.Tick().OfType<EntityDamaged>()).Damage);
        Assert.Equal(10, Assert.Single(west.Tick().OfType<EntityDamaged>()).Damage);
        Assert.True(east.World.IsSuppressed(Second));
    }

    [Fact]
    public void SimultaneousLethalShotsBothApply()
    {
        var match = Match(new Unit(First, Blue, new(0, 0), UnitKind.InfantrySquad, 10),
            new Unit(Second, Orange, new(7, 0), UnitKind.InfantrySquad, 10));
        Assert.Equal(new[] { First, Second }, match.Tick().OfType<EntityDestroyed>().Select(death => death.Entity));
    }

    [Fact]
    public void SplashPersistsAfterShooterDeathAndDoesNotHitFriendliesOrOutsideTheRadius()
    {
        var match = Match(new Unit(First, Blue, new(0, 0), UnitKind.AntiTankSquad, 1),
            Actor(2, Orange, UnitKind.Tank, 10), Actor(3, Orange, UnitKind.Tank, 10, 2.5f),
            Actor(4, Orange, UnitKind.Tank, 10, 2.51f), Actor(5, Blue, UnitKind.EngineerSquad, 10, -2));
        match.Schedule(new AttackCommand(Orange, 1, 1, [Second], First));
        Assert.Contains(match.Tick(), item => item is EntityDestroyed death && death.Entity == First);
        for (var i = 0; i < 11; i++)
            Assert.DoesNotContain(match.Tick(), item => item is ProjectileImpacted);
        var impacts = match.Tick();
        Assert.Single(impacts.OfType<ProjectileImpacted>());
        Assert.Equal(500, Hp(match, Second));
        Assert.Equal(570, Hp(match, new(3)));
        Assert.Equal(600, Hp(match, new(4)));
        // Rifle/cannon crossfire may damage the engineer on tick 1, but the rocket adds no damage.
        Assert.DoesNotContain(impacts.OfType<EntityDamaged>(), item => item.Entity == new EntityId(5));
    }

    [Fact]
    public void FixedPointFallsBackToSplashAfterTargetDies()
    {
        var match = Match(Actor(1, Blue, UnitKind.AntiTankSquad, 0),
            new Unit(Second, Orange, new(10, 0), UnitKind.Tank, 5),
            Actor(3, Orange, UnitKind.Tank, 11), Actor(4, Blue, UnitKind.Tank, 10, -8));
        Assert.Contains(match.Tick(), item => item is EntityDestroyed death && death.Entity == Second);
        for (var i = 0; i < 12; i++)
            match.Tick();
        Assert.True(Hp(match, new(3)) <= 528);
    }

    [Fact]
    public void PendingImpactsRoundTripInFormatEightAndDuplicateStateIsRejected()
    {
        var map = new WorldEntities([Actor(1, Blue, UnitKind.AntiTankSquad, 0), Actor(2, Orange, UnitKind.Tank, 15)]);
        var match = new GameSimulation(map, Configuration, Nav, new Sight());
        match.Tick();
        var checkpoint = match.Capture();
        var flight = Assert.Single(checkpoint.Combat!.Projectiles);
        var invalid = checkpoint with { Combat = checkpoint.Combat with { Projectiles = [flight, flight] } };
        Assert.Throws<InvalidDataException>(() => GameSimulation.Restore(map, Configuration, Nav, new Sight(), invalid));

        var path = Path.Combine(Path.GetTempPath(), $"advanced-{Guid.NewGuid():N}.json");
        try
        {
            var advanced = new MatchSaveFile(path, "arena", Configuration);
            advanced.Write(checkpoint);
            Assert.Equal(8, JsonNode.Parse(File.ReadAllText(path))!["schemaVersion"]!.GetValue<int>());
            var legacy = new MatchSaveFile(path, "arena", LegacyContentAdapter.ToGameConfiguration(ContentLoader.LoadDefault()));
            Assert.Throws<InvalidDataException>(() => legacy.Read<SimulationCheckpoint>());
            var restored = GameSimulation.Restore(map, Configuration, Nav, new Sight(), advanced.Read<SimulationCheckpoint>());
            var impacts = 0;
            for (var i = 0; i < 20; i++)
            {
                var original = match.Tick();
                var resumed = restored.Tick();
                Assert.Equal(original.ToArray(), resumed.ToArray());
                impacts += resumed.OfType<ProjectileImpacted>().Count();
            }

            Assert.Equal(1, impacts);
            Assert.Equal(500, Hp(restored, Second));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(UnitKind.Tank, UnitKind.AntiTankSquad, BuildingKind.Barracks)]
    [InlineData(UnitKind.ReconHelicopter, UnitKind.MobileAirDefense, BuildingKind.TankFactory)]
    public void AiTrainsAndSpawnsTheCounterToAnObservedThreat(UnitKind threat, UnitKind counter, BuildingKind producer)
    {
        var barracks = new Building(new(4), Blue, new(-14, 0), BuildingKind.Barracks, 700, new(-20, 0));
        var factory = new Building(new(5), Blue, new(-14, 15), BuildingKind.TankFactory, 1000, new(-20, 15));
        var map = new WorldEntities([Actor(1, Blue, UnitKind.EngineerSquad, 0), Actor(2, Orange, threat, 15), barracks, factory]);
        var session = new GameSession(map, Configuration, Nav, new Sight());
        var commander = new EnemyCommander(Configuration);
        for (var i = 0; i < 40; i++)
            session.AdvanceOneTick();
        var observation = session.Observe(Blue);
        Assert.Single(observation.Contacts);
        commander.Plan(observation, session.Commands.ForPlayer(Blue));
        var order = Assert.Single(session.AdvanceOneTick().OfType<CommandProcessed>(), result => result.Command is TrainUnitCommand);
        Assert.True(order.Result.Accepted);
        Assert.Equal(counter, ((TrainUnitCommand)order.Command).Kind);
        Assert.Equal(producer == BuildingKind.Barracks ? barracks.Id : factory.Id, ((TrainUnitCommand)order.Command).Producer);
        var progress = Enumerable.Range(0, 400).SelectMany(_ => session.AdvanceOneTick()).OfType<UnitSpawned>();
        Assert.Equal(counter, Assert.Single(progress).Unit.Kind);
    }

    private static GameSimulation Match(params WorldEntity[] units) => new(new WorldEntities(units), Configuration, Nav, new Sight());

    private static Unit Actor(int id, PlayerId owner, UnitKind kind, float x, float z = 0) =>
        new(new(id), owner, new(x, z), kind, Configuration.Units.Single(unit => unit.Kind == kind).MaxHp);

    private static int Hp(GameSimulation match, EntityId id) =>
        match.World.TryGetHitPoints(id, out var hp) ? hp : throw new InvalidOperationException();

    private sealed class Sight : ILineOfSightService
    {
        public bool Clear { get; set; } = true;
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => Clear;
    }

    private sealed class Navigation : INavigationService
    {
        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int mask) => [destination];
    }
}
