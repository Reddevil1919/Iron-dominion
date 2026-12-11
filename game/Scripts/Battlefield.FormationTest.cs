#if DEBUG
using System.Collections.Immutable;
using Godot;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;
using IronDominion.Simulation;

namespace IronDominion.Game;

public partial class Battlefield
{
    // The headless smoke drives the production rectangle router and fixed-tick simulation on a controlled choke.
    public Godot.Collections.Dictionary ExerciseFormationCorridor(bool opposing)
        => RunCorridor(opposing, opposing ? 5f : 1.25f, false);

    public Godot.Collections.Dictionary ReproduceDirectionalStall(bool trucks)
        => RunCorridor(true, trucks ? 2.4f : 1.25f, trucks);

    public Godot.Collections.Dictionary ExercisePassageCancellation(bool casualty)
        => RunCorridor(true, 1.25f, false, casualty ? "death" : "orders");

    private static Godot.Collections.Dictionary RunCorridor(bool opposing, float halfWidth, bool trucks, string? interrupt = null)
    {
        var floor = new Rect2(-70, -20, 140, 40);
        Rect2[] holes = [new(-5, -20, 10, 20 - halfWidth), new(-5, halfWidth, 10, 20 - halfWidth)];
        var geometry = new ConstructionRoutes(floor, holes);
        var passages = ConstructionRoutes.FindPassages(holes);
        var navigation = new CorridorNavigation(geometry, passages);
        var bounds = new ConstructionBounds(new(-70, -20), new(70, 20));
        var actors = Enumerable.Range(1, 20).Select(index =>
        {
            var right = opposing && index > 10;
            var row = right ? index - 11 : index - 1;
            var point = new SimVector((right ? 1 : -1) * (10 + row * (trucks ? 4.2f : 2.12f)), right ? -0.6f : 0.6f);
            return new Unit(new(index), LocalPlayer, point, trucks ? UnitKind.SupplyTruck : UnitKind.InfantrySquad,
                trucks ? 350 : interrupt == "death" && index == 1 ? 1 : 400);
        }).ToArray();
        var layout = new ConstructionLayout(bounds, ImmutableDictionary<PlayerId, ConstructionBounds>.Empty, []);
        var world = new WorldEntities(interrupt == "death"
            ? [.. actors, new Unit(new(21), Opponent, new(12, 6), UnitKind.InfantrySquad, 400)] : actors, construction: layout);
        ILineOfSightService sight = interrupt == "death" ? new SingleTargetSight() : new CorridorSight();
        var content = trucks ? ContentLoader.LoadEconomic() : ContentLoader.LoadAdvanced();
        var setup = LegacyContentAdapter.ToGameConfiguration(content, MovementContentLoader.Load(content),
            trucks ? EconomicContentLoader.Load(content) : null);
        var match = new GameSimulation(world, setup, navigation, sight);
        var group = actors.Where(actor => actor.Position.X < 0).Select(actor => actor.Id).ToArray();
        match.Schedule(new MoveCommand(LocalPlayer, 1, 1, group, new(25, 0), formation: FormationKind.Box));
        if (opposing)
            match.Schedule(new MoveCommand(LocalPlayer, 1, 2, actors.Skip(10).Select(actor => actor.Id).ToArray(),
                new(-25, 0), formation: FormationKind.Box));

        GameSimulation? resumed = null;
        var minSeparation = float.PositiveInfinity;
        var positions = new Vector2?[actors.Length];
        EntityId? halted = null;
        var replacement = new EntityId(20);
        var replacementPoint = new SimVector(34, -9);
        var insideAtDeath = false;
        var expected = interrupt is null ? actors.Length : actors.Length - 1;
        for (var tick = 1; tick <= 1400 && match.MovementMetrics.Completed < expected; tick++)
        {
            var passagesNow = match.Capture().Movement!.Passages ?? [];
            if (interrupt == "orders" && halted is null && passagesNow.Length > 0)
            {
                var crossing = passagesNow.SelectMany(passage => passage.Admitted).FirstOrDefault(actor => actor.Entered);
                if (crossing.Actor.Value > 0 && crossing.Actor != replacement)
                {
                    halted = crossing.Actor;
                    var hold = new HoldPositionCommand(LocalPlayer, tick, 3, [crossing.Actor]);
                    var move = new MoveCommand(LocalPlayer, tick, 4, [replacement], replacementPoint);
                    match.Schedule(hold);
                    match.Schedule(move);
                    resumed?.Schedule(hold);
                    resumed?.Schedule(move);
                }
            }
            var events = match.Tick();
            if (interrupt == "death" && events.OfType<EntityDestroyed>().Any(loss => loss.Entity.Value == 1))
                insideAtDeath = passagesNow.Any(passage => passage.Admitted.Any(actor => actor.Actor.Value == 1));
            if (resumed is not null)
                resumed.Tick();
            else if (opposing && tick == 110)
                resumed = GameSimulation.Restore(world, setup, new CorridorNavigation(geometry, passages), sight, match.Capture());
            for (var i = 0; i < actors.Length; i++)
            {
                var living = match.World.TryGetUnitPosition(actors[i].Id, out var point);
                if (resumed is not null && (resumed.World.TryGetUnitPosition(actors[i].Id, out var restored) != living
                    || living && point != restored))
                    throw new InvalidOperationException("Restored congestion did not replay the same movement.");
                positions[i] = living ? new Vector2(point.X, point.Z) : null;
                if (positions[i] is { } position)
                    for (var j = 0; j < i; j++)
                        if (positions[j] is { } other)
                            minSeparation = MathF.Min(minSeparation, position.DistanceTo(other));
            }
        }
        var metrics = match.MovementMetrics;
        return new Godot.Collections.Dictionary
        {
            ["width"] = halfWidth * 2, ["actor_kind"] = trucks ? "Truck" : "Infantry",
            ["completed"] = metrics.Completed, ["ticks"] = match.World.Tick,
            ["minimum_separation"] = minSeparation, ["paths"] = metrics.Paths,
            ["replans"] = metrics.Replans, ["congestion"] = metrics.Congestion,
            ["restored"] = resumed is not null,
            ["passage_wait_ticks"] = match.PassageMetrics.WaitActorTicks, ["switches"] = match.PassageMetrics.Switches,
            ["admissions"] = match.PassageMetrics.Admissions,
            ["ordered_stop"] = halted.HasValue && positions[halted.Value.Value - 1] is { } stopped
                && MathF.Abs(stopped.X) > 5 && MathF.Abs(stopped.Y) > 1.25f,
            ["new_endpoint"] = positions[replacement.Value - 1] == new Vector2(replacementPoint.X, replacementPoint.Z),
            ["death_in_passage"] = insideAtDeath,
            ["stuck"] = match.Capture().Movement!.Traveling.Count(actor => actor.BlockedTicks >= 12),
            ["max_consecutive_blocked_ticks"] = match.Capture().Movement!.Traveling
                .Select(actor => actor.BlockedTicks).DefaultIfEmpty().Max()
        };
    }

