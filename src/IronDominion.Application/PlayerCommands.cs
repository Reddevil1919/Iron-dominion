using IronDominion.Domain;

namespace IronDominion.Application;

public sealed class PlayerCommands
{
    private readonly CommandScheduler _scheduler;

    internal PlayerCommands(CommandScheduler scheduler, PlayerId player)
    {
        _scheduler = scheduler;
        Player = player;
    }

    public void Collect(EntityId truck, string? source = null, EntityId? depot = null) => _scheduler.ScheduleLogistics(Player, truck, source, depot);

    public PlayerId Player { get; }

    public void Move(EntityId unit, SimVector destination) => _scheduler.ScheduleMove(Player, [unit], destination);
    public void AttackMove(IReadOnlyList<EntityId> units, SimVector destination) =>
        _scheduler.ScheduleAttackMove(Player, units, destination, formation: FormationKind.Spread);

    public void Attack(EntityId unit, EntityId target) => _scheduler.ScheduleAttack(Player, [unit], target);
    public void Train(EntityId producer, UnitKind kind) => _scheduler.ScheduleTraining(Player, producer, kind);

    public bool CanGroundMove(EntityId unit, SimVector destination) => _scheduler.CanGroundMove(Player, unit, destination);
    public bool IsGroundExitWalkable(SimVector exit) => _scheduler.IsGroundExitWalkable(exit);
    public bool CanBuild(EntityId headquarters, BuildingKind kind, SimVector position, int turns) =>
        _scheduler.CanBuild(Player, headquarters, kind, position, turns);
    public void Build(EntityId headquarters, BuildingKind kind, SimVector position, int turns) =>
        _scheduler.ScheduleBuild(Player, headquarters, kind, position, turns);
}
