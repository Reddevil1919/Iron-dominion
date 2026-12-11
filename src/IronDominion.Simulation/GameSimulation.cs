using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

public sealed partial class GameSimulation : IGameSimulation
{
    public MovementMetrics MovementMetrics => _movement?.Metrics ?? default;

    public CombatMetrics CombatMetrics => _combat?.Metrics ?? default;

    public const int TicksPerSecond = GameConfiguration.FixedTickRate;

    private readonly PriorityQueue<GameCommand, (long Tick, int Player, long Sequence)> _pending = new();
    private readonly HashSet<(PlayerId Player, long Sequence)> _scheduledSequences = new();
    private readonly WorldEntities _entities;
    private readonly CommandValidator _validator;
    private readonly UnitMovement? _movement;
    private readonly UnitCombat? _combat;
    private readonly UnitRepairs? _repairs;
    private readonly WorkshopResearch? _research;
    private readonly PowerSystem? _power;
    private readonly LogisticsSystem? _logistics;
    private readonly UnitProduction? _production;
    private readonly BuildingConstruction? _construction;
    private readonly PlayerEconomy? _economy;
    private readonly SectorControl? _sectorControl;
    private readonly ImmutableArray<SectorState> _initialSectors;
    private readonly IReadOnlyDictionary<UnitKind, UnitDefinition> _unitDefinitions =
        ImmutableDictionary<UnitKind, UnitDefinition>.Empty;
    private readonly bool _hasHeadquartersVictory;
    private ImmutableDictionary<EntityId, Unit> _units;
    private readonly ImmutableDictionary<EntityId, int> _initialHealth;
    private readonly ImmutableDictionary<EntityId, SimVector> _initialPositions;

    public GameSimulation() : this(new WorldEntities([]))
    {
    }

    public GameSimulation(WorldEntities entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        _entities = entities.Copy();
        _validator = new CommandValidator(_entities, null);
        _initialPositions = _entities.Units.ToImmutableDictionary(unit => unit.Id, unit => unit.Position);
        _initialHealth = UnitCombat.InitialHealth(_entities);
        _initialSectors = _entities.Sectors.OrderBy(sector => sector.Id.Value)
            .Select(sector => new SectorState(sector.Id, sector.Position, sector.Owner, null, 0, false))
            .ToImmutableArray();
        _units = _entities.Units.ToImmutableDictionary(unit => unit.Id);
        World = Snapshot(0);
    }

    public GameSimulation(WorldEntities entities, GameConfiguration configuration, INavigationService navigation)
        : this(entities)
    {
        _validator = new CommandValidator(_entities, configuration);
        _unitDefinitions = configuration.Units.ToDictionary(unit => unit.Kind);
        _movement = new UnitMovement(_entities, configuration, navigation);
    }

    public GameSimulation(WorldEntities entities, GameConfiguration configuration, INavigationService navigation,
        ILineOfSightService sight) : this(entities, configuration, navigation)
    {
        ArgumentNullException.ThrowIfNull(sight);
        _combat = new UnitCombat(_entities, configuration, sight);
        _hasHeadquartersVictory = _entities.Buildings.Any(building => IsHeadquarters(building, new PlayerId(1)))
            && _entities.Buildings.Any(building => IsHeadquarters(building, new PlayerId(2)));
        _sectorControl = new SectorControl(_initialSectors, _entities, configuration);
        _economy = new PlayerEconomy(_entities, configuration, _combat.Health, _initialSectors);
        _research = new WorkshopResearch(_entities, _combat, _economy, configuration.Workshop);
        _repairs = new UnitRepairs(_entities, _movement!, _combat, sight, _research);
        _production = new UnitProduction(_entities, configuration, navigation, _movement!, _combat, _economy);
        _construction = new BuildingConstruction(_entities, configuration, _movement!, _combat, _economy);
        if (configuration.Economic is { } economic)
        {
            _power = new PowerSystem(_entities, _combat, _economy, economic);
            _power.Refresh(0);
            _logistics = new LogisticsSystem(_entities, _movement!, _combat, _economy, economic);
        }
        World = Snapshot(0);
    }

