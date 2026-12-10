using System.Collections.Immutable;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;

namespace IronDominion.Infrastructure.Scenarios;

public static class WorldFactory
{
    public static WorldEntities Create(ScenarioDefinition scenario, ContentRegistry content,
        bool legacyDepot = false, IReadOnlyList<Unit>? benchmarkUnits = null)
    {
        if (legacyDepot && scenario.Id != ScenarioLoader.DepotId)
            throw new ArgumentException("The historical roster is only defined for Logistics Depot.", nameof(legacyDepot));

        var units = benchmarkUnits ?? scenario.Units.Select(unit => new Unit(new EntityId(unit.Id),
            new PlayerId(unit.Owner), unit.Position.ToSimulation(), UnitKindOf(unit.ContentId),
            content.UnitsById[unit.ContentId].MaxHp)).ToArray();
        var buildings = scenario.Buildings.Where(item => !legacyDepot || !item.IsStartingFactory)
            .Select(item => new Building(new EntityId(item.Id), new PlayerId(item.Owner), item.Position.ToSimulation(),
                BuildingKindOf(item.ContentId), content.BuildingsById[item.ContentId].MaxHp,
                (legacyDepot ? item.LegacyExit ?? item.Exit : item.Exit)?.ToSimulation()));
        var sectors = scenario.Sectors.Select(sector => new Sector(new EntityId(sector.Id), null, sector.Position.ToSimulation())).ToArray();
        var cover = scenario.CoverZones.Select(zone =>
        {
            var area = zone.Bounds.ToSimulation();
            return new CoverZone(area.Minimum, area.Maximum, zone.Facing);
        });
        var zones = scenario.Players.ToImmutableDictionary(player => new PlayerId(player.Id),
            player => player.ConstructionZone.ToSimulation());
        var captureDiameter = 2 * content.Rules.CaptureRadiusMeters;
        var exclusions = scenario.Obstacles.Select(obstacle => obstacle.Bounds.ToSimulation())
            .Concat(sectors.Where(_ => captureDiameter > 0)
                .Select(sector => MapRectangle.Centered(new MapPoint(sector.Position.X, sector.Position.Z),
                    captureDiameter, captureDiameter).ToSimulation())).ToImmutableArray();
        var layout = new ConstructionLayout(scenario.Bounds.ToSimulation(), zones, exclusions, scenario.Navigation.Clearance);
        return new WorldEntities(units.Cast<WorldEntity>().Concat(buildings).Concat(sectors), cover, layout,
            scenario.Navigation.SpatialCellSize, scenario.ResourceNodes.Select(resource =>
                new ResourceNodeDefinition(resource.Id, resource.Position.ToSimulation(), resource.Stock, resource.InteractionRadius ?? 5)));
    }

    private static UnitKind UnitKindOf(string id) => LegacyContentAdapter.TryUnitKind(id, out var kind)
        ? kind : throw new InvalidDataException($"No playable unit adapter for '{id}'.");

    public static BuildingKind BuildingKindOf(string id) => LegacyContentAdapter.TryBuildingKind(id, out var kind)
        ? kind : throw new InvalidDataException($"No playable building adapter for '{id}'.");
}
