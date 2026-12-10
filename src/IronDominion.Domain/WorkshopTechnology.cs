namespace IronDominion.Domain;

public static class WorkshopTechnology
{
    public const int Cost = 200;
    public const int DurationTicks = 15 * GameConfiguration.FixedTickRate;
    public const int RepairBonusPerPulse = 1;
    public const int BaseRepairPerPulse = 6;

    public static WorkshopRules LegacyRules { get; } = new(Cost, DurationTicks, RepairBonusPerPulse);
}

public sealed record WorkshopRules
{
    public WorkshopRules(int cost, int durationTicks, int repairBonusPerPulse)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cost);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(durationTicks);
        ArgumentOutOfRangeException.ThrowIfNegative(repairBonusPerPulse);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(repairBonusPerPulse, int.MaxValue - WorkshopTechnology.BaseRepairPerPulse);
        Cost = cost;
        DurationTicks = durationTicks;
        RepairBonusPerPulse = repairBonusPerPulse;
    }

    public int Cost { get; }
    public int DurationTicks { get; }
    public int RepairBonusPerPulse { get; }
}

public sealed record WorkshopResearchState(PlayerId Player, EntityId? Center, int RemainingTicks,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int HalfProgress = 0);
