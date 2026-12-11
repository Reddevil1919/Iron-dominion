using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class UnitProduction(
    WorldEntities world,
    GameConfiguration configuration,
    INavigationService navigation,
    UnitMovement movement,
    UnitCombat combat,
    PlayerEconomy economy)
{
    private const int GroundMask = 1;
    private static readonly CommandResult Accepted = new(true, null);

    private readonly Dictionary<UnitKind, UnitDefinition> _definitions =
        configuration.Units.ToDictionary(unit => unit.Kind);

    public ImmutableDictionary<EntityId, ImmutableList<TrainingOrder>> Queues { get; private set; } =
        ImmutableDictionary<EntityId, ImmutableList<TrainingOrder>>.Empty;

    public ImmutableDictionary<EntityId, long> FactorySpawnTicks { get; private set; } =
        ImmutableDictionary<EntityId, long>.Empty;

    public ImmutableDictionary<EntityId, SimVector> Rallies { get; private set; } =
        ImmutableDictionary<EntityId, SimVector>.Empty;

    public void Restore(ImmutableArray<BuildingCheckpoint> buildings)
    {
        Queues = buildings.Where(building => !building.Queue.IsEmpty)
            .ToImmutableDictionary(building => building.Id, building => building.Queue.Select((order, index) =>
                configuration.Economic is not null && order.Id == 0 ? order with { Id = -1L - index } : order).ToImmutableList());
        Rallies = buildings.Where(building => building.Rally.HasValue)
            .ToImmutableDictionary(building => building.Id, building => building.Rally!.Value);
        FactorySpawnTicks = buildings.Where(building => building.LastTankSpawnTick.HasValue)
            .ToImmutableDictionary(building => building.Id, building => building.LastTankSpawnTick!.Value);
    }

    public CommandResult Enqueue(TrainUnitCommand command)
    {
        var producer = (Building)world.Find(command.Producer)!;
        if (!producer.ProductionExit.HasValue || !configuration.CanTrain(producer, command.Kind)
            || !_definitions.TryGetValue(command.Kind, out var definition))
            return new(false, "invalid_production_type");

        var queue = Queues.GetValueOrDefault(producer.Id, ImmutableList<TrainingOrder>.Empty);
        if (configuration.Economic is not null && queue.Count >= ProductionRules.ManagedQueueCapacity)
            return new(false, "production_queue_full");
        if (!economy.TrySpend(command.Player, definition.Cost))
            return new(false, "insufficient_credits");

        Queues = Queues.SetItem(producer.Id, queue.Add(new TrainingOrder(command.Kind, definition.BuildTicks,
            Id: configuration.Economic is null ? 0 : command.Sequence)));
        return Accepted;
    }

    public CommandResult Cancel(CancelTrainingCommand command)
    {
        if (!OwnsProducer(command.Player, command.Producer))
            return new(false, "invalid_managed_producer");
        if (!Queues.TryGetValue(command.Producer, out var queue) || command.OrderId == 0)
            return new(false, "unknown_training_order");
        var index = queue.FindIndex(order => order.Id == command.OrderId);
        if (index < 0)
            return new(false, "unknown_training_order");

        var cost = _definitions[queue[index].Kind].Cost;
        if (!economy.TryCredit(command.Player, index == 0 ? cost / 2 : cost))
            return new(false, "refund_overflow");
        Queues = queue.Count == 1 ? Queues.Remove(command.Producer)
            : Queues.SetItem(command.Producer, queue.RemoveAt(index));
        return Accepted;
    }

    public CommandResult SetRally(SetRallyPointCommand command)
    {
        if (!OwnsProducer(command.Player, command.Producer))
            return new(false, "invalid_managed_producer");
        if (command.Clear)
        {
            Rallies = Rallies.Remove(command.Producer);
            movement.CancelRalliesFrom(command.Producer);
            return Accepted;
        }
        if (world.Construction?.Bounds.Contains(command.Destination) != true)
            return new(false, "invalid_rally_destination");
        var producer = (Building)world.Find(command.Producer)!;
        if (ProductionRules.IsInsideExit(producer.ProductionExit!.Value, command.Destination)
            || producer.Kind != BuildingKind.Airport
            && movement.FindRoute(command.Destination, command.Destination) is null)
            return new(false, "invalid_rally_destination");
        Rallies = Rallies.SetItem(command.Producer, command.Destination);
        return Accepted;
    }

    private bool OwnsProducer(PlayerId player, EntityId id) =>
        configuration.Economic is not null && world.Find(id) is Building producer
        && producer.Owner == player && combat.Health.GetValueOrDefault(id) > 0
        && producer.ProductionExit.HasValue && _definitions.Keys.Any(kind => configuration.CanTrain(producer, kind));

    public void Advance(long tick, List<IGameEvent> events, PowerSystem? power = null)
    {
        foreach (var loss in events.OfType<EntityDestroyed>())
        {
            FactorySpawnTicks = FactorySpawnTicks.Remove(loss.Entity);
            Rallies = Rallies.Remove(loss.Entity);
            movement.CancelRalliesFrom(loss.Entity);
        }

        movement.AdvanceRallies(tick, events);
        foreach (var id in Queues.Keys.OrderBy(id => id.Value).ToArray())
        {
            var producer = (Building)world.Find(id)!;
            var queue = Queues[id];

            if (combat.Health[producer.Id] == 0)
            {
                Queues = Queues.Remove(producer.Id);
                continue;
            }

            var order = queue[0];
            if (order.RemainingTicks > 0)
            {
                var progress = order.HalfProgress + (order.Kind == UnitKind.ConstructionBulldozer ? 2
                    : power?.Work(producer.Owner!.Value) ?? 2);
                order = order with { RemainingTicks = order.RemainingTicks - progress / 2,
                    HalfProgress = order.RemainingTicks == 1 && progress >= 2 ? 0 : progress % 2 };
                queue = queue.SetItem(0, order);
                Queues = Queues.SetItem(producer.Id, queue);
            }

            var exit = producer.ProductionExit!.Value;
            if (order.RemainingTicks > 0 || !ExitIsFree(exit, order.Kind))
                continue;

            var definition = _definitions[order.Kind];
            var unit = world.SpawnUnit(producer.Owner!.Value, exit, order.Kind, definition.MaxHp,
                order.Kind.IsAirborne() ? tick : null);
            movement.Register(unit);
            combat.Register(unit);
            events.Add(new UnitSpawned(tick, unit));
            if (Rallies.TryGetValue(producer.Id, out var rally))
                movement.DispatchRally(unit, producer, exit, rally, tick);
            if (producer.Kind == BuildingKind.TankFactory)
                FactorySpawnTicks = FactorySpawnTicks.SetItem(producer.Id, tick);
            Queues = queue.Count == 1
                ? Queues.Remove(producer.Id)
                : Queues.SetItem(producer.Id, queue.RemoveAt(0));
        }
    }

    private bool ExitIsFree(SimVector exit, UnitKind kind)
    {
        var airborne = kind.IsAirborne();
        foreach (var (id, position) in movement.Positions)
        {
            if (world.Find(id) is Unit unit && unit.Kind.IsAirborne() != airborne)
                continue;
            if (combat.Health[id] > 0 && ProductionRules.IsInsideExit(exit, position))
                return false;
        }

        return airborne ? world.Construction?.Bounds.Contains(exit) == true
            : navigation.FindPath(exit, exit, GroundMask).Count > 0;
    }
}
