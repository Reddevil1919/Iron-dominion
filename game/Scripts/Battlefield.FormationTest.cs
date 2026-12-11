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

    private static Godot.Collections.Dictionary RunCorridor(bool opposing, float halfWidth, bool trucks)
    {
        var floor = new Rect2(-70, -20, 140, 40);
        var geometry = new ConstructionRoutes(floor,
            [new Rect2(-5, -20, 10, 20 - halfWidth), new Rect2(-5, halfWidth, 10, 20 - halfWidth)]);
        var navigation = new CorridorNavigation(geometry);
        var bounds = new ConstructionBounds(new(-70, -20), new(70, 20));
        var actors = Enumerable.Range(1, 20).Select(index =>
        {
            var right = opposing && index > 10;
            var row = right ? index - 11 : index - 1;
            var point = new SimVector((right ? 1 : -1) * (10 + row * (trucks ? 4.2f : 2.12f)), right ? -0.6f : 0.6f);
            return new Unit(new(index), LocalPlayer, point, trucks ? UnitKind.SupplyTruck : UnitKind.InfantrySquad,
                trucks ? 350 : 400);
        }).ToArray();
        var layout = new ConstructionLayout(bounds, ImmutableDictionary<PlayerId, ConstructionBounds>.Empty, []);
        var world = new WorldEntities(actors, construction: layout);
        var content = trucks ? ContentLoader.LoadEconomic() : ContentLoader.LoadAdvanced();
        var setup = LegacyContentAdapter.ToGameConfiguration(content, MovementContentLoader.Load(content),
            trucks ? EconomicContentLoader.Load(content) : null);
        var match = new GameSimulation(world, setup, navigation, new CorridorSight());
        var group = actors.Where(actor => actor.Position.X < 0).Select(actor => actor.Id).ToArray();
        match.Schedule(new MoveCommand(LocalPlayer, 1, 1, group, new(25, 0), formation: FormationKind.Box));
        if (opposing)
            match.Schedule(new MoveCommand(LocalPlayer, 1, 2, actors.Skip(10).Select(actor => actor.Id).ToArray(),
                new(-25, 0), formation: FormationKind.Box));

        GameSimulation? resumed = null;
        var minSeparation = float.PositiveInfinity;
        var positions = new Vector2[actors.Length];
        for (var tick = 1; tick <= 1400 && match.MovementMetrics.Completed < actors.Length; tick++)
        {
            match.Tick();
            if (resumed is not null)
                resumed.Tick();
            else if (opposing && match.MovementMetrics.Replans > 0)
                resumed = GameSimulation.Restore(world, setup, new CorridorNavigation(geometry), new CorridorSight(), match.Capture());
            for (var i = 0; i < actors.Length; i++)
            {
                if (!match.World.TryGetUnitPosition(actors[i].Id, out var point))
                    throw new InvalidOperationException("A corridor participant disappeared.");
                if (resumed is not null && (!resumed.World.TryGetUnitPosition(actors[i].Id, out var restored) || point != restored))
                    throw new InvalidOperationException("Restored congestion did not replay the same movement.");
                positions[i] = new Vector2(point.X, point.Z);
                for (var j = 0; j < i; j++)
                    minSeparation = MathF.Min(minSeparation, positions[i].DistanceTo(positions[j]));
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
            ["stuck"] = match.Capture().Movement!.Traveling.Count(actor => actor.BlockedTicks >= 12),
            ["max_consecutive_blocked_ticks"] = match.Capture().Movement!.Traveling
                .Select(actor => actor.BlockedTicks).DefaultIfEmpty().Max()
        };
    }

    private sealed class CorridorNavigation(ConstructionRoutes geometry) : ILocalMovementNavigation
    {
        public bool CanTraverse(SimVector from, SimVector to) => geometry.CanTraverse(from, to);
        public IReadOnlyList<SimVector> FindPath(SimVector start, SimVector destination, int movementMask) =>
            geometry.Find(start, destination);
    }

    private sealed class CorridorSight : ILineOfSightService
    {
        public bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId) => true;
    }
}
#endif
