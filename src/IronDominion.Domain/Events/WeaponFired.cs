namespace IronDominion.Domain;

public sealed record WeaponFired(long Tick, EntityId Attacker, EntityId Target, string WeaponId,
    DamageType DamageType, SimVector Origin, SimVector Aim, float TargetAltitude, long ImpactTick) : IGameEvent;

public sealed record ProjectileImpacted(long Tick, DamageType DamageType, SimVector Position, float Altitude) : IGameEvent;
