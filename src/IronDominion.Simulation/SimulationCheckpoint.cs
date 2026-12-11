using System.Collections.Immutable;
using IronDominion.Domain;
using System.Text.Json.Serialization;

namespace IronDominion.Simulation;

public sealed record SimulationCheckpoint(long Tick, MatchResult Result,
    ImmutableArray<UnitCheckpoint> Units, ImmutableArray<BuildingCheckpoint> Buildings,
    ImmutableArray<SectorState> Sectors, ImmutableArray<PlayerCheckpoint> Players,
    ImmutableArray<CommandCheckpoint> Pending, ImmutableArray<CommandSequence> UsedSequences,
    ImmutableArray<ConstructionSite>? ConstructionSites = null,
    ImmutableArray<WorkshopResearchState>? WorkshopResearch = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CombatCheckpoint? Combat = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FormationCheckpoint? Movement = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] LogisticsCheckpoint? Logistics = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ImmutableArray<AttackRecovery>? AttackRecovery = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ImmutableArray<PendingRally>? PendingRallies = null);

public readonly record struct UnitCheckpoint(EntityId Id, PlayerId Owner, UnitKind Kind,
    SimVector SpawnPosition, int StartingHitPoints, int HitPoints, SimVector? Position, RouteCheckpoint? Route,
    EntityId? FocusedTarget, long? NextShot, long? SuppressedThrough = null, EntityId? RepairTarget = null,
    long? LaunchTick = null)
{
    public Unit CreateUnit() => new(Id, Owner, SpawnPosition, Kind, StartingHitPoints, LaunchTick);
}

public readonly record struct RouteCheckpoint(bool AttackMove, ImmutableArray<SimVector> Waypoints);
public readonly record struct BuildingCheckpoint(EntityId Id, int HitPoints, ImmutableArray<TrainingOrder> Queue,
    BuildingPlacement? Placement = null, long? LastTankSpawnTick = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SimVector? Rally = null);
public readonly record struct PlayerCheckpoint(PlayerId Id, int Credits, long IncomeRemainder,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PassiveIncomeCheckpoint? Passive = null);
public readonly record struct PassiveIncomeCheckpoint(long Headquarters, long Sectors, long HeadquartersRemainder, long SectorRemainder);
public readonly record struct CommandSequence(PlayerId Player, long Sequence);

public enum SavedOrderKind
{
    Move = 0,
    AttackMove = 1,
    HoldPosition = 2,
    Attack = 3,
    Train = 4,
    Build = 5,
    Repair = 6,
    ResearchWorkshop = 7, Logistics = 8, StopLogistics = 9, AssignBuilder = 10, CancelSite = 11, CancelTraining = 12, SetRally = 13, ClearRally = 14
}

public readonly record struct CommandCheckpoint(PlayerId Player, long Tick, long Sequence, SavedOrderKind Kind,
    ImmutableArray<EntityId> Units, SimVector Destination, EntityId Target, UnitKind TrainingKind,
    BuildingKind BuildingKind = default, int QuarterTurns = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FormationKind? Formation = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Resource = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] long QueueOrderId = 0)
{
    internal static CommandCheckpoint Capture(GameCommand command)
    {
        var order = new CommandCheckpoint(command.Player, command.ExecuteAtTick, command.Sequence, default,
            [], default, default, default);
        return command switch
        {
            MoveCommand move => order with
            {
                Kind = move.AttackMove ? SavedOrderKind.AttackMove : SavedOrderKind.Move,
                Units = move.Units,
                Destination = move.Destination, Formation = move.Formation
            },
            HoldPositionCommand hold => order with { Kind = SavedOrderKind.HoldPosition, Units = hold.Units },
            AttackCommand attack => order with { Kind = SavedOrderKind.Attack, Units = attack.Units, Target = attack.Target },
            BuildCommand build => order with
            {
                Kind = SavedOrderKind.Build, Target = build.Headquarters, Destination = build.Position,
                BuildingKind = build.Kind, QuarterTurns = build.QuarterTurns
            },
            RepairCommand repair => order with { Kind = SavedOrderKind.Repair, Units = repair.Units, Target = repair.Target },
            ResearchWorkshopCommand research => order with { Kind = SavedOrderKind.ResearchWorkshop, Target = research.Center },
            LogisticsOrder logistics => order with { Kind = logistics.Stop ? SavedOrderKind.StopLogistics : SavedOrderKind.Logistics,
                Units = [logistics.Truck], Resource = logistics.Source, Target = logistics.Depot ?? default },
            SiteOrder site => order with { Kind = site.Cancel ? SavedOrderKind.CancelSite : SavedOrderKind.AssignBuilder,
                Destination = site.Position, Target = site.Builder ?? default },
            CancelTrainingCommand cancel => order with { Kind = SavedOrderKind.CancelTraining,
                Target = cancel.Producer, QueueOrderId = cancel.OrderId },
            SetRallyPointCommand rally => order with { Kind = rally.Clear ? SavedOrderKind.ClearRally : SavedOrderKind.SetRally,
                Target = rally.Producer, Destination = rally.Destination },
            TrainUnitCommand train => order with
            {
                Kind = SavedOrderKind.Train, Target = train.Producer, TrainingKind = train.Kind
            },
            _ => throw new InvalidOperationException("This order cannot be saved.")
        };
    }

    internal GameCommand Restore() => Kind switch
    {
        SavedOrderKind.Move or SavedOrderKind.AttackMove => new MoveCommand(Player, Tick, Sequence, Units,
            Destination, attackMove: Kind == SavedOrderKind.AttackMove, formation: Formation),
        SavedOrderKind.HoldPosition => new HoldPositionCommand(Player, Tick, Sequence, Units),
        SavedOrderKind.Attack => new AttackCommand(Player, Tick, Sequence, Units, Target),
        SavedOrderKind.Build => new BuildCommand(Player, Tick, Sequence, Target, BuildingKind, Destination, QuarterTurns),
        SavedOrderKind.Repair => new RepairCommand(Player, Tick, Sequence, Units, Target),
        SavedOrderKind.ResearchWorkshop => new ResearchWorkshopCommand(Player, Tick, Sequence, Target),
        SavedOrderKind.Logistics or SavedOrderKind.StopLogistics when Units.Length == 1 =>
            new LogisticsOrder(Player, Tick, Sequence, Units[0], Resource, Target.Value > 0 ? Target : null, Kind == SavedOrderKind.StopLogistics),
        SavedOrderKind.AssignBuilder or SavedOrderKind.CancelSite =>
            new SiteOrder(Player, Tick, Sequence, Destination, Target.Value > 0 ? Target : null, Kind == SavedOrderKind.CancelSite),
        SavedOrderKind.CancelTraining => new CancelTrainingCommand(Player, Tick, Sequence, Target, QueueOrderId),
        SavedOrderKind.SetRally or SavedOrderKind.ClearRally => new SetRallyPointCommand(Player, Tick, Sequence,
            Target, Destination, Kind == SavedOrderKind.ClearRally),
        SavedOrderKind.Train => new TrainUnitCommand(Player, Tick, Sequence, Target, TrainingKind),
        _ => throw new InvalidDataException("Unknown saved order type.")
    };
}
