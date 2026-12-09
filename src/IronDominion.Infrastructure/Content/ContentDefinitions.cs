using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Infrastructure.Content;

internal sealed record ContentDocument(int SchemaVersion, MatchRules Rules,
    ImmutableArray<UnitContent> Units, ImmutableArray<BuildingContent> Buildings,
    ImmutableArray<FactionContent> Factions, ImmutableArray<WeaponContent> Weapons,
    ImmutableArray<TechnologyContent> Technologies);

public sealed record MatchRules(int TickRate, int StartingCredits, int HeadquartersIncomePerSecond,
    int SectorIncomePerSecond, int CaptureSeconds, float CaptureRadiusMeters, decimal InfantryCoverMultiplier,
    SuppressionRules? Suppression = null);

public sealed record UnitContent(string Id, int MaxHp, int Cost, int BuildTicks, float SpeedMetersPerSecond,
    string? WeaponId, float? VisionRangeMeters = null);

public sealed record BuildingContent(string Id, int MaxHp, ConstructionDefinition Construction);

public sealed record FactionContent(string Id, ImmutableArray<string> UnitIds, ImmutableArray<string> BuildingIds,
    ImmutableArray<string> TechnologyIds);

public sealed record WeaponContent(string Id, float AttackRangeMeters, int DamagePerShot, int CooldownTicks);

public sealed record TechnologyContent(string Id, string ProducerId, int Cost, int DurationTicks,
    ImmutableArray<string> PrerequisiteIds, int? RepairBonusPerPulse = null);