    public AttackApproachMetrics AttackApproachMetrics => _combat?.ApproachMetrics ?? default;
    public PassageMetrics PassageMetrics => _movement?.PassageMetrics ?? default;

    public IReadOnlyWorld World { get; private set; }

    public Building? LivingFriendlyBuilding(PlayerId player, EntityId id) =>
        _entities.Find(id) is Building building && building.Owner == player
            && World.TryGetHitPoints(id, out var hp) && hp > 0 ? building : null;

    public EntityId? ConstructionHeadquarters(PlayerId player) => _entities.Buildings
        .Where(building => IsHeadquarters(building, player) && World.TryGetHitPoints(building.Id, out var hp) && hp > 0)
        .OrderBy(building => building.Id.Value).FirstOrDefault()?.Id;

    public CommandResult BuildAvailability(PlayerId player, EntityId? headquarters, BuildingKind kind) =>
        _construction?.Availability(player, headquarters, kind) ?? new(false, "construction_unavailable");

    public bool CanGroundMove(PlayerId player, EntityId id, SimVector destination) =>
        _movement is { } movement && World.LivingUnitOwner(id) == player
        && _entities.Find(id) is Unit unit && !unit.Kind.IsAirborne()
        && movement.CanOccupy(unit, destination) && movement.FindRoute(movement.Positions[id], destination) is not null;

    public bool IsGroundExitWalkable(SimVector exit) => _movement?.FindRoute(exit, exit) is not null;

    public CommandResult CheckBuild(BuildCommand order) =>
        _construction?.Check(order) ?? new(false, "construction_unavailable");

    public void SyncConstructionNavigation(bool replan = true)
    {
        if (_movement is not null && _construction is not null)
            _movement.UpdateConstructionObstacles(_construction, replan);
    }

    public PlayerObservation Observe(PlayerId player)
    {
        var units = _entities.Units.Where(unit => World.LivingUnitOwner(unit.Id) == player)
            .OrderBy(unit => unit.Id.Value)
            .Select(unit =>
            {
                World.TryGetUnitPosition(unit.Id, out var position);
                return new FriendlyUnit(unit.Id, unit.Kind, position, _movement?.IsMoving(unit.Id) == true,
                    unit.AltitudeAt(World.Tick), _unitDefinitions.GetValueOrDefault(unit.Kind)?.VisionRangeMeters,
                    _movement?.RouteDestination(unit.Id), _logistics is null ? null : World.FocusedTarget(unit.Id));
            }).ToImmutableArray();
        var buildings = _entities.Buildings.Where(building => building.Owner == player
                && World.TryGetHitPoints(building.Id, out var hp) && hp > 0)
            .OrderBy(building => building.Id.Value)
            .Select(building => new FriendlyBuilding(building.Id, building.Kind, building.Position,
                _logistics is not null && building.Kind == BuildingKind.Headquarters ? UnitKind.ConstructionBulldozer
                    : _logistics is not null && building.Kind == BuildingKind.SupplyCenter ? UnitKind.SupplyTruck : building.TrainedUnitKind,
                building.ProductionExit, World.TrainingQueue(building.Id).Count > 0, World.RallyPoint(building.Id)))
            .ToImmutableArray();
        var contacts = _combat is not null && _movement is not null
            ? _combat.ObserveEnemies(player, _movement.Positions, World.Tick)
            : [];
        var sectors = World.Sectors.Select(sector => new SectorSite(sector.Id, sector.Position, sector.Owner))
            .ToImmutableArray();
        var zone = _entities.Construction?.Zones.TryGetValue(player, out var bounds) == true
            ? (ConstructionBounds?)bounds : null;
        var pending = World.ConstructionSites.Where(site => site.Placement.Owner == player)
            .Select(site => site.Placement.Kind).ToImmutableArray();
        return new PlayerObservation(World.Tick, player, World.Credits(player), units, buildings, contacts, sectors, zone, pending, _logistics is not null && _economy!.Credits.ContainsKey(player)
            ? _logistics.Observe(player, _power!.Balance(player), _construction!.IdleBuilders(player)) : null,
            _logistics is null ? null : _entities.Construction?.Bounds);
    }

