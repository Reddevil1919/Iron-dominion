#if DEBUG
using System.Text.Json;
using Godot;
using IronDominion.Application;
using IronDominion.Domain;

namespace IronDominion.Game;

public partial class Battlefield
{
    private GateProbe? _gateProbe;

    private void RunGateProbe(GameSession session, IReadOnlyList<IGameEvent> events)
    {
        if (_gateProbe is not { } probe)
            return;
        var tick = session.World.Tick;
        foreach (var item in events)
        {
            switch (item)
            {
                case UnitSpawned spawn:
                    probe.Record(probe.Produced, $"{spawn.Unit.Owner!.Value.Value}:{spawn.Unit.Kind}");
                    break;
                case EntityDestroyed death when _views.FirstOrDefault(view => view.Id == death.Entity) is { } unit:
                    probe.Record(probe.Destroyed, $"{unit.Player.Value}:{unit.Kind}");
                    break;
                case EntityDestroyed death:
                    probe.DestroyedBuildings.Add(death.Entity);
                    break;
                case BuildingCompleted complete:
                    probe.CompletedBuildings[complete.Building.Id] = complete.Building;
                    if (probe.CompletedBuildings.Values.Any(building => building.Id != complete.Building.Id
                        && building.Owner == complete.Building.Owner && building.Kind == complete.Building.Kind
                        && probe.DestroyedBuildings.Contains(building.Id)))
                        probe.Record(probe.Recovery, $"{complete.Building.Owner!.Value.Value}:{complete.Building.Kind}");
                    break;
                case FiringPositionUnavailable:
                    probe.UnreachableApproaches++;
                    break;
            }
        }
        if (tick % 20 == 0)
        {
            var saved = session.Capture().Simulation;
            probe.MaxConcurrentBlocked = Math.Max(probe.MaxConcurrentBlocked,
                saved.Movement?.Traveling.Count(travel => travel.BlockedTicks >= 100) ?? 0);
            foreach (var player in new[] { LocalPlayer, Opponent })
                if (session.Observe(player).Economy?.Power.Deficit == true)
                    probe.PowerShortageSeconds[player.Value]++;
        }
    }

    private bool TryGateOpening(GameSession session, PlayerObservation world)
    {
        if (_gateProbe is not { } probe)
            return false;
        var commands = session.Commands.ForPlayer(LocalPlayer);
        if (probe.Opening == "research" && session.World.WorkshopResearch(LocalPlayer) is null
            && world.Buildings.FirstOrDefault(building => building.Kind == BuildingKind.ResearchCenter) is { } research
            && world.Credits >= probe.ResearchCost)
        {
            session.Commands.ScheduleWorkshopResearch(LocalPlayer, research.Id);
            return true;
        }

        if (probe.FirstBuilding is not null)
        {
            if (!probe.PressureIssued && probe.Opening is "infantry" or "defense" && world.Tick >= 160
                && world.Units.FirstOrDefault(unit => unit.Kind == UnitKind.InfantrySquad) is { Id.Value: > 0 } rifle
                && world.Buildings.FirstOrDefault(building => building.Kind == BuildingKind.Headquarters) is { } baseBuilding)
            {
                var sector = world.Sectors.MinBy(site => (site.Position.X - baseBuilding.Position.X) * (site.Position.X - baseBuilding.Position.X)
                    + (site.Position.Z - baseBuilding.Position.Z) * (site.Position.Z - baseBuilding.Position.Z));
                if (probe.Opening == "infantry")
                    commands.AttackMove([rifle.Id], sector.Position);
                else
                    commands.Move(rifle.Id, new SimVector(baseBuilding.Position.X + 17, baseBuilding.Position.Z - 9));
                probe.PressureIssued = true;
                return true;
            }
            return false;
        }

        if (world.ConstructionZone is not { } zone || world.Buildings.FirstOrDefault(building =>
            building.Kind == BuildingKind.Headquarters) is not { } hq)
            return false;
        var kind = probe.Opening switch
        {
            "economy" => BuildingKind.SupplyCenter,
            "armor" => BuildingKind.TankFactory,
            "research" => BuildingKind.ResearchCenter,
            _ => BuildingKind.Barracks
        };
        var focus = new SimVector(hq.Position.X + (probe.Opening == "defense" ? 13 : -8),
            hq.Position.Z + (probe.Seed % 3 - 1) * 5);
        var cells = from x in Enumerable.Range(1, (int)((zone.Maximum.X - zone.Minimum.X) / 4) - 1)
                    from y in Enumerable.Range(1, (int)((zone.Maximum.Z - zone.Minimum.Z) / 4) - 1)
                    let p = new SimVector(zone.Minimum.X + x * 4, zone.Minimum.Z + y * 4)
                    orderby (p.X - focus.X) * (p.X - focus.X) + (p.Z - focus.Z) * (p.Z - focus.Z), x, y
                    select p;
        foreach (var point in cells)
        for (var step = 0; step < 4; step++)
        {
            var turn = (step + probe.Seed) % 4;
            if (!commands.CanBuild(hq.Id, kind, point, turn))
                continue;
            commands.Build(hq.Id, kind, point, turn);
            probe.FirstBuilding = kind;
            return true;
        }
        return false;
    }

    public string GetGateReport()
    {
        var session = _session!;
        var probe = _gateProbe!;
        var state = session.Capture().Simulation;
        return JsonSerializer.Serialize(new
        {
            probe.Opening, probe.Seed, FirstBuilding = probe.FirstBuilding?.ToString(),
            Result = session.World.Result.ToString(), session.World.Tick,
            Rejections = _testRejected, probe.Produced, probe.Destroyed, BuildingsDestroyed = probe.DestroyedBuildings.Count,
            probe.Recovery, probe.PowerShortageSeconds, probe.UnreachableApproaches, probe.MaxConcurrentBlocked,
            BlockedAtFinish = state.Movement?.Traveling.Count(travel => travel.BlockedTicks >= 100) ?? 0,
            Logistics = state.Logistics!.Ledgers.Select(ledger => new
            {
                Player = ledger.Player.Value, ledger.Delivered, ledger.Lost, ledger.IdleTicks,
                ledger.Failed, ledger.Deliveries, ledger.Transactions
            }),
            ResourcesLoaded = state.Logistics!.Ledgers.Sum(ledger => ledger.Delivered + ledger.Lost)
                + state.Logistics!.Trucks.Sum(truck => (long)truck.Cargo),
            IdleTrucksAtFinish = state.Logistics!.Trucks.Count(truck => truck.Phase == LogisticsPhase.Idle),
            AttackApproachesSinceReload = session.AttackApproachMetrics,
            PassageTrafficSinceReload = session.PassageMetrics,
            MovementSinceReload = session.MovementMetrics
        });
    }

    private sealed class GateProbe(string opening, int seed, int researchCost)
    {
        internal string Opening { get; } = opening;
        internal int Seed { get; } = seed;
        internal int ResearchCost { get; } = researchCost;
        internal BuildingKind? FirstBuilding;
        internal bool PressureIssued;
        internal int MaxConcurrentBlocked, UnreachableApproaches;
        internal readonly Dictionary<string, int> Produced = [], Destroyed = [], Recovery = [];
        internal readonly HashSet<EntityId> DestroyedBuildings = [];
        internal readonly Dictionary<EntityId, Building> CompletedBuildings = [];
        internal readonly Dictionary<int, int> PowerShortageSeconds = new() { [1] = 0, [2] = 0 };

        internal void Record(Dictionary<string, int> events, string key) => events[key] = events.GetValueOrDefault(key) + 1;
    }
}
#endif
