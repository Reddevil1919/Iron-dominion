namespace IronDominion.Domain;

public sealed class Unit : WorldEntity
{
    public const float CruiseAltitude = 12f;
    private const int TakeoffTicks = GameConfiguration.FixedTickRate * 2;

    public Unit(EntityId id, PlayerId owner, SimVector position, UnitKind kind, int hitPoints, long? launchTick = null)
        : base(id, owner, position)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown unit kind.");
        ArgumentOutOfRangeException.ThrowIfNegative(hitPoints);

        if (launchTick.HasValue && (!kind.IsAirborne() || launchTick <= 0))
            throw new ArgumentOutOfRangeException(nameof(launchTick));
        Kind = kind;
        HitPoints = hitPoints;
        LaunchTick = launchTick;
    }

    public UnitKind Kind { get; }
    public int HitPoints { get; }
    public long? LaunchTick { get; }

    public float AltitudeAt(long tick)
    {
        if (!Kind.IsAirborne())
            return 0;
        if (LaunchTick is not { } start)
            return CruiseAltitude;
        var lift = Math.Clamp((float)(tick - start) / TakeoffTicks, 0f, 1f);
        return CruiseAltitude * lift * lift * (3f - 2f * lift);
    }

    public bool IsTakingOff(long tick) => LaunchTick is { } start && tick - start < TakeoffTicks;
}