    public void Schedule(GameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (World.Result != MatchResult.Running)
            return;

        if (command.ExecuteAtTick <= World.Tick)
            throw new ArgumentOutOfRangeException(nameof(command), "Commands must be scheduled for a future tick.");
        if (command.Player.Value <= 0 || command.Sequence <= 0)
            throw new ArgumentOutOfRangeException(nameof(command), "Player IDs and sequence numbers must be positive.");
        if (!_scheduledSequences.Add((command.Player, command.Sequence)))
            throw new ArgumentException("This sequence number is already scheduled for this player.", nameof(command));

        _pending.Enqueue(command, (command.ExecuteAtTick, command.Player.Value, command.Sequence));
    }

    public IReadOnlyList<IGameEvent> Tick()
    {
        if (World.Result != MatchResult.Running)
            return [];

        SyncConstructionNavigation();
        var tick = checked(World.Tick + 1);
        _movement?.BeginFormationTick(tick);
        List<IGameEvent>? events = null;
        var startingBalances = _economy?.Credits ?? ImmutableDictionary<PlayerId, int>.Empty;
        while (_pending.TryPeek(out var command, out var priority) && priority.Tick == tick)
        {
            _pending.Dequeue();
            events ??= new List<IGameEvent>();
            var result = command switch
            {
                CancelTrainingCommand cancel => _production?.Cancel(cancel) ?? new(false, "production_unavailable"),
                SetRallyPointCommand rally => _production?.SetRally(rally) ?? new(false, "production_unavailable"),
                LogisticsOrder logistics => _logistics?.Order(logistics, tick, events) ?? new(false, "logistics_unavailable"),
                SiteOrder site => _construction?.Order(site) ?? new(false, "construction_unavailable"),
                BuildCommand build => _construction?.Order(build) ?? new(false, "construction_unavailable"),
                ResearchWorkshopCommand research => _research?.Order(research) ?? new(false, "research_unavailable"),
                _ => _validator.Validate(command, _combat?.Health ?? _initialHealth)
            };
            if (result.Accepted && _movement is not null)
            {
                if (command is LogisticsOrder logistics)
                    _movement.CancelRally(logistics.Truck);
                if (command is BuildCommand or SiteOrder)
                    SyncConstructionNavigation();
                else if (command is MoveCommand move)
                {
                    result = _movement.Plan(move);
                    if (result.Accepted)
                    {
                        IReadOnlyList<EntityId> accepted = result.Formation is { } formation
                            ? formation.Actors.Where(actor => actor.Status == MoveActorStatus.Accepted).Select(actor => actor.Actor).ToArray()
                            : move.Units;
                        _combat?.CancelOrders(accepted);
                        _repairs?.Cancel(accepted);
                        if (_logistics is not null)
                            foreach (var actor in accepted)
                            {
                                _logistics.Override(actor, tick, events);
                                _construction!.DetachBuilder(actor);
                            }
                    }
                }
                else if (command is HoldPositionCommand hold)
                {
                    _movement.Stop(hold.Units);
                    foreach (var id in hold.Units)
                    {
                        _movement.CancelPendingMove(id);
                        _logistics?.Override(id, tick, events);
                        _construction?.DetachBuilder(id);
                    }
                    _combat?.CancelOrders(hold.Units);
                    _repairs?.Cancel(hold.Units);
                }
                else if (command is AttackCommand attack && _combat is not null)
                {
                    result = _combat.OrderAttack(attack, _movement, tick);
                }
                else if (command is TrainUnitCommand train && _production is not null)
                {
                    result = _production.Enqueue(train);
                }
                else if (command is RepairCommand repair)
                {
                    result = _repairs?.Order(repair) ?? new(false, "repair_unavailable");
                }
            }

            events.Add(new CommandProcessed(tick, command, result));
        }

        if (_movement is { HasDeferredFormationRequests: true })
        {
            _movement.DrainFormationRequests(tick, resolved =>
            {
                if (resolved.Result.Status == MoveActorStatus.Accepted)
                {
                    _combat?.CancelOrders([resolved.Result.Actor]);
                    _repairs?.Cancel([resolved.Result.Actor]);
                    if (_logistics is not null)
                    {
                        _logistics.Override(resolved.Result.Actor, tick, events ??= []);
                        _construction!.DetachBuilder(resolved.Result.Actor);
                    }
                }
                (events ??= []).Add(resolved);
            });
        }
        if (_combat is not null && _movement is not null)
            _combat.UpdateApproaches(_movement, tick, events ??= []);
        _repairs?.UpdateApproaches(tick);
        _movement?.Advance(_combat, tick);
        if (_combat is not null && _movement is not null)
        {
            events ??= new List<IGameEvent>();
            _combat.Resolve(tick, _movement.Positions, events, _movement);
            if (events.Any(item => item is EntityDestroyed))
                SyncConstructionNavigation();
            if (_power is not null)
            {
                _construction!.AssignBuilders(tick);
                if (ResolveMatchResult() == MatchResult.Running)
                    _construction.Advance(tick, events);
                _power.Refresh(tick, events);
                _logistics!.Advance(tick, events);
            }

            _research?.Advance(tick, events, _power);
            _repairs?.Resolve(tick, events);

            if (_power is null && _construction is { Sites.IsEmpty: false } && ResolveMatchResult() == MatchResult.Running)
                _construction.Advance(tick, events);

            if (_sectorControl is not null && _economy is not null && _production is not null)
            {
                _sectorControl.Advance(tick, _movement.Positions, _combat.Health, events);
                _economy.Accrue(_combat.Health, _sectorControl.Sectors);
                _production.Advance(tick, events, _power);
                _economy.PublishChanges(tick, startingBalances, events);
                foreach (var spawn in events.OfType<UnitSpawned>())
                {
                    _units = _units.Add(spawn.Unit.Id, spawn.Unit);
                    _logistics?.Register(spawn.Unit);
                }
            }
        }

        var resultAtEndOfTick = ResolveMatchResult();
        if (resultAtEndOfTick != MatchResult.Running)
        {
            _pending.Clear();
            _scheduledSequences.Clear();
            _movement?.ClearPendingMoves();
            events ??= new List<IGameEvent>();
            events.Add(new MatchEnded(tick, resultAtEndOfTick));
        }

        World = Snapshot(tick, resultAtEndOfTick);
        return events is not { Count: > 0 } ? Array.Empty<IGameEvent>() : events.AsReadOnly();
    }