    public Godot.Collections.Dictionary ExercisePassageDeliveries()
    {
        const float halfWidth = 2.4f;
        var floor = new Rect2(-64, -23, 128, 46);
        Rect2[] holes = [new(-5, -23, 10, 23 - halfWidth), new(-5, halfWidth, 10, 23 - halfWidth)];
        var geometry = new ConstructionRoutes(floor, holes);
        var passages = ConstructionRoutes.FindPassages(holes);
        var layout = new ConstructionLayout(new(new(-64, -23), new(64, 23)),
            ImmutableDictionary<PlayerId, ConstructionBounds>.Empty, []);
        var units = new Unit[]
        {
            new(new(1), LocalPlayer, new(-18, -4), UnitKind.SupplyTruck, 350),
            new(new(2), LocalPlayer, new(-23, -4), UnitKind.SupplyTruck, 350),
            new(new(3), Opponent, new(18, 4), UnitKind.SupplyTruck, 350),
            new(new(4), Opponent, new(23, 4), UnitKind.SupplyTruck, 350)
        };
        var world = new WorldEntities([
            .. units,
            new Building(new(5), LocalPlayer, new(48, 6), BuildingKind.SupplyCenter, 900),
            new Building(new(6), Opponent, new(-48, -6), BuildingKind.SupplyCenter, 900)
        ], construction: layout, resources: [new("left", new(-27, 0), 300, 4), new("right", new(27, 0), 300, 4)]);
        var content = ContentLoader.LoadEconomic();
        var config = LegacyContentAdapter.ToGameConfiguration(content, MovementContentLoader.Load(content), EconomicContentLoader.Load(content));
        var match = new GameSimulation(world, config, new CorridorNavigation(geometry, passages), new CorridorSight());
        foreach (var unit in units)
        {
            var blue = unit.Owner == LocalPlayer;
            match.Schedule(new LogisticsOrder(unit.Owner!.Value, 1, unit.Id.Value, unit.Id,
                blue ? "left" : "right", new EntityId(blue ? 5 : 6)));
        }

        GameSimulation? restored = null;
        var minDistance = float.PositiveInfinity;
        var delivered = new Dictionary<PlayerId, int>();
        var arrived = new HashSet<EntityId>();
        for (var tick = 1; tick <= 2200; tick++)
        {
            var events = match.Tick();
            foreach (var transaction in events.OfType<ResourceTransaction>().Where(item => item.Operation == "delivery"))
            {
                arrived.Add(transaction.Truck);
                delivered[transaction.Player] = delivered.GetValueOrDefault(transaction.Player) + transaction.Amount;
            }
            if (restored is not null)
            {
                var replay = restored.Tick();
                if (!events.OfType<ResourceTransaction>().SequenceEqual(replay.OfType<ResourceTransaction>()))
                    throw new InvalidOperationException("Reload changed logistics transactions.");
            }
            else if (match.PassageMetrics.WaitActorTicks > 0)
            {
                var path = ProjectSettings.GlobalizePath("user://passage-test.json");
                var file = new IronDominion.Infrastructure.Persistence.MatchSaveFile(path, "test-passage", config);
                file.Write(match.Capture());
                restored = GameSimulation.Restore(world, config, new CorridorNavigation(geometry, passages), new CorridorSight(),
                    file.Read<SimulationCheckpoint>());
                System.IO.File.Delete(path);
            }
            for (var i = 0; i < units.Length; i++)
            {
                match.World.TryGetUnitPosition(units[i].Id, out var a);
                if (restored is not null && (!restored.World.TryGetUnitPosition(units[i].Id, out var replay) || a != replay))
                    throw new InvalidOperationException("Reload changed a truck route.");
                for (var j = 0; j < i; j++)
                {
                    match.World.TryGetUnitPosition(units[j].Id, out var b);
                    minDistance = MathF.Min(minDistance, new Vector2(a.X, a.Z).DistanceTo(new(b.X, b.Z)));
                }
            }
            if (delivered.Values.Sum() >= 600)
                break;
        }

        var logistics = match.Capture().Logistics!;
        var unspent = logistics.Nodes.Sum(node => node.Available + node.Reserved) + logistics.Trucks.Sum(truck => truck.Cargo);
        return new Godot.Collections.Dictionary
        {
            ["ticks"] = match.World.Tick, ["delivered_blue"] = delivered.GetValueOrDefault(LocalPlayer),
            ["delivered_orange"] = delivered.GetValueOrDefault(Opponent), ["delivery_actors"] = arrived.Count,
            ["lost"] = logistics.Ledgers.Sum(ledger => ledger.Lost), ["remaining"] = unspent,
            ["paths"] = match.MovementMetrics.Paths, ["replans"] = match.MovementMetrics.Replans,
            ["minimum_separation"] = minDistance, ["restored"] = restored is not null,
            ["passage_wait_ticks"] = match.PassageMetrics.WaitActorTicks, ["switches"] = match.PassageMetrics.Switches
        };
    }

