using System.Collections.Frozen;
using System.Collections.Immutable;

namespace IronDominion.Domain;

[Flags]
public enum TargetDomain { Ground = 1, Air = 2 }
public enum DamageType { Rifle, Cannon, AntiTank, AntiAir, Explosive }
public enum WeaponDelivery { Instant, Delayed }
public enum ImpactPolicy { FixedPoint, TrackTarget }

public sealed record WeaponDefinition(string Id, DamageType DamageType, int Damage,
    float MinimumRange, float MaximumRange, int CooldownTicks, TargetDomain Targets,
    WeaponDelivery Delivery, int FlightTicks, ImpactPolicy ImpactPolicy, float SplashRadius, decimal EdgeMultiplier);

public sealed record ArmorDefinition(string Id, decimal Rifle, decimal Cannon, decimal AntiTank,
    decimal AntiAir, decimal Explosive)
{
    public decimal Against(DamageType type) => type switch
    {
        DamageType.Rifle => Rifle,
        DamageType.Cannon => Cannon,
        DamageType.AntiTank => AntiTank,
        DamageType.AntiAir => AntiAir,
        DamageType.Explosive => Explosive,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    public static ArmorDefinition Neutral { get; } = new("neutral", 1, 1, 1, 1, 1);
}

public sealed record UnitArmament(ArmorDefinition Armor, ImmutableArray<WeaponDefinition> Weapons,
    BuildingKind? Producer);

public sealed record CombatProfile(string Fingerprint, FrozenDictionary<UnitKind, UnitArmament> Units,
    FrozenDictionary<BuildingKind, ArmorDefinition> Buildings)
{
    public bool CanTarget(UnitKind kind, TargetDomain domain) =>
        Units[kind].Weapons.Any(weapon => (weapon.Targets & domain) != 0);

    public ArmorDefinition ArmorOf(WorldEntity actor) => actor is Unit unit
        ? Units[unit.Kind].Armor : Buildings[((Building)actor).Kind];

    public static TargetDomain DomainOf(WorldEntity actor) =>
        actor is Unit unit && unit.Kind.IsAirborne() ? TargetDomain.Air : TargetDomain.Ground;
}
