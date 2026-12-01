namespace IronDominion.Domain;

public interface ILineOfSightService
{
    bool HasLineOfSight(SimVector origin, SimVector target, EntityId targetId);

    bool HasElevatedLineOfSight(SimVector origin, SimVector target, EntityId targetId,
        float originAltitude, float targetAltitude, float? visionRangeMeters) => HasLineOfSight(origin, target, targetId);
}
