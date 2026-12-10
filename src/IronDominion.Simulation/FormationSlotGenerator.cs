using System.Numerics;
using IronDominion.Domain;

namespace IronDominion.Simulation;

public static class FormationSlotGenerator
{
    public static SimVector[] Generate(FormationDefinition formation, int count, SimVector center,
        SimVector forward, float largestRadius)
    {
        if (count == 0)
            return [];
        var direction = Vector(forward);
        direction = direction.LengthSquared() > 0.0001f ? Vector2.Normalize(direction) : Vector2.UnitY;
        var right = new Vector2(direction.Y, -direction.X);
        var diameter = 2 * largestRadius + formation.Spacing;
        var width = (int)MathF.Ceiling(MathF.Sqrt(count));
        var points = new Vector2[count];
        var sum = Vector2.Zero;
        for (var i = 0; i < count; i++)
        {
            var point = formation.Kind switch
            {
                FormationKind.Line => new Vector2(i, 0),
                FormationKind.Column => new Vector2(0, -i),
                FormationKind.Wedge => new Vector2(i % 2 == 0 ? (i + 1) / 2 : -(i + 1) / 2, -(i + 1) / 2),
                FormationKind.Box => new Vector2(i % width, -i / width),
                FormationKind.Spread => new Vector2(i % width + (i / width % 2) * 0.5f, -i / width),
                _ => throw new ArgumentOutOfRangeException(nameof(formation))
            };
            points[i] = point;
            sum += point;
        }

        var centroid = sum / count;
        return points.Select(point => Position(Vector(center) + diameter *
            (right * (point.X - centroid.X) + direction * (point.Y - centroid.Y)))).ToArray();
    }

    internal static Vector2 Vector(SimVector point) => new(point.X, point.Z);
    internal static SimVector Position(Vector2 point) => new(point.X, point.Y);
}

public readonly record struct FormationActor(EntityId Id, SimVector Position, MovementProfile Movement);
public readonly record struct FormationSlotAssignment(EntityId Actor, SimVector Slot)
{
    public static IEnumerable<FormationSlotAssignment> Assign(IEnumerable<FormationActor> actors,
        IEnumerable<SimVector> slots, SimVector forward)
    {
        var direction = FormationSlotGenerator.Vector(forward);
        var right = new Vector2(direction.Y, -direction.X);
        var sortedActors = actors.OrderBy(actor =>
            -Vector2.Dot(FormationSlotGenerator.Vector(actor.Position), direction) +
            (actor.Movement.Role switch { MovementRole.Vanguard => -2, MovementRole.Support => 2, _ => 0 }))
            .ThenBy(actor => Vector2.Dot(FormationSlotGenerator.Vector(actor.Position), right))
            .ThenBy(actor => actor.Id.Value);
        var sortedSlots = slots.OrderBy(slot => -Vector2.Dot(FormationSlotGenerator.Vector(slot), direction))
            .ThenBy(slot => Vector2.Dot(FormationSlotGenerator.Vector(slot), right)).ToArray();
        // Assign forward bands first, then match lateral order within each band to limit early crossing.
        var ordered = sortedActors.ToArray();
        var assignments = new FormationSlotAssignment[ordered.Length];
        const float rowTolerance = 0.01f;
        for (var first = 0; first < ordered.Length;)
        {
            var depth = Vector2.Dot(FormationSlotGenerator.Vector(sortedSlots[first]), direction);
            var last = first + 1;
            while (last < ordered.Length &&
                MathF.Abs(Vector2.Dot(FormationSlotGenerator.Vector(sortedSlots[last]), direction) - depth) < rowTolerance)
                last++;
            var band = ordered[first..last].OrderBy(actor =>
                Vector2.Dot(FormationSlotGenerator.Vector(actor.Position), right)).ThenBy(actor => actor.Id.Value);
            var index = first;
            foreach (var actor in band)
            {
                assignments[index] = new FormationSlotAssignment(actor.Id, sortedSlots[index]);
                index++;
            }
            first = last;
        }
        return assignments;
    }
}
