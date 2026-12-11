namespace IronDominion.Domain;

public sealed record FiringPositionUnavailable(long Tick, PlayerId Player, EntityId Unit, EntityId Target) : IGameEvent;
