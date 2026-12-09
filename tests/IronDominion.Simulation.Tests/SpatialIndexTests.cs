using System.Diagnostics;
using IronDominion.Domain;
using Xunit;
using Xunit.Abstractions;

namespace IronDominion.Simulation.Tests;

public sealed class SpatialIndexTests(ITestOutputHelper output)
{
    [Fact]
    public void UpdatesAndRemovesAcrossNegativeAndPositiveCellBoundaries()
    {
        var index = new SpatialIndex(16, new ConstructionBounds(new(-32, -32), new(32, 32)));
        var ids = new List<EntityId>();
        index.Insert(new(4), new(-16, 0), SpatialLayer.Ground);
        index.Insert(new(2), new(16, 0), SpatialLayer.Ground);
        index.Insert(new(3), new(0, 0), SpatialLayer.Airborne);
        index.QueryRadius(default, 16, SpatialLayer.Ground, ids);
        Assert.Equal<EntityId>([new(2), new(4)], ids);
        Assert.True(index.Move(new(4), new(32, 32)));
        Assert.True(index.Remove(new(2)));
        Assert.False(index.Remove(new(2)));
        Assert.False(index.Move(new(2), default));
        index.QueryBox(new ConstructionBounds(new(-1, -1), new(1, 1)), SpatialLayer.All, ids);
        Assert.Equal<EntityId>([new(3)], ids);
        index.QueryBox(new ConstructionBounds(new(31, 31), new(32, 32)), SpatialLayer.Ground, ids);
        Assert.Equal<EntityId>([new(4)], ids);
        Assert.Throws<ArgumentOutOfRangeException>(() => index.Move(new(4), new(33, 32)));
        Assert.Throws<ArgumentException>(() => index.Insert(new(3), default, SpatialLayer.Ground));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    public void SeededQueriesMatchBruteForceAfterInsertMovesAndRemovals(int cellSize)
    {
        var random = new Random(11823);
        SimVector Position() => new(random.Next(-64, 65), random.Next(-64, 65));
        var index = new SpatialIndex(cellSize, new ConstructionBounds(new(-64, -64), new(64, 64)));
        var reference = new Dictionary<EntityId, (SimVector Position, SpatialLayer Layer)>();
        foreach (var number in Enumerable.Range(1, 400).OrderBy(_ => random.Next()))
        {
            var id = new EntityId(number);
            var layer = number % 7 == 0 ? SpatialLayer.Airborne : SpatialLayer.Ground;
            var position = Position();
            index.Insert(id, position, layer);
            reference.Add(id, (position, layer));
        }

        var results = new List<EntityId>();
        foreach (var step in Enumerable.Range(0, 256))
        {
            var id = new EntityId(random.Next(1, 401));
            if (step % 5 == 0)
                Assert.Equal(reference.Remove(id), index.Remove(id));
            else if (reference.TryGetValue(id, out var entry))
            {
                var location = Position();
                Assert.True(index.Move(id, location));
                reference[id] = (location, entry.Layer);
            }

            var center = Position();
            var distance = random.Next(0, 31);
            var layer = step % 3 == 0 ? SpatialLayer.Airborne : step % 3 == 1 ? SpatialLayer.Ground : SpatialLayer.All;
            var expected = reference.Where(entry => (entry.Value.Layer & layer) != 0
                    && Within(center, entry.Value.Position, distance))
                .Select(entry => entry.Key).OrderBy(key => key.Value);
            index.QueryRadius(center, distance, layer, results);
            Assert.Equal(expected, results);

            var area = new ConstructionBounds(new(center.X - 14, center.Z - 6), new(center.X + 3, center.Z + 19));
            expected = reference.Where(entry => (entry.Value.Layer & layer) != 0 && area.Contains(entry.Value.Position))
                .Select(entry => entry.Key).OrderBy(key => key.Value);
            index.QueryBox(area, layer, results);
            Assert.Equal(expected, results);
        }

        if (Environment.GetEnvironmentVariable("IRON_MEASURE_SPATIAL") == "1")
        {
            var samples = Enumerable.Range(0, 20_000).Select(_ => Position()).ToArray();
            var start = Stopwatch.GetTimestamp();
            var hits = 0;
            foreach (var point in samples)
            {
                index.QueryRadius(point, 16, SpatialLayer.Ground, results);
                hits += results.Count;
            }
            output.WriteLine($"Cell {cellSize} m, {samples.Length} radius queries, {hits} matches: {Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} ms.");
        }
    }

    private static bool Within(SimVector origin, SimVector point, float radius)
    {
        var x = point.X - origin.X;
        var z = point.Z - origin.Z;
        return x * x + z * z <= radius * radius;
    }
}
