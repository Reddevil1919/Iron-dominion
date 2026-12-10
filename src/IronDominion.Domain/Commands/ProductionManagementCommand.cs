namespace IronDominion.Domain;

public sealed record CancelTrainingCommand(PlayerId Player, long ExecuteAtTick, long Sequence,
    EntityId Producer, long OrderId) : GameCommand(Player, ExecuteAtTick, Sequence);

public sealed record SetRallyPointCommand(PlayerId Player, long ExecuteAtTick, long Sequence,
    EntityId Producer, SimVector Destination, bool Clear = false) : GameCommand(Player, ExecuteAtTick, Sequence);

public sealed record RallyDispatchFailed(long Tick, PlayerId Player, EntityId Producer, EntityId Unit) : IGameEvent;
