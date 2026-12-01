namespace IronDominion.Domain;

public sealed record ResearchWorkshopCommand(PlayerId Player, long ExecuteAtTick, long Sequence, EntityId Center)
    : GameCommand(Player, ExecuteAtTick, Sequence);
