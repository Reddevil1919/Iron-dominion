namespace IronDominion.Domain;

public sealed record WorkshopResearchInterrupted(long Tick, PlayerId Player) : IGameEvent;
