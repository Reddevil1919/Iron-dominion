using System.Numerics;
using IronDominion.Application;
using IronDominion.Domain;
using Xunit;

namespace IronDominion.Application.Tests;

public sealed class MinimapProjectionTests
{
    [Theory]
    [InlineData(180, 180)]
    [InlineData(200, 94)]
    [InlineData(96, 210)]
    public void MapEdgesRoundTripAcrossAspectRatios(int width, int height)
    {
        var bounds = new ConstructionBounds(new(-88, -26), new(28, 41));
        var projection = new MinimapProjection(bounds, new(width, height));
        foreach (var point in new[] { bounds.Minimum, bounds.Maximum, new SimVector(-88, 41), new(28, -26), new(-24, 10) })
        {
            Assert.True(projection.TryToWorld(projection.ToMap(point), out var world));
            Assert.InRange(MathF.Abs(world.X - point.X), 0, 0.0001f);
            Assert.InRange(MathF.Abs(world.Z - point.Z), 0, 0.0001f);
        }
        Assert.False(projection.TryToWorld(new(-1, 10), out _));
        Assert.True(projection.TryToWorld(new(999, 999), out var edge, clamp: true));
        Assert.Equal(bounds.Maximum, edge);
    }
}
