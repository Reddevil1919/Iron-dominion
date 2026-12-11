using System.Collections.Immutable;

namespace IronDominion.Domain;

public interface IReadOnlyWorld
{
    long Tick { get; }
    ImmutableArray<ConstructionSite> ConstructionSites { get; }
    MatchResult Result { get; }
    float UnitAltitude(EntityId id) => 0;
    bool TryGetUnitPosition(EntityId id, out SimVector position);
    bool TryGetHitPoints(EntityId id, out int hitPoints);
    PlayerId? LivingUnitOwner(EntityId id);
    bool HasCover(EntityId id);
    bool IsSuppressed(EntityId id);
    EntityId? FocusedTarget(EntityId attacker) => null;
    EntityId? RepairingTank(EntityId engineer) => null;
    WorkshopResearchState? WorkshopResearch(PlayerId player) => null;
    int Credits(PlayerId player);
    long IncomePerSecond(PlayerId player);
    ImmutableArray<SectorState> Sectors { get; }
    IReadOnlyList<TrainingOrder> TrainingQueue(EntityId producer);
    SimVector? RallyPoint(EntityId producer) => null;
    long? LastTankSpawnTick(EntityId factory) => null;
}
