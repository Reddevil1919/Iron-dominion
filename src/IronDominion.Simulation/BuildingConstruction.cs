using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class BuildingConstruction(WorldEntities world, GameConfiguration configuration,
    UnitMovement movement, UnitCombat combat, PlayerEconomy economy)
{
    private readonly Dictionary<BuildingKind, BuildingDefinition> _definitions =
        configuration.Buildings.ToDictionary(definition => definition.Kind);

    public ImmutableArray<ConstructionSite> Sites { get; private set; } = [];

    public CommandResult Availability(PlayerId player, EntityId? headquartersId, BuildingKind kind)
    {
        if (world.Construction is not { } layout || !layout.Zones.ContainsKey(player))
            return new(false, "construction_unavailable");
        if (headquartersId is not { } id || world.Find(id) is not Building { Kind: BuildingKind.Headquarters } headquarters)
            return new(false, "invalid_actor");
        if (headquarters.Owner != player)
            return new(false, "not_owner");
        if (combat.Health[headquarters.Id] <= 0)
            return new(false, "actor_destroyed");
        if (!_definitions.TryGetValue(kind, out var definition) || definition.Construction is not { } spec)
            return new(false, "invalid_building_kind");

        if (kind == BuildingKind.Headquarters && (world.Buildings.Any(building => building.Owner == player
                && building.Kind == BuildingKind.Headquarters && building.Placement is not null && combat.Health[building.Id] > 0)
            || Sites.Any(site => site.Placement.Owner == player && site.Placement.Kind == BuildingKind.Headquarters)))
            return new(false, "reserve_headquarters_limit");

        return economy.Credits[player] < spec.Cost ? new(false, "insufficient_credits") : new(true, null);
    }

    public CommandResult Check(BuildCommand order)
    {
        var availability = Availability(order.Player, order.Headquarters, order.Kind);
        if (!availability.Accepted)
            return availability;

        var layout = world.Construction!;
        var definition = _definitions[order.Kind];
        var spec = definition.Construction!;
        var placement = new BuildingPlacement(order.Player, order.Kind, order.Position, order.QuarterTurns);
        if (!TryFootprint(placement, spec, out var area) || !layout.Bounds.Contains(area))
            return new(false, "invalid_building_location");
        if (!layout.Zones[order.Player].Contains(area))
            return new(false, "outside_construction_zone");

        // An exit located right on the clearance boundary is still walkable.
        var margin = MathF.Max(0, layout.UnitClearance - 0.001f);
        var buildings = world.Buildings.Where(building => combat.Health[building.Id] > 0);
        var newExit = configuration.ProductionExit(placement, spec);
        if (newExit is { } egress && !layout.Bounds.Contains(egress))
            return new(false, "invalid_building_location");

        if (configuration.Economic is not null && Sites.Any(site => site.WorkPosition is { } work && area.Contains(work, margin)))
            return new(false, "construction_access_in_use");

        bool Blocks(ConstructionBounds occupied) => area.Overlaps(occupied)
            || newExit is { } exit && occupied.Contains(exit);
        if (layout.Obstacles.Any(Blocks)
            || buildings.Any(building => Footprint(building) is { } occupied && Blocks(occupied)
                || building.ProductionExit is { } exit
                && area.Contains(exit, building.Kind == BuildingKind.Airport ? 0 : margin))
            || Sites.Any(site => TryFootprint(site.Placement, _definitions[site.Placement.Kind].Construction!, out var reserved)
                && Blocks(reserved) || configuration.ProductionExit(site.Placement, _definitions[site.Placement.Kind].Construction!) is { } exit
                && area.Contains(exit, site.Placement.Kind == BuildingKind.Airport ? 0 : margin))
            || configuration.Economic is not null && world.Resources.Any(node => area.Contains(node.Position, node.InteractionRadius + layout.UnitClearance))
            || movement.Positions.Any(entry => world.Find(entry.Key) is Unit unit && !unit.Kind.IsAirborne()
                && area.Contains(entry.Value, layout.UnitClearance)))
            return new(false, "building_location_occupied");

        if (order.Kind != BuildingKind.Airport && newExit is { } groundExit
            && (!layout.Bounds.Contains(groundExit, -layout.UnitClearance)
                || movement.FindRoute(groundExit, groundExit) is null))
            return new(false, "production_exit_unreachable");

        return new(true, null);
    }

    public CommandResult Order(BuildCommand order)
    {
        var result = Check(order);
        if (!result.Accepted)
            return result;

        var spec = _definitions[order.Kind].Construction!;
        if (!economy.TrySpend(order.Player, spec.Cost))
            return new(false, "insufficient_credits");

        var placement = new BuildingPlacement(order.Player, order.Kind, order.Position, order.QuarterTurns);
        Sites = Sites.Add(new ConstructionSite(placement, spec.BuildTicks));
        return result;
    }

    public IEnumerable<ConstructionBounds> NavigationFootprints()
    {
        foreach (var building in world.Buildings)
            if ((building.Placement is not null || building.Kind == BuildingKind.TankFactory)
                && combat.Health[building.Id] > 0 && Footprint(building) is { } area)
                yield return area;
        foreach (var site in Sites)
            if (TryFootprint(site.Placement, _definitions[site.Placement.Kind].Construction!, out var area))
                yield return area;
    }

    public void Advance(long tick, List<IGameEvent> events)
    {
        if (Sites.IsEmpty)
            return;

        var ongoing = ImmutableArray.CreateBuilder<ConstructionSite>();
        foreach (var site in Sites)
        {
            if (configuration.Economic is not null && (site.Builder is not { } builder
                || combat.Health[builder] <= 0 || !movement.Positions.TryGetValue(builder, out var position)
                || site.WorkPosition is not { } work || DistanceSquared(work, position) > 0.04f))
            {
                ongoing.Add(site);
                continue;
            }
            if (site.RemainingTicks > 1)
            {
                ongoing.Add(site with { RemainingTicks = site.RemainingTicks - 1 });
                continue;
            }

            var definition = _definitions[site.Placement.Kind];
            var building = world.SpawnBuilding(site.Placement, definition.MaxHp, configuration.ProductionExit(site.Placement, definition.Construction!));
            combat.Register(building);
            events.Add(new BuildingCompleted(tick, building));
        }
        Sites = ongoing.ToImmutable();
    }

    public int IdleBuilders(PlayerId owner) => world.Units.Count(unit => unit.Kind == UnitKind.ConstructionBulldozer
        && unit.Owner == owner && combat.Health[unit.Id] > 0 && !movement.IsMoving(unit.Id)
        && !Sites.Any(site => site.Builder == unit.Id));

    public void DetachBuilder(EntityId id)
    {
        if (configuration.Economic is null)
            return;
        for (var index = 0; index < Sites.Length; index++)
            if (Sites[index].Builder == id)
                Sites = Sites.SetItem(index, Sites[index] with { Builder = null, WorkPosition = null });
    }

    public void AssignBuilders(long tick)
    {
        if (configuration.Economic is null || Sites.IsEmpty)
            return;
        for (var index = 0; index < Sites.Length; index++)
        {
            var site = Sites[index];
            if (site.Builder is { } assigned && combat.Health[assigned] <= 0)
            {
                site = site with { Builder = null, WorkPosition = null };
                Sites = Sites.SetItem(index, site);
            }
            if (tick % 10 != 0 || !movement.HasServicePathBudget)
                continue;
            if (site.Builder is { } existing)
            {
                if (site.WorkPosition is not { } position || DistanceSquared(movement.Positions[existing], position) <= 0.04f)
                    continue;
                if (movement.IsStalled(existing, 60)
                    || !movement.IsMoving(existing) && !movement.TryServiceRoute(existing, position))
                    TryAssign(index, (Unit)world.Find(existing)!, avoid: position);
                continue;
            }
            var candidates = world.Units.Where(unit => Eligible(site, unit))
                .OrderBy(unit => DistanceSquared(movement.Positions[unit.Id], site.Placement.Position))
                .ThenBy(unit => unit.Id.Value);
            foreach (var builder in candidates)
                if (TryAssign(index, builder))
                    break;
        }
    }

    public CommandResult Order(SiteOrder order)
    {
        if (configuration.Economic is null)
            return new(false, "construction_unavailable");
        var index = Enumerable.Range(0, Sites.Length).FirstOrDefault(i => Sites[i].Placement.Owner == order.Player
            && Sites[i].Placement.Position == order.Position, -1);
        if (index < 0)
            return new(false, "invalid_construction_site");
        var site = Sites[index];
        if (order.Cancel)
        {
            var spec = _definitions[site.Placement.Kind].Construction!;
            var refund = (int)((long)spec.Cost * site.RemainingTicks / spec.BuildTicks / 2);
            if (!economy.TryCredit(order.Player, refund))
                return new(false, "credit_limit");
            if (site.Builder is { } builder)
                movement.Stop(builder);
            Sites = Sites.RemoveAt(index);
            return new(true, null);
        }
        if (site.Builder is not null || order.Builder is not { } selected
            || world.Find(selected) is not Unit unit || !Eligible(site, unit))
            return new(false, "builder_unavailable");
        return TryAssign(index, unit) ? new(true, null) : new(false, "unreachable_destination");
    }

    private bool Eligible(ConstructionSite site, Unit unit) =>
        unit.Kind == UnitKind.ConstructionBulldozer && unit.Owner == site.Placement.Owner
        && combat.Health[unit.Id] > 0 && !movement.IsMoving(unit.Id) && !Sites.Any(other => other.Builder == unit.Id);

    private bool TryAssign(int index, Unit builder, SimVector? avoid = null)
    {
        var site = Sites[index];
        var spec = _definitions[site.Placement.Kind].Construction!;
        TryFootprint(site.Placement, spec, out var area);
        var center = site.Placement.Position;
        var margin = world.Construction!.UnitClearance + 2f;
        SimVector[] points = [new(area.Minimum.X - margin, center.Z), new(area.Maximum.X + margin, center.Z),
            new(center.X, area.Minimum.Z - margin), new(center.X, area.Maximum.Z + margin)];
        foreach (var point in points.OrderBy(point => DistanceSquared(point, movement.Positions[builder.Id])))
        {
            if (point == avoid || !movement.TryServiceRoute(builder.Id, point))
                continue;
            Sites = Sites.SetItem(index, site with { Builder = builder.Id, WorkPosition = point });
            return true;
        }
        return false;
    }

    private static float DistanceSquared(SimVector a, SimVector b) =>
        (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z);

    public void Restore(ImmutableArray<ConstructionSite> sites)
    {
        var constructed = world.Buildings.Where(building => building.Placement is not null).ToArray();
        if (sites.IsDefault || (world.Construction is null && (!sites.IsEmpty || constructed.Length > 0)))
            throw new InvalidDataException("Invalid saved construction layout.");

        var occupied = world.Buildings.Where(building => building.Placement is null && combat.Health[building.Id] > 0)
            .Select(Footprint).OfType<ConstructionBounds>().ToList();
        var reserves = new HashSet<PlayerId>();
        var builders = new HashSet<EntityId>();
        foreach (var building in constructed)
            CheckReservation(building.Placement!, combat.Health[building.Id] > 0);
        foreach (var site in sites)
        {
            if (site?.Placement is not { } placement || !economy.Credits.ContainsKey(placement.Owner)
                || _definitions.GetValueOrDefault(placement.Kind)?.Construction is not { } plan
                || (site.Builder.HasValue != site.WorkPosition.HasValue)
                || (site.Builder is { } id && (configuration.Economic is null || !builders.Add(id)
                    || world.Find(id) is not Unit { Kind: UnitKind.ConstructionBulldozer } builder
                    || builder.Owner != placement.Owner || combat.Health[id] <= 0
                    || !world.Construction!.Bounds.Contains(site.WorkPosition!.Value)))
                || site.RemainingTicks <= 0 || site.RemainingTicks > plan.BuildTicks)
                throw new InvalidDataException("Invalid saved construction progress.");
            CheckReservation(placement, true);
        }
        Sites = sites;

        void CheckReservation(BuildingPlacement placement, bool live)
        {
            var layout = world.Construction!;
            var plan = _definitions[placement.Kind].Construction!;
            if (!TryFootprint(placement, plan, out var area) || !layout.Bounds.Contains(area)
                || !layout.Zones.TryGetValue(placement.Owner, out var zone) || !zone.Contains(area)
                || layout.Obstacles.Any(area.Overlaps)
                || live && (occupied.Any(area.Overlaps)
                    || placement.Kind == BuildingKind.Headquarters && !reserves.Add(placement.Owner)))
                throw new InvalidDataException("Invalid saved construction footprint or reserve headquarters.");
            if (live)
                occupied.Add(area);
        }
    }

    private ConstructionBounds? Footprint(Building building)
    {
        var placement = building.Placement ?? new BuildingPlacement(building.Owner!.Value, building.Kind, building.Position, 0);
        return _definitions.GetValueOrDefault(building.Kind)?.Construction is { } spec
            && TryFootprint(placement, spec, out var area) ? area : null;
    }

    public static bool TryFootprint(BuildingPlacement placement, ConstructionDefinition spec, out ConstructionBounds area)
    {
        area = default;
        if (placement.QuarterTurns is < 0 or > 3)
            return false;
        var rotated = placement.QuarterTurns % 2 != 0;
        var x = (rotated ? spec.Depth : spec.Width) / 2f;
        var z = (rotated ? spec.Width : spec.Depth) / 2f;
        var minX = placement.Position.X - x;
        var maxX = placement.Position.X + x;
        var minZ = placement.Position.Z - z;
        var maxZ = placement.Position.Z + z;
        if (!float.IsFinite(minX) || !float.IsFinite(maxX) || !float.IsFinite(minZ) || !float.IsFinite(maxZ)
            || minX >= maxX || minZ >= maxZ)
            return false;
        area = new ConstructionBounds(new SimVector(minX, minZ), new SimVector(maxX, maxZ));
        return true;
    }
}
