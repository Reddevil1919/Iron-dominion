using System.Numerics;
using IronDominion.Domain;

namespace IronDominion.Application;

/// <summary>Aspect-preserving map projection. World Z increases down the map.</summary>
public readonly struct MinimapProjection
{
    private readonly ConstructionBounds _bounds;
    private readonly Vector2 _span;

    public MinimapProjection(ConstructionBounds bounds, Vector2 available)
    {
        _bounds = bounds;
        _span = new(bounds.Maximum.X - bounds.Minimum.X, bounds.Maximum.Z - bounds.Minimum.Z);
        Size = _span * MathF.Min(available.X / _span.X, available.Y / _span.Y);
        Origin = (available - Size) / 2;
    }

    public Vector2 Origin { get; }
    public Vector2 Size { get; }

    public Vector2 ToMap(SimVector point) => Origin + Size *
        (new Vector2(point.X - _bounds.Minimum.X, point.Z - _bounds.Minimum.Z) / _span);

    public bool TryToWorld(Vector2 point, out SimVector world, bool clamp = false)
    {
        world = default;
        if (Size.X <= 0 || Size.Y <= 0 || !float.IsFinite(point.X) || !float.IsFinite(point.Y))
            return false;
        var fraction = (point - Origin) / Size;
        if (!clamp && (fraction.X < 0 || fraction.Y < 0 || fraction.X > 1 || fraction.Y > 1))
            return false;
        fraction = Vector2.Clamp(fraction, Vector2.Zero, Vector2.One);
        world = new(_bounds.Minimum.X + _span.X * fraction.X, _bounds.Minimum.Z + _span.Y * fraction.Y);
        return true;
    }
}
