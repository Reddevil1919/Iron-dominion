using System.Collections.Immutable;
using IronDominion.Domain;
using IronDominion.Simulation;

namespace IronDominion.Application;

public sealed class CommandScheduler
{
    private readonly GameSimulation _simulation;
    private readonly Dictionary<PlayerId, long> _lastSequences = new();

    internal CommandScheduler(GameSimulation simulation)
    {
        _simulation = simulation;
    }

    internal bool CanGroundMove(PlayerId player, EntityId unit, SimVector destination) =>
        _simulation.CanGroundMove(player, unit, destination);

    internal bool IsGroundExitWalkable(SimVector exit) => _simulation.IsGroundExitWalkable(exit);

    internal bool CanBuild(PlayerId player, EntityId headquarters, BuildingKind kind, SimVector position, int turns) =>
        _simulation.CheckBuild(new BuildCommand(player, _simulation.World.Tick + 1, 1, headquarters, kind, position, turns)).Accepted;

    public PlayerCommands ForPlayer(PlayerId player) => new(this, player);

    public MoveCommand ScheduleMove(PlayerId player, IReadOnlyList<EntityId> units, SimVector destination,
        long? executeAtTick = null, FormationKind? formation = null)
    {
        return Schedule(player, executeAtTick, (tick, sequence) => new MoveCommand(player, tick, sequence, units, destination, formation: formation));
    }

    public MoveCommand ScheduleAttackMove(PlayerId player, IReadOnlyList<EntityId> units, SimVector destination,
        long? executeAtTick = null, FormationKind? formation = null)
    {
        return Schedule(player, executeAtTick,
            (tick, sequence) => new MoveCommand(player, tick, sequence, units, destination, attackMove: true, formation: formation));
    }

    public HoldPositionCommand ScheduleHoldPosition(PlayerId player, IReadOnlyList<EntityId> units,
        long? executeAtTick = null)
    {
        return Schedule(player, executeAtTick, (tick, sequence) => new HoldPositionCommand(player, tick, sequence, units));
    }

    public AttackCommand ScheduleAttack(PlayerId player, IReadOnlyList<EntityId> units, EntityId target,
        long? executeAtTick = null)
    {
        return Schedule(player, executeAtTick, (tick, sequence) => new AttackCommand(player, tick, sequence, units, target));
    }

    public LogisticsOrder ScheduleLogistics(PlayerId player, EntityId truck, string? source = null, EntityId? depot = null, bool stop = false, long? executeAtTick = null) =>
        Schedule(player, executeAtTick, (tick, sequence) => new LogisticsOrder(player, tick, sequence, truck, source, depot, stop));

    public SiteOrder ScheduleSite(PlayerId player, SimVector position, EntityId? builder = null, bool cancel = false) =>
        Schedule(player, null, (tick, sequence) => new SiteOrder(player, tick, sequence, position, builder, cancel));

    public CancelTrainingCommand ScheduleTrainingCancellation(PlayerId player, EntityId producer, long orderId) =>
        Schedule(player, null, (tick, sequence) => new CancelTrainingCommand(player, tick, sequence, producer, orderId));

    public SetRallyPointCommand ScheduleRally(PlayerId player, EntityId producer, SimVector destination, bool clear = false) =>
        Schedule(player, null, (tick, sequence) => new SetRallyPointCommand(player, tick, sequence, producer, destination, clear));

    public TrainUnitCommand ScheduleTraining(PlayerId player, EntityId producer, UnitKind kind,
        long? executeAtTick = null)
    {
        return Schedule(player, executeAtTick, (tick, sequence) => new TrainUnitCommand(player, tick, sequence, producer, kind));
    }

    public BuildCommand ScheduleBuild(PlayerId player, EntityId headquarters, BuildingKind kind, SimVector position,
        int quarterTurns = 0, long? executeAtTick = null) =>
        Schedule(player, executeAtTick, (tick, sequence) =>
            new BuildCommand(player, tick, sequence, headquarters, kind, position, quarterTurns));
    public RepairCommand ScheduleRepair(PlayerId player, IReadOnlyList<EntityId> engineers, EntityId target,
        long? executeAtTick = null) =>
        Schedule(player, executeAtTick, (tick, sequence) => new RepairCommand(player, tick, sequence, engineers, target));

    public ResearchWorkshopCommand ScheduleWorkshopResearch(PlayerId player, EntityId center,
        long? executeAtTick = null) =>
        Schedule(player, executeAtTick, (tick, sequence) => new ResearchWorkshopCommand(player, tick, sequence, center));

    internal ImmutableArray<CommandSequence> Capture() => _lastSequences.OrderBy(item => item.Key.Value)
        .Select(item => new CommandSequence(item.Key, item.Value)).ToImmutableArray();

    internal void Restore(ImmutableArray<CommandSequence> sequences)
    {
        if (sequences.IsDefault)
            throw new InvalidDataException("The saved scheduler is missing.");
        foreach (var sequence in sequences)
        {
            if (sequence.Player.Value <= 0 || sequence.Sequence is <= 0 or long.MaxValue
                || !_lastSequences.TryAdd(sequence.Player, sequence.Sequence))
                throw new InvalidDataException("Invalid saved scheduler sequence.");
        }
    }

    private TCommand Schedule<TCommand>(PlayerId player, long? executeAtTick, Func<long, long, TCommand> createCommand)
        where TCommand : GameCommand
    {
        var sequence = checked(_lastSequences.GetValueOrDefault(player) + 1);
        var tick = executeAtTick ?? checked(_simulation.World.Tick + 1);
        var command = createCommand(tick, sequence);

        _simulation.Schedule(command);
        _lastSequences[player] = sequence;
        return command;
    }
}
