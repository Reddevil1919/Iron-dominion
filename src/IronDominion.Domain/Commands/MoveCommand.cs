using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace IronDominion.Domain;

public sealed record MoveCommand : GameCommand
{
    public MoveCommand(PlayerId player, long executeAtTick, long sequence,
        IReadOnlyList<EntityId> units, SimVector destination, bool attackMove = false, FormationKind? formation = null)
        : base(player, executeAtTick, sequence)
    {
        Units = units.ToImmutableArray();
        Destination = destination;
        AttackMove = attackMove;
        Formation = formation;
    }

    public ImmutableArray<EntityId> Units { get; }
    public SimVector Destination { get; }
    public bool AttackMove { get; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public FormationKind? Formation { get; }
}
