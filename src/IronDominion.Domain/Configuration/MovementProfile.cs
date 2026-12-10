using System.Collections.Frozen;
using System.Collections.Immutable;

namespace IronDominion.Domain;

public enum FormationKind { Line, Column, Wedge, Box, Spread }
public enum MovementRole { Vanguard, Line, Support }

public sealed record MovementProfile(float Radius, MovementRole Role);
public sealed record FormationDefinition(FormationKind Kind, float Spacing);
public sealed record FormationRules(string Fingerprint, int PathBudget, FrozenDictionary<UnitKind, MovementProfile> Units,
    FrozenDictionary<FormationKind, FormationDefinition> Formations);

public enum MoveActorStatus { Accepted, Rejected, Deferred }
public sealed record MoveActorResult(EntityId Actor, MoveActorStatus Status, SimVector Destination, string? Reason = null);
public sealed record FormationPlan(SimVector Center, SimVector Forward, FormationKind Kind,
    ImmutableArray<MoveActorResult> Actors);
public sealed record FormationResolved(long Tick, PlayerId Player, long Sequence, MoveActorResult Result) : IGameEvent;

// Optional cheap geometry query for authoritative local stepping. The path adapter still supplies routes.
public interface ILocalMovementNavigation : INavigationService
{
    bool CanTraverse(SimVector from, SimVector to);
}
