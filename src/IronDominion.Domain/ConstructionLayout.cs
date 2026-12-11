using System.Collections.Immutable;

namespace IronDominion.Domain;

public readonly record struct ConstructionBounds
{
    [System.Text.Json.Serialization.JsonConstructor]
    public ConstructionBounds(SimVector minimum, SimVector maximum)
    {
        if (!float.IsFinite(minimum.X) || !float.IsFinite(minimum.Z) || !float.IsFinite(maximum.X)
            || !float.IsFinite(maximum.Z) || minimum.X >= maximum.X || minimum.Z >= maximum.Z)
            throw new ArgumentException("A construction rectangle requires finite, ordered bounds.");
        Minimum = minimum;
        Maximum = maximum;
    }

    public SimVector Minimum { get; }
    public SimVector Maximum { get; }

    public bool Contains(SimVector point) =>
        point.X >= Minimum.X && point.X <= Maximum.X && point.Z >= Minimum.Z && point.Z <= Maximum.Z;

    public bool Contains(ConstructionBounds area) => Contains(area.Minimum) && Contains(area.Maximum);

    public bool Contains(SimVector point, float margin) =>
        point.X >= Minimum.X - margin && point.X <= Maximum.X + margin
        && point.Z >= Minimum.Z - margin && point.Z <= Maximum.Z + margin;

    public bool Overlaps(ConstructionBounds area) => Minimum.X < area.Maximum.X && Maximum.X > area.Minimum.X
        && Minimum.Z < area.Maximum.Z && Maximum.Z > area.Minimum.Z;
}

public sealed record ConstructionLayout(ConstructionBounds Bounds,
    ImmutableDictionary<PlayerId, ConstructionBounds> Zones, ImmutableArray<ConstructionBounds> Obstacles, float UnitClearance = 0);

public sealed record BuildingPlacement(PlayerId Owner, BuildingKind Kind, SimVector Position, int QuarterTurns)
{
    public SimVector? ProductionExit(ConstructionDefinition plan)
    {
        if (Kind == BuildingKind.Airport)
        {
            const float padOffset = 2f;
            var position = Position;
            return QuarterTurns switch
            {
                0 => new SimVector(position.X + padOffset, position.Z),
                1 => new SimVector(position.X, position.Z - padOffset),
                2 => new SimVector(position.X - padOffset, position.Z),
                _ => new SimVector(position.X, position.Z + padOffset)
            };
        }
        if (Kind is not (BuildingKind.Barracks or BuildingKind.TankFactory or BuildingKind.SupplyCenter))
            return null;
        var distance = plan.Depth / 2f + 5f;
        return QuarterTurns switch
        {
            0 => new SimVector(Position.X, Position.Z + distance),
            1 => new SimVector(Position.X + distance, Position.Z),
            2 => new SimVector(Position.X, Position.Z - distance),
            _ => new SimVector(Position.X - distance, Position.Z)
        };
    }
}

public sealed record ConstructionSite(BuildingPlacement Placement, int RemainingTicks,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    EntityId? Builder = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SimVector? WorkPosition = null);
