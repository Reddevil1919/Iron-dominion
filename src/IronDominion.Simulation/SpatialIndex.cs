using IronDominion.Domain;

namespace IronDominion.Simulation;

[Flags]
public enum SpatialLayer { Ground = 1, Airborne = 2, All = Ground | Airborne }

public sealed class SpatialIndex
{
    public const float DefaultCellSize = 16f;

    private readonly float _cellSize;
    private readonly ConstructionBounds? _bounds;
    private readonly Dictionary<EntityId, Entry> _entries = new();
    private readonly Dictionary<(int X, int Z), List<EntityId>> _cells = new();

    private readonly record struct Entry(SimVector Position, SpatialLayer Layer, (int X, int Z) Cell);

    public SpatialIndex(float cellSize = DefaultCellSize, ConstructionBounds? bounds = null)
    {
        if (!float.IsFinite(cellSize) || cellSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(cellSize));
        _cellSize = cellSize;
        _bounds = bounds;
    }

    public void Insert(EntityId id, SimVector position, SpatialLayer layer)
    {
        if (id.Value <= 0 || layer is not (SpatialLayer.Ground or SpatialLayer.Airborne))
            throw new ArgumentException("A spatial entity requires a valid ID and one layer.");
        CheckPosition(position);
        var cell = CellAt(position.X, position.Z);
        if (!_entries.TryAdd(id, new Entry(position, layer, cell)))
            throw new ArgumentException($"Duplicate spatial entity {id.Value}.", nameof(id));
        AddToCell(id, cell);
    }

    public bool Move(EntityId id, SimVector position)
    {
        if (!_entries.TryGetValue(id, out var entry))
            return false;
        CheckPosition(position);
        if (entry.Position == position)
            return true;

        var cell = CellAt(position.X, position.Z);
        if (cell != entry.Cell)
        {
            RemoveFromCell(id, entry.Cell);
            AddToCell(id, cell);
        }
        _entries[id] = entry with { Position = position, Cell = cell };
        return true;
    }

    public bool Remove(EntityId id)
    {
        if (!_entries.Remove(id, out var entry))
            return false;
        RemoveFromCell(id, entry.Cell);
        return true;
    }

    public void QueryRadius(SimVector origin, float radius, SpatialLayer layers, List<EntityId> results)
    {
        if (!float.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));

        var extent = (double)MathF.BitIncrement(radius);
        Query(origin.X - extent, origin.Z - extent, origin.X + extent, origin.Z + extent,
            layers, results, origin, radius * radius);
    }

    public void QueryBox(ConstructionBounds area, SpatialLayer layers, List<EntityId> results) =>
        Query(area.Minimum.X, area.Minimum.Z, area.Maximum.X, area.Maximum.Z, layers, results, null, 0);

    private void Query(double minX, double minZ, double maxX, double maxZ, SpatialLayer layers,
        List<EntityId> results, SimVector? center, float radiusSquared)
    {
        results.Clear();
        if (_bounds is { } bounds)
        {
            minX = Math.Max(minX, bounds.Minimum.X);
            minZ = Math.Max(minZ, bounds.Minimum.Z);
            maxX = Math.Min(maxX, bounds.Maximum.X);
            maxZ = Math.Min(maxZ, bounds.Maximum.Z);
        }
        if (minX > maxX || minZ > maxZ)
            return;

        var from = CellAt(minX, minZ);
        var to = CellAt(maxX, maxZ);

        void Match(EntityId id, Entry entry)
        {
            var p = entry.Position;
            if ((entry.Layer & layers) == 0)
                return;
            if (center is { } origin)
            {
                var dx = p.X - origin.X;
                var dz = p.Z - origin.Z;
                if (dx * dx + dz * dz > radiusSquared)
                    return;
            }
            else if (p.X < minX || p.X > maxX || p.Z < minZ || p.Z > maxZ)
                return;
            results.Add(id);
        }

        // Avoid iterating vast empty rectangles on sparse or unbounded maps.
        var cellCount = (to.X - (double)from.X + 1) * (to.Z - (double)from.Z + 1);
        if (cellCount > _entries.Count)
        {
            foreach (var (id, entry) in _entries)
                Match(id, entry);
        }
        else
        {
            for (var z = (long)from.Z; z <= to.Z; z++)
            for (var x = (long)from.X; x <= to.X; x++)
                if (_cells.TryGetValue(((int)x, (int)z), out var bucket))
                    foreach (var id in bucket)
                        Match(id, _entries[id]);
        }

        results.Sort(static (a, b) => a.Value.CompareTo(b.Value));
    }

    private (int X, int Z) CellAt(double x, double z) => (CellCoordinate(x), CellCoordinate(z));
    private int CellCoordinate(double coordinate) =>
        (int)Math.Clamp(Math.Floor(coordinate / _cellSize), int.MinValue, int.MaxValue);

    private void CheckPosition(SimVector position)
    {
        if (_bounds is { } bounds && !bounds.Contains(position))
            throw new ArgumentOutOfRangeException(nameof(position), "Spatial entity is outside the scenario.");
    }

    private void AddToCell(EntityId id, (int X, int Z) cell)
    {
        if (!_cells.TryGetValue(cell, out var bucket))
            _cells.Add(cell, bucket = []);
        bucket.Add(id);
    }

    private void RemoveFromCell(EntityId id, (int X, int Z) cell)
    {
        var bucket = _cells[cell];
        bucket.Remove(id);
        if (bucket.Count == 0)
            _cells.Remove(cell);
    }
}
