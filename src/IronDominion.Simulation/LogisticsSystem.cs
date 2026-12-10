using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class LogisticsSystem
{
    private readonly WorldEntities _world;
    private readonly UnitMovement _movement;
    private readonly UnitCombat _combat;
    private readonly PlayerEconomy _economy;
    private readonly EconomicRules _rules;
    private readonly ResourceSystem _resources;
    private readonly Dictionary<EntityId, SupplyTruckState> _trucks = [];
    private readonly Dictionary<PlayerId, LogisticsLedger> _ledgers;
    private readonly Dictionary<PlayerId, HashSet<string>> _known;

    public LogisticsSystem(WorldEntities world, UnitMovement movement, UnitCombat combat, PlayerEconomy economy, EconomicRules rules)
    {
        _world = world;
        _movement = movement;
        _combat = combat;
        _economy = economy;
        _rules = rules;
        _resources = new(world.Resources);
        _ledgers = economy.Credits.Keys.ToDictionary(player => player, player => new LogisticsLedger(player));
        _known = economy.Credits.Keys.ToDictionary(player => player, _ => new HashSet<string>(StringComparer.Ordinal));
        foreach (var truck in world.Units.Where(unit => unit.Kind == UnitKind.SupplyTruck && combat.Health[unit.Id] > 0))
            Register(truck);
    }

    public void Register(Unit unit)
    {
        if (unit.Kind == UnitKind.SupplyTruck)
            _trucks.Add(unit.Id, new(unit.Id, null, LogisticsPhase.Idle));
    }

    public CommandResult Order(LogisticsOrder command, long tick, List<IGameEvent> events)
    {
        if (!_trucks.TryGetValue(command.Truck, out var truck) || _combat.Health[truck.Truck] <= 0)
            return new(false, "invalid_truck");
        if (_world.Find(truck.Truck)!.Owner != command.Player)
            return new(false, "not_owner");
        if (command.Source is { } source && (!_resources.Contains(source)
            || !_known[command.Player].Contains(source) && !_combat.SeesResource(command.Player,
                _world.Resources.First(node => node.Id == source).Position, _movement.Positions, tick)))
            return new(false, "invalid_resource");
        if (command.Depot is { } depot && !ValidDepot(command.Player, depot))
            return new(false, "invalid_supply_center");
        if (command.Stop)
        {
            _movement.Stop(truck.Truck);
            _movement.CancelPendingMove(truck.Truck);
            Override(truck.Truck, tick, events);
            return new(true, null);
        }

        if (command.Source is { } marked)
            _known[command.Player].Add(marked);
        Release(truck, command.Player, tick, events);
        _movement.Stop(truck.Truck);
        _movement.CancelPendingMove(truck.Truck);
        var assignment = new LogisticsAssignment(command.Source ?? truck.Assignment?.PreferredSource,
            command.Depot ?? truck.Assignment?.PreferredDepot);
        _trucks[truck.Truck] = new(truck.Truck, assignment, LogisticsPhase.Reassigning,
            truck.Cargo, CycleTick: truck.Cargo > 0 ? truck.CycleTick : tick);
        return new(true, null);
    }

    public void Override(EntityId id, long tick, List<IGameEvent> events)
    {
        if (!_trucks.TryGetValue(id, out var truck))
            return;
        Release(truck, _world.Find(id)!.Owner!.Value, tick, events);
        _trucks[id] = new(id, null, LogisticsPhase.Idle, truck.Cargo, CycleTick: truck.CycleTick);
    }

    public void Advance(long tick, List<IGameEvent> events)
    {
        foreach (var player in _known.Keys.OrderBy(player => player.Value))
            if (_known[player].Count < _world.Resources.Length)
                foreach (var node in _world.Resources)
                    if (!_known[player].Contains(node.Id) && _combat.SeesResource(player, node.Position, _movement.Positions, tick))
                        _known[player].Add(node.Id);
        var sourceDocks = _trucks.Values.Where(truck => truck.Source is not null).Select(truck => truck.Source!)
            .ToHashSet(StringComparer.Ordinal);
        var depotDocks = _trucks.Values.Where(truck => truck.Depot.HasValue).Select(truck => truck.Depot!.Value).ToHashSet();
        foreach (var id in _trucks.Keys.OrderBy(id => id.Value).ToArray())
        {
            var truck = _trucks[id];
            var owner = _world.Find(id)!.Owner!.Value;
            if (_combat.Health[id] <= 0)
            {
                Release(truck, owner, tick, events);
                if (truck.Cargo > 0)
                {
                    _ledgers[owner] = _ledgers[owner] with { Lost = checked(_ledgers[owner].Lost + truck.Cargo) };
                    Record(tick, owner, id, truck.Cargo, "cargo_lost", events);
                }
                _trucks.Remove(id);
                continue;
            }
            if (truck.Phase == LogisticsPhase.Idle || (truck.Phase == LogisticsPhase.Blocked && truck.RetryTick > tick))
            {
                _ledgers[owner] = _ledgers[owner] with { IdleTicks = checked(_ledgers[owner].IdleTicks + 1) };
                continue;
            }

            var p = _movement.Positions[id];
            if (truck.Depot is { } currentDepot && !ValidDepot(owner, currentDepot))
            {
                _movement.Stop(id);
                _trucks[id] = Retry(truck, owner, tick, failed: true);
                continue;
            }
            switch (truck.Phase)
            {
                case LogisticsPhase.Reassigning:
                case LogisticsPhase.Blocked when truck.RetryTick <= tick:
                    _trucks[id] = truck.Cargo > 0
                        ? BeginDelivery(truck, owner, p, tick, depotDocks)
                        : BeginCollection(truck, owner, p, tick, sourceDocks, events);
                    break;
                case LogisticsPhase.ToSource:
                case LogisticsPhase.ToDepot:
                    if (truck.Dock is { } dock && Distance(p, dock) <= 0.16f)
                    {
                        var loading = truck.Phase == LogisticsPhase.ToSource;
                        _trucks[id] = truck with { Phase = loading ? LogisticsPhase.Loading : LogisticsPhase.Unloading,
                            RemainingTicks = loading ? _rules.LoadingTicks : _rules.UnloadingTicks };
                        if (loading)
                            Record(tick, owner, id, truck.Reserved, "loading", events);
                    }
                    else if (tick >= truck.RetryTick && (!_movement.IsMoving(id) || tick - truck.RetryTick >= 1160))
                    {
                        Release(truck, owner, tick, events);
                        _movement.Stop(id);
                        _trucks[id] = Retry(truck, owner, tick, failed: true);
                    }
                    break;
                case LogisticsPhase.Loading:
                    if (truck.RemainingTicks > 1)
                        _trucks[id] = truck with { RemainingTicks = truck.RemainingTicks - 1 };
                    else
                    {
                        _resources.Withdraw(truck.Source!, truck.Reserved);
                        Record(tick, owner, id, truck.Reserved, "withdrawal", events);
                        _trucks[id] = new(id, truck.Assignment, LogisticsPhase.Reassigning,
                            truck.Reserved, CycleTick: truck.CycleTick);
                    }
                    break;
                case LogisticsPhase.Unloading:
                    if (truck.RemainingTicks > 1)
                        _trucks[id] = truck with { RemainingTicks = truck.RemainingTicks - 1 };
                    else if (_economy.TryCredit(owner, truck.Cargo))
                    {
                        var ledger = _ledgers[owner];
                        _ledgers[owner] = ledger with { Delivered = checked(ledger.Delivered + truck.Cargo),
                            Deliveries = checked(ledger.Deliveries + 1), CycleTicks = checked(ledger.CycleTicks + tick - truck.CycleTick) };
                        Record(tick, owner, id, truck.Cargo, "delivery", events);
                        _trucks[id] = new(id, truck.Assignment, LogisticsPhase.Reassigning, CycleTick: tick);
                    }
                    else
                        _trucks[id] = Retry(truck, owner, tick, failed: true);
                    break;
            }
        }
    }

    private SupplyTruckState BeginCollection(SupplyTruckState truck, PlayerId owner, SimVector position,
        long tick, HashSet<string> docks, List<IGameEvent> events)
    {
        var available = _world.Resources.Where(node => _known[owner].Contains(node.Id) && _resources[node.Id].Available > 0)
            .OrderByDescending(node => node.Id == truck.Assignment?.PreferredSource)
            .ThenBy(node => Distance(position, node.Position)).ThenBy(node => node.Id, StringComparer.Ordinal);
        var hadFreeSource = false;
        foreach (var node in available)
        {
            if (docks.Contains(node.Id))
                continue;
            hadFreeSource = true;
            foreach (var dock in Points(node.Position, node.InteractionRadius).OrderBy(point => Distance(position, point)))
            {
                if (!Route(truck.Truck, owner, dock))
                    continue;
                var reserved = _resources.Reserve(node.Id, _rules.CargoCapacity);
                docks.Add(node.Id);
                Record(tick, owner, truck.Truck, reserved, "reserved", events);
                return truck with { Phase = LogisticsPhase.ToSource, Source = node.Id,
                    Dock = dock, Reserved = reserved, RetryTick = tick + 60, CycleTick = tick };
            }
        }
        return Retry(truck, owner, tick, failed: hadFreeSource);
    }

    private SupplyTruckState BeginDelivery(SupplyTruckState truck, PlayerId owner, SimVector position,
        long tick, HashSet<EntityId> docks)
    {
        var hadFreeDepot = false;
        foreach (var depot in _world.Buildings.Where(building => ValidDepot(owner, building.Id))
            .OrderByDescending(building => building.Id == truck.Assignment?.PreferredDepot)
            .ThenBy(building => Distance(position, building.Position)).ThenBy(building => building.Id.Value))
        {
            if (docks.Contains(depot.Id))
                continue;
            hadFreeDepot = true;
            foreach (var dock in Points(depot.Position, 13).OrderBy(point => Distance(position, point)))
            {
                if (!Route(truck.Truck, owner, dock))
                    continue;
                docks.Add(depot.Id);
                return truck with { Phase = LogisticsPhase.ToDepot, Depot = depot.Id, Dock = dock, RetryTick = tick + 60 };
            }
        }
        return Retry(truck, owner, tick, failed: hadFreeDepot);
    }

    private bool Route(EntityId id, PlayerId owner, SimVector destination)
    {
        if (!_movement.HasServicePathBudget)
            return false;
        _ledgers[owner] = _ledgers[owner] with { RouteRequests = checked(_ledgers[owner].RouteRequests + 1) };
        return _movement.TryServiceRoute(id, destination);
    }

    private SupplyTruckState Retry(SupplyTruckState truck, PlayerId owner, long tick, bool failed)
    {
        if (failed)
            _ledgers[owner] = _ledgers[owner] with { Failed = checked(_ledgers[owner].Failed + 1) };
        return new(truck.Truck, truck.Assignment, LogisticsPhase.Blocked, truck.Cargo,
            RetryTick: tick + 20 + truck.Truck.Value % 11, CycleTick: truck.CycleTick);
    }

    private bool ValidDepot(PlayerId player, EntityId id) =>
        _world.Find(id) is Building { Kind: BuildingKind.SupplyCenter } building
        && building.Owner == player && _combat.Health[id] > 0;

    private void Release(SupplyTruckState truck, PlayerId owner, long tick, List<IGameEvent> events)
    {
        if (truck.Reserved > 0)
        {
            _resources.Release(truck.Source!, truck.Reserved);
            Record(tick, owner, truck.Truck, truck.Reserved, "released", events);
        }
    }

    private void Record(long tick, PlayerId player, EntityId id, int amount, string operation, List<IGameEvent> events)
    {
        _ledgers[player] = _ledgers[player] with { Transactions = checked(_ledgers[player].Transactions + 1) };
        events.Add(new ResourceTransaction(tick, player, id, amount, operation));
    }

    private static IEnumerable<SimVector> Points(SimVector at, float radius)
    {
        yield return new(at.X + radius, at.Z);
        yield return new(at.X, at.Z + radius);
        yield return new(at.X - radius, at.Z);
        yield return new(at.X, at.Z - radius);
    }

    private static float Distance(SimVector from, SimVector to) =>
        MathF.Sqrt((from.X - to.X) * (from.X - to.X) + (from.Z - to.Z) * (from.Z - to.Z));

    public EconomicObservation Observe(PlayerId player, PowerBalance power, int idleBuilders) =>
        new(power, _ledgers[player], _economy.HeadquartersCredits(player), _economy.SectorCredits(player),
            _world.Resources.Where(node => _known[player].Contains(node.Id)).ToImmutableArray(),
            _resources.Capture().Where(node => _known[player].Contains(node.Id)).ToImmutableArray(), _trucks.Values.Where(truck => _world.Find(truck.Truck)!.Owner == player)
                .OrderBy(truck => truck.Truck.Value).ToImmutableArray(),
            _world.Buildings.Where(building => ValidDepot(player, building.Id)).OrderBy(building => building.Id.Value)
                .Select(building => new SupplyDepotState(building.Id, _trucks.Values.FirstOrDefault(truck => truck.Depot == building.Id)?.Truck))
                .ToImmutableArray(), idleBuilders);

    public LogisticsCheckpoint Capture() => new(_resources.Capture(),
        _trucks.Values.OrderBy(truck => truck.Truck.Value).ToImmutableArray(),
        _ledgers.Values.OrderBy(ledger => ledger.Player.Value).ToImmutableArray(),
        _known.OrderBy(pair => pair.Key.Value).Select(pair =>
            new ResourceDiscovery(pair.Key, pair.Value.Order(StringComparer.Ordinal).ToImmutableArray())).ToImmutableArray());

    public void Restore(LogisticsCheckpoint saved, long tick)
    {
        foreach (var id in _trucks.Keys.Where(id => _combat.Health[id] <= 0).ToArray())
            _trucks.Remove(id);
        _resources.Restore(saved.Nodes);
        if (saved.Discovery.IsDefault || saved.Discovery.Length != _known.Count)
            throw new InvalidDataException("Invalid resource discovery.");
        var discoveredPlayers = new HashSet<PlayerId>();
        foreach (var discovery in saved.Discovery)
        {
            if (discovery is null || !_known.TryGetValue(discovery.Player, out var known) || discovery.Nodes.IsDefault
                || !discoveredPlayers.Add(discovery.Player)
                || discovery.Nodes.Any(node => node is null || !_resources.Contains(node) || !known.Add(node)))
                throw new InvalidDataException("Invalid resource discovery.");
        }
        if (saved.Trucks.IsDefault || saved.Ledgers.IsDefault || saved.Ledgers.Length != _ledgers.Count
            || saved.Trucks.Length != _trucks.Count)
            throw new InvalidDataException("Incomplete logistics checkpoint.");
        var ids = new HashSet<EntityId>();
        var sources = new HashSet<string>(StringComparer.Ordinal);
        var depots = new HashSet<EntityId>();
        foreach (var truck in saved.Trucks)
        {
            if (truck is null || !_trucks.ContainsKey(truck.Truck) || !ids.Add(truck.Truck)
                || !Enum.IsDefined(truck.Phase) || truck.Cargo < 0 || truck.Cargo > _rules.CargoCapacity
                || truck.Reserved < 0 || truck.Reserved > _rules.CargoCapacity
                || truck.RemainingTicks < 0 || truck.RetryTick < 0 || truck.RetryTick > tick + 60
                || truck.CycleTick < 0 || truck.CycleTick > tick
                || truck.Assignment?.PreferredSource is { } preference && !_resources.Contains(preference)
                || !ValidatePhase(truck, sources, depots))
                throw new InvalidDataException("Invalid saved truck state.");
            _trucks[truck.Truck] = truck;
        }
        var players = new HashSet<PlayerId>();
        var totalInitial = _world.Resources.Sum(node => (long)node.InitialStock);
        foreach (var ledger in saved.Ledgers)
        {
            if (ledger is null || !_ledgers.ContainsKey(ledger.Player) || !players.Add(ledger.Player)
                || ledger.Delivered < 0 || ledger.Delivered > totalInitial || ledger.Lost < 0 || ledger.Lost > totalInitial
                || ledger.Failed < 0 || ledger.Deliveries < 0 || ledger.CycleTicks < 0 || ledger.IdleTicks < 0
                || ledger.Transactions < 0 || ledger.RouteRequests < 0)
                throw new InvalidDataException("Invalid logistics ledger.");
            _ledgers[ledger.Player] = ledger;
        }
        if (saved.Nodes.Any(node => node.Reserved != saved.Trucks.Where(truck => truck.Source == node.Id).Sum(truck => (long)truck.Reserved))
            || totalInitial != saved.Nodes.Sum(node => (long)node.Available + node.Reserved)
                + saved.Trucks.Sum(truck => (long)truck.Cargo) + saved.Ledgers.Sum(ledger => ledger.Delivered + ledger.Lost))
            throw new InvalidDataException("Saved resources do not conserve stock and cargo.");
    }

    private bool ValidatePhase(SupplyTruckState truck, HashSet<string> sources, HashSet<EntityId> depots)
    {
        var collecting = truck.Phase is LogisticsPhase.ToSource or LogisticsPhase.Loading;
        var delivering = truck.Phase is LogisticsPhase.ToDepot or LogisticsPhase.Unloading;
        if ((truck.Assignment is null) != (truck.Phase == LogisticsPhase.Idle)
            || (collecting ? truck.Source is null || truck.Reserved <= 0 : truck.Source is not null || truck.Reserved != 0)
            || truck.Assignment?.PreferredDepot is { } preferred && (_world.Find(preferred) is not Building { Kind: BuildingKind.SupplyCenter } depot
                || depot.Owner != _world.Find(truck.Truck)!.Owner)
            || delivering != truck.Depot.HasValue
            || (collecting || delivering) != truck.Dock.HasValue
            || collecting && truck.Cargo != 0 || delivering && truck.Cargo <= 0)
            return false;
        var owner = _world.Find(truck.Truck)!.Owner!.Value;
        if (collecting && (!_known[owner].Contains(truck.Source!) || !sources.Add(truck.Source!)
            || _world.Resources.FirstOrDefault(node => node.Id == truck.Source) is not { } source
            || !Points(source.Position, source.InteractionRadius).Contains(truck.Dock!.Value)))
            return false;
        if (delivering && (!ValidDepot(owner, truck.Depot!.Value) || !depots.Add(truck.Depot.Value)
            || !Points(_world.Find(truck.Depot.Value)!.Position, 13).Contains(truck.Dock!.Value)))
            return false;
        if (truck.Phase is LogisticsPhase.Loading or LogisticsPhase.Unloading
            && Distance(_movement.Positions[truck.Truck], truck.Dock!.Value) > 0.16f)
            return false;
        return (truck.Phase switch
            {
                LogisticsPhase.Loading => truck.RemainingTicks > 0 && truck.RemainingTicks <= _rules.LoadingTicks,
                LogisticsPhase.Unloading => truck.RemainingTicks > 0 && truck.RemainingTicks <= _rules.UnloadingTicks,
                _ => truck.RemainingTicks == 0
            });
    }
}