    private MatchResult ResolveMatchResult()
    {
        if (_combat is null || !_hasHeadquartersVictory)
            return MatchResult.Running;

        var health = _combat.Health;
        var playerOneAlive = _entities.Buildings.Any(building => IsHeadquarters(building, new PlayerId(1)) && health[building.Id] > 0);
        var playerTwoAlive = _entities.Buildings.Any(building => IsHeadquarters(building, new PlayerId(2)) && health[building.Id] > 0);
        return (playerOneAlive, playerTwoAlive) switch
        {
            (true, true) => MatchResult.Running,
            (true, false) => MatchResult.PlayerOneWon,
            (false, true) => MatchResult.PlayerTwoWon,
            _ => MatchResult.Draw
        };
    }

    private static bool IsHeadquarters(Building building, PlayerId player) =>
        building.Kind == BuildingKind.Headquarters && building.Owner == player;

    private WorldSnapshot Snapshot(long tick, MatchResult result = MatchResult.Running) => new(
        tick, result, _movement?.Positions ?? _initialPositions, _combat?.Health ?? _initialHealth, _units, _entities.CoverZones,
        _combat?.Suppression ?? ImmutableDictionary<EntityId, long>.Empty,
        _combat?.OrderedTargets ?? ImmutableDictionary<EntityId, EntityId>.Empty,
        _economy?.Credits ?? ImmutableDictionary<PlayerId, int>.Empty,
        _economy?.Income ?? ImmutableDictionary<PlayerId, long>.Empty,
        _sectorControl?.Sectors ?? _initialSectors,
        _construction?.Sites ?? [],
        _repairs?.Active ?? ImmutableDictionary<EntityId, EntityId>.Empty,
        _production?.Queues ?? ImmutableDictionary<EntityId, ImmutableList<TrainingOrder>>.Empty,
        _production?.FactorySpawnTicks ?? ImmutableDictionary<EntityId, long>.Empty,
        _production?.Rallies ?? ImmutableDictionary<EntityId, SimVector>.Empty,
        _research?.States ?? ImmutableDictionary<PlayerId, WorkshopResearchState>.Empty);

