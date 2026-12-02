using System.Numerics;
using IronDominion.Application;
using IronDominion.Domain;

namespace IronDominion.AI;

public sealed partial class EnemyCommander
{
    private const float BuildSearchStep = 4f;
    private const float RallyDistance = ProductionRules.ExitClearance + 2f;
    private static readonly BuildingKind[] ProducerPriority = [BuildingKind.Barracks, BuildingKind.TankFactory];

    private bool MaintainProducers(PlayerObservation world, PlayerCommands commands,
        FriendlyBuilding? headquarters, FriendlyBuilding[] producers)
    {
        if (headquarters is null || world.ConstructionZone is not { } zone)
            return false;

        foreach (var kind in ProducerPriority)
        {
            if (producers.Any(building => building.Kind == kind)
                || (!world.PendingConstruction.IsDefaultOrEmpty && world.PendingConstruction.Contains(kind))
                || !_producerDefinitions.TryGetValue(kind, out var definition))
                continue;

            if (world.Credits < definition.Cost)
                return true; // Reserve income for construction before optional reinforcements.

            foreach (var point in BuildPositions(zone).OrderBy(point => DistanceSquared(point, headquarters.Position)))
            for (var turns = 0; turns < 4; turns++)
            {
                if (!commands.CanBuild(headquarters.Id, kind, point, turns))
                    continue;
                commands.Build(headquarters.Id, kind, point, turns);
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<SimVector> BuildPositions(ConstructionBounds zone)
    {
        for (var x = zone.Minimum.X + BuildSearchStep; x < zone.Maximum.X; x += BuildSearchStep)
        for (var z = zone.Minimum.Z + BuildSearchStep; z < zone.Maximum.Z; z += BuildSearchStep)
            yield return new SimVector(x, z);
    }

    private HashSet<EntityId> ClearProductionExits(PlayerObservation world, PlayerCommands commands, FriendlyBuilding[] producers)
    {
        var exits = producers.Select(producer => producer.Exit!.Value).Distinct().ToArray();
        var clearing = new HashSet<EntityId>();
        var destinations = new List<SimVector>();
        foreach (var unit in world.Units.Where(unit => !unit.Kind.IsAirborne()))
        {
            var nearby = exits.Where(exit => ProductionRules.IsInsideExit(exit, unit.Position)).ToArray();
            if (nearby.Length == 0)
                continue;

            if (unit.Destination is { } previous && IsClear(previous) && IsUnreserved(previous)
                && commands.CanGroundMove(unit.Id, previous))
            {
                clearing.Add(unit.Id);
                destinations.Add(previous);
                continue;
            }

            var exit = nearby.MinBy(exit => DistanceSquared(exit, unit.Position));
            foreach (var point in RallyPositions(exit).OrderBy(point => DistanceSquared(point, unit.Position)))
            {
                if (!IsClear(point) || !IsUnreserved(point)
                    || !commands.CanGroundMove(unit.Id, point))
                    continue;

                clearing.Add(unit.Id);
                destinations.Add(point);
                _approaches.Remove(unit.Id);
                commands.Move(unit.Id, point);
                break;
            }
        }

        return clearing;

        bool IsClear(SimVector point) => exits.All(exit => !ProductionRules.IsInsideExit(exit, point));
        bool IsUnreserved(SimVector point) => destinations.All(other => !ProductionRules.IsInsideExit(other, point));
    }

    private static IEnumerable<SimVector> RallyPositions(SimVector exit)
    {
        for (var index = 0; index < 8; index++)
        {
            var direction = Vector2.Transform(Vector2.UnitX, Matrix3x2.CreateRotation(index * MathF.PI / 4));
            yield return new SimVector(exit.X + direction.X * RallyDistance, exit.Z + direction.Y * RallyDistance);
        }
    }
}
