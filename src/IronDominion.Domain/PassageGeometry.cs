namespace IronDominion.Domain;

/// <summary>The overlap of two parallel navigation faces, expressed in walkable coordinates.</summary>
public readonly record struct PassageGeometry(ConstructionBounds Bounds, bool AlongX)
{
    public float Start => AlongX ? Bounds.Minimum.X : Bounds.Minimum.Z;
    public float End => AlongX ? Bounds.Maximum.X : Bounds.Maximum.Z;
    public float Low => AlongX ? Bounds.Minimum.Z : Bounds.Minimum.X;
    public float High => AlongX ? Bounds.Maximum.Z : Bounds.Maximum.X;
    public float Middle => (Low + High) * 0.5f;

    public float Along(SimVector point) => AlongX ? point.X : point.Z;
    public float Across(SimVector point) => AlongX ? point.Z : point.X;
    public SimVector At(float along, float across) => AlongX ? new(along, across) : new(across, along);
}

public interface IPassageNavigation
{
    IReadOnlyList<PassageGeometry> Passages { get; }
}