    private sealed record WorldSnapshot(long Tick, MatchResult Result, ImmutableDictionary<EntityId, SimVector> Positions,
        ImmutableDictionary<EntityId, int> Health, ImmutableDictionary<EntityId, Unit> Units,
        ImmutableArray<CoverZone> CoverZones,
        ImmutableDictionary<EntityId, long> Suppression,
        ImmutableDictionary<EntityId, EntityId> FocusedTargets,
        ImmutableDictionary<PlayerId, int> Balances,
        ImmutableDictionary<PlayerId, long> IncomeRates,
        ImmutableArray<SectorState> Sectors,
        ImmutableArray<ConstructionSite> ConstructionSites,
        ImmutableDictionary<EntityId, EntityId> Repairs,
        ImmutableDictionary<EntityId, ImmutableList<TrainingOrder>> Queues,
        ImmutableDictionary<EntityId, long> FactorySpawnTicks,
        ImmutableDictionary<EntityId, SimVector> RallyPoints,
        ImmutableDictionary<PlayerId, WorkshopResearchState> Research) : IReadOnlyWorld
    {
        public float UnitAltitude(EntityId id) => Units.TryGetValue(id, out var unit) ? unit.AltitudeAt(Tick) : 0;
        public WorkshopResearchState? WorkshopResearch(PlayerId player) => Research.GetValueOrDefault(player);
        public bool TryGetUnitPosition(EntityId id, out SimVector position) => Positions.TryGetValue(id, out position);
        public bool TryGetHitPoints(EntityId id, out int hitPoints) => Health.TryGetValue(id, out hitPoints);
        public PlayerId? LivingUnitOwner(EntityId id) =>
            Health.GetValueOrDefault(id) > 0 && Units.TryGetValue(id, out var unit) ? unit.Owner : null;
        public bool HasCover(EntityId id) =>
            Health.GetValueOrDefault(id) > 0 && Units.TryGetValue(id, out var unit)
            && CoverZone.Protects(CoverZones, unit, Positions[id]);
        public bool IsSuppressed(EntityId id) => Suppression.TryGetValue(id, out var through) && Tick <= through;
        public EntityId? FocusedTarget(EntityId attacker) =>
            FocusedTargets.TryGetValue(attacker, out var target) ? target : null;
        public EntityId? RepairingTank(EntityId engineer) => Repairs.TryGetValue(engineer, out var tank) ? tank : null;
        public int Credits(PlayerId player) => Balances.GetValueOrDefault(player);
        public long IncomePerSecond(PlayerId player) => IncomeRates.GetValueOrDefault(player);
        public SimVector? RallyPoint(EntityId producer) => RallyPoints.TryGetValue(producer, out var point) ? point : null;
        public long? LastTankSpawnTick(EntityId factory) =>
            FactorySpawnTicks.TryGetValue(factory, out var tick) ? tick : null;
        public IReadOnlyList<TrainingOrder> TrainingQueue(EntityId producer) =>
            Queues.GetValueOrDefault(producer, ImmutableList<TrainingOrder>.Empty);
    }
}
