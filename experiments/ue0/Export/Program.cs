using System.Text.Json;
using IronDominion.Domain;
using IronDominion.Application;
using IronDominion.Infrastructure.Content;
using IronDominion.Infrastructure.Scenarios;

if (args.Length != 1) throw new ArgumentException("Expected replay output path");
var content = ContentLoader.LoadEconomic();
var config = LegacyContentAdapter.ToGameConfiguration(content,
    MovementContentLoader.Load(content), EconomicContentLoader.Load(content));
var scenario = ScenarioLoader.LoadBuiltIn(content).Get(ScenarioLoader.EconomicId);
var world = WorldFactory.Create(scenario, content);
var blue = new PlayerId(1);
// Same additions and ordering as graphics_capture.gd. Retain the real map roster.
foreach (var (kind, x, z, turns) in new[] {
    (BuildingKind.Barracks,-109,32,1), (BuildingKind.TankFactory,-76,24,0),
    (BuildingKind.Airport,-50,27,0), (BuildingKind.ResearchCenter,-58,51,3),
    (BuildingKind.SupplyCenter,-92,74,1), (BuildingKind.PowerPlant,-111,65,1) })
{
    var spec = config.Buildings.Single(b => b.Kind == kind);
    var placement = new BuildingPlacement(blue, kind, new(x,z), turns);
    world.SpawnBuilding(placement, spec.MaxHp, config.ProductionExit(placement, spec.Construction!));
}
Unit Spawn(UnitKind kind, int x, int z) =>
    world.SpawnUnit(blue, new(x,z), kind, config.Units.Single(u => u.Kind == kind).MaxHp,
        kind == UnitKind.ReconHelicopter ? 1L : null);
var tank = Spawn(UnitKind.Tank,-80,52);
Spawn(UnitKind.SupplyTruck,-71,78);
Spawn(UnitKind.MobileAirDefense,-66,56);
Spawn(UnitKind.ReconHelicopter,-47,30);
var adapter = new Fixture();
var game = new GameSession(world, config, adapter, adapter);
var frames = new List<object>();
var previous = new Dictionary<int, SimVector>();
var yaw = new Dictionary<int, double>();
var events = new List<string>();
for (int t = 0; t <= 200; t++)
{
    var view = game.Observe(blue);
    var actors = new List<Actor>();
    foreach (var b in view.Buildings)
    {
        var plan = config.Buildings.Single(x => x.Kind == b.Kind).Construction!;
        var placement = ((Building)world.Find(b.Id)!).Placement;
        actors.Add(new(b.Id.Value, b.Kind.ToString(), b.Position.X, b.Position.Z, 0,
            (placement?.QuarterTurns ?? 0) * -90, false, plan.Width, plan.Depth));
    }
    foreach (var u in view.Units)
    {
        int id = u.Id.Value;
        if (previous.TryGetValue(id, out var last) && u.Position != last)
            yaw[id] = Math.Atan2(u.Position.X - last.X, last.Z - u.Position.Z) * 180 / Math.PI;
        previous[id] = u.Position;
        actors.Add(new(id, u.Kind.ToString(), u.Position.X, u.Position.Z, u.Altitude,
            yaw.GetValueOrDefault(id), u.IsMoving, 0, 0));
    }
    frames.Add(new { tick = view.Tick, actors = actors.OrderBy(a => a.Id).ToArray(), events = events.ToArray() });
    if (t == 200) break;
    if (t is 0 or 100)
        game.Commands.ScheduleMove(blue, [tank.Id], new(-80, t == 0 ? 37 : 52));
    events.Clear();
    foreach (var result in game.AdvanceOneTick().OfType<CommandProcessed>())
        if (result.Command.Player == blue)
        {
            if (!result.Result.Accepted) throw new InvalidOperationException(result.Result.ToString());
            events.Add("move-accepted");
        }
}
var replay = new { version = 1, scenario = scenario.Id, hz = GameSession.TicksPerSecond,
    perspective = 1, units = "m", axes = "x-east,z-south,y-up", frames };
File.WriteAllBytes(args[0], JsonSerializer.SerializeToUtf8Bytes(replay, JsonSerializerOptions.Web));

record Actor(int Id, string Kind, float X, float Z, float Y, double Yaw, bool Moving, float Width, float Depth)
{
    public int Team => 1;
    public bool Visible => true;
}

sealed class Fixture : INavigationService, ILineOfSightService
{
    public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int mask) => [destination];
    public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => true;
}