    public Godot.Collections.Dictionary ExerciseFiringPosition()
    {
        var floor = new Rect2(-32, -24, 64, 48);
        var geometry = new ConstructionRoutes(floor, [new Rect2(-2, -6, 4, 12)]);
        var layout = new ConstructionLayout(new(new(-32, -24), new(32, 24)),
            ImmutableDictionary<PlayerId, ConstructionBounds>.Empty, []);
        var content = ContentLoader.LoadAdvanced();
        var config = LegacyContentAdapter.ToGameConfiguration(content, MovementContentLoader.Load(content));
        var sight = new WallSight(geometry);
        var world = new WorldEntities([
            new Unit(new(1), LocalPlayer, new(-12, 0), UnitKind.InfantrySquad, 400),
            new Unit(new(2), LocalPlayer, new(12, 5), UnitKind.ReconHelicopter, 250),
            new Building(new(3), Opponent, new(8, 0), BuildingKind.Headquarters, 1500)
        ], construction: layout);
        var match = new GameSimulation(world, config, new CorridorNavigation(geometry, []), sight);
        match.Schedule(new AttackCommand(LocalPlayer, 1, 1, [new EntityId(1)], new EntityId(3)));
        var rejection = "";
        for (var i = 0; i < 360; i++)
        {
            var events = match.Tick();
            rejection = events.OfType<CommandProcessed>().FirstOrDefault()?.Result.RejectionCode ?? rejection;
            if (events.OfType<WeaponFired>().FirstOrDefault(attack => attack.Attacker.Value == 1) is { } shot)
                return new Godot.Collections.Dictionary
                {
                    ["shot"] = true, ["tick"] = match.World.Tick, ["clear_los"] = sight.HasLineOfSight(shot.Origin, shot.Aim, shot.Target),
                    ["paths"] = match.AttackApproachMetrics.Paths, ["recovered"] = match.AttackApproachMetrics.Recovered
                };
        }
        return new Godot.Collections.Dictionary { ["shot"] = false, ["rejection"] = rejection };
    }

    private sealed class WallSight(ConstructionRoutes geometry) : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => geometry.CanTraverse(origin, target);
    }

    private sealed class CorridorNavigation(ConstructionRoutes geometry, IReadOnlyList<PassageGeometry> passages)
        : ILocalMovementNavigation, IPassageNavigation
    {
        public IReadOnlyList<PassageGeometry> Passages => passages;
        public bool CanTraverse(SimVector from, SimVector to) => geometry.CanTraverse(from, to);
        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int movementMask) =>
            geometry.Find(start, destination);
    }

    private sealed class SingleTargetSight : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => targetId.Value == 1;
    }

    private sealed class CorridorSight : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => true;
    }
}
#endif
