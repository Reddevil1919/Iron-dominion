namespace IronDominion.Domain;

public static class WorkshopTechnology
{
    public const int Cost = 200;
    public const int DurationTicks = 15 * GameConfiguration.FixedTickRate;
    public const int RepairBonusPerPulse = 1;
}

public sealed record WorkshopResearchState(PlayerId Player, EntityId? Center, int RemainingTicks);
