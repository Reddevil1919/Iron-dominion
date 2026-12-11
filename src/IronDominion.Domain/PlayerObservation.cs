using System.Collections.Immutable;

namespace IronDominion.Domain;

public sealed record PlayerObservation(long Tick, PlayerId Player, int Credits,
    ImmutableArray<FriendlyUnit> Units, ImmutableArray<FriendlyBuilding> Buildings,
    ImmutableArray<EnemyContact> Contacts, ImmutableArray<SectorSite> Sectors,
    ConstructionBounds? ConstructionZone = null, ImmutableArray<BuildingKind> PendingConstruction = default,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    EconomicObservation? Economy = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    ConstructionBounds? BattlefieldBounds = null);

public readonly record struct FriendlyUnit(EntityId Id, UnitKind Kind, SimVector Position, bool IsMoving,
    float Altitude = 0, float? VisionRangeMeters = null, SimVector? Destination = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    EntityId? FocusedTarget = null);
public sealed record FriendlyBuilding(EntityId Id, BuildingKind Kind, SimVector Position,
    UnitKind? Trains, SimVector? Exit, bool IsTraining, SimVector? Rally = null);
public enum EnemyContactKind { Unit, Headquarters, Barracks, Structure, Aircraft }
public sealed record EnemyContact(EntityId Id, EnemyContactKind Kind, SimVector Position,
    ImmutableArray<EntityId> Observers, string? ArmorId = null);
public readonly record struct SectorSite(EntityId Id, SimVector Position, PlayerId? Owner);
