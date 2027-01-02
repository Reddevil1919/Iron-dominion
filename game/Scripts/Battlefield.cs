using System.Diagnostics;
using Godot;
using IronDominion.AI;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Content;
using IronDominion.Infrastructure.Scenarios;
using IronDominion.Infrastructure.Persistence;

namespace IronDominion.Game;

public partial class Battlefield : Node3D
{
    private const int EngineSmokeIntervalTicks = 5;
    private static readonly PlayerId LocalPlayer = new(1);
    private static readonly PlayerId Opponent = new(2);

    [Export] private UnitSelectionController _unitSelection = null!;
    [Export] private Node3D _unitRoot = null!;

    [Export] private NavigationRegion3D _navigationRegion = null!;

    private readonly List<UnitView> _views = new();
    private readonly Dictionary<EntityId, HealthBar> _healthBars = new();
    private readonly Dictionary<EntityId, StaticBody3D> _buildings = new();
    private readonly Dictionary<StaticBody3D, EntityId> _enemyBuildings = new();
    private readonly Dictionary<PlayerId, StandardMaterial3D> _teamMaterials = new();
    private readonly Dictionary<PlayerId, UnitArt> _unitArt = new();
    private readonly HashSet<EntityId> _visibleLosses = new();
    private ProductionPanel? _productionPanel;
    private SectorBoard? _sectorBoard;
    private SelectionPanel? _selectionPanel;
    private BattlefieldFeedback? _feedback;
    private FormationFeedback? _formationFeedback;
    private BattlefieldAudio? _audio;
    private BattlefieldContactShadows? _contactShadows;
    private BattlefieldFog? _fog;
    private BattlefieldCasualties? _casualties;
    private MatchMenu? _matchMenu;
    private GameSession? _session;
    private TacticalHudMetrics? _uiMetrics;
    private InterfaceSettings? _interfaceSettings;
    private static SkirmishChoice? _chosenSkirmish;
    private SkirmishChoice? _launchChoice;
    private BattlefieldBenchmark? _benchmark;
    private BattlefieldNavigation? _navigation;
    private EnemyCommander? _enemyCommander;
    private PlayerCommands? _enemyCommands;
#if DEBUG
    private EnemyCommander? _testLocalCommander;
    private readonly Dictionary<string, int> _testRejected = [];
#endif

    public override void _Ready()
    {
        var loading = Stopwatch.GetTimestamp();
        try
        {
            var args = OS.GetCmdlineUserArgs();
            _launchChoice = _chosenSkirmish;
            var profileIndex = Array.IndexOf(args, "--profile");
            var profile = profileIndex < 0 ? (args.Contains("--advanced-combat") ? "combat" : "legacy")
                : profileIndex + 1 < args.Length ? args[profileIndex + 1] : "";
            profile = _launchChoice?.Profile ?? profile;
            if (profile is not ("legacy" or "combat" or "economy"))
                throw new InvalidDataException("Expected --profile legacy, combat, or economy.");
            var advanced = profile != "legacy";
            var economic = profile == "economy";
            var content = economic ? ContentLoader.LoadEconomic() : advanced ? ContentLoader.LoadAdvanced() : ContentLoader.LoadDefault();
            var benchmark = BenchmarkOptions.Parse(args);
            if (economic && benchmark is not null)
                throw new InvalidDataException("Use the dedicated logistics workloads to benchmark the economic profile.");
            var formations = advanced && benchmark is null ? MovementContentLoader.Load(content) : null;
            var configuration = LegacyContentAdapter.ToGameConfiguration(content, formations,
                economic ? EconomicContentLoader.Load(content) : null);
            Engine.PhysicsTicksPerSecond = configuration.TickRate;
            var selectedScenario = advanced && !args.Contains("--scenario") && !args.Contains("--benchmark")
                ? economic ? ScenarioLoader.EconomicId : ScenarioLoader.DesertId : SelectScenario(args);
            selectedScenario = _launchChoice?.Scenario ?? selectedScenario;
            var scenario = ScenarioLoader.LoadBuiltIn(content).Get(selectedScenario);
            if (economic != (scenario.Id == ScenarioLoader.EconomicId))
                throw new InvalidDataException("Desert Supply requires the economy profile and is its only supported map.");
            if (benchmark is not null && scenario.Id != ScenarioLoader.DepotId)
                throw new InvalidDataException("The benchmark profiles run on Logistics Depot.");
            if (advanced && benchmark is { V2: false })
                throw new InvalidDataException("Advanced combat benchmarks require --v2-baseline.");
            _graphics = new GraphicsSettings(GetWindow(), ApplyGraphics);
            _graphics.Restore(args);
            BuildScenarioGeometry(scenario);
            SetUpUnits(configuration, content, scenario, benchmark);
            if (_benchmark is { } metrics)
            {
                metrics.Graphics = GetGraphicsDiagnostics;
                metrics.SceneLoadMs = Stopwatch.GetElapsedTime(loading).TotalMilliseconds;
            }
        }
        catch (InvalidDataException exception)
        {
            GD.PushError(exception.Message);
            SetPhysicsProcess(false);
            SetProcess(false);
            GetTree().Quit(1);
        }
    }

    private void SetUpUnits(GameConfiguration configuration, ContentRegistry content, ScenarioDefinition scenario,
        BenchmarkOptions? benchmark)
    {
        var economic = configuration.Economic is not null;
        var isDepot = scenario.Id == ScenarioLoader.DepotId;
        _buildingArt.DesertKitEnabled = economic;
        var advanced = configuration.Combat is not null;
        var benchmarkUnits = benchmark is null ? null : BattlefieldBenchmark.CreateRoster(benchmark, LocalPlayer, Opponent, advanced);
        var legacyMap = isDepot ? WorldFactory.Create(scenario, content, legacyDepot: true, benchmarkUnits) : null;
        var world = benchmark is { Depot: false } ? legacyMap! : WorldFactory.Create(scenario, content, benchmarkUnits: benchmarkUnits);
        if (benchmark is not null)
            _benchmark = new BattlefieldBenchmark(benchmark, benchmarkUnits!, advanced);
        _teamMaterials.Add(LocalPlayer, new StandardMaterial3D { AlbedoColor = new Color("3da9fc") });
        _teamMaterials.Add(Opponent, new StandardMaterial3D { AlbedoColor = new Color("f7793c") });
        foreach (var (player, material) in _teamMaterials)
            _unitArt.Add(player, new UnitArt(material.AlbedoColor, player == LocalPlayer, economic));
        foreach (var unit in world.Units)
            AddUnitView(unit);

        _buildingDefinitions = configuration.Buildings.ToDictionary(definition => definition.Kind);
        foreach (var item in scenario.Buildings)
        {
            var id = new EntityId(item.Id);
            var kind = WorldFactory.BuildingKindOf(item.ContentId);
            if (item.IsStartingFactory)
            {
                _startingFactories.Add(id, item);
                continue;
            }
            AddAuthoredBuilding(item, (Building)world.Find(id)!, _buildingDefinitions[kind]);
        }

        var canvas = GetNode("SelectionLayer");
        if (economic)
            canvas.AddChild(new CommandHud { Name = "CommandChrome" });
        var sectorBoard = new SectorBoard(GetNode<Node3D>("Sectors"), scenario.Sectors, canvas, configuration, _teamMaterials);
        _sectorBoard = sectorBoard;
        var parcels = GetNode<Node3D>("CoverZones").GetChildren().OfType<MeshInstance3D>().ToArray();
        var ground = GetNode<StaticBody3D>("Terrain");
        var groundCollision = ground.GetNode<CollisionShape3D>("GroundCollision");
        var floor = BattlefieldNavigation.BoxBounds(groundCollision);
        _constructionGround = floor.End.Y;
        var completed = benchmark is { Depot: true } ? DepotBenchmarkScenario.Buildings(benchmark.Units, _buildingDefinitions) : [];
        var blockers = _buildings.Values.Select(body => body.GetNode<CollisionShape3D>("Collision"))
            .Concat(scenario.Obstacles.Select(obstacle => GetNode<CollisionShape3D>($"{obstacle.NodeName}/Collision"))).ToArray();
        var navigation = new BattlefieldNavigation(_navigationRegion, groundCollision, blockers, scenario.Navigation.Clearance);
        _navigation = navigation;
        foreach (var factory in world.Buildings.Where(building => _startingFactories.ContainsKey(building.Id)))
            AddStartingFactory(factory.Id, factory.HitPoints);
        foreach (var building in completed)
            AddConstructedBuilding(building.Id, building.Placement!, building.HitPoints);
        var sight = new BattlefieldSight(GetWorld3D(), _buildings);
        var fog = new BattlefieldFog(this, BattlefieldNavigation.BoxBounds(groundCollision), sight, feather: !isDepot);
        _fog = fog;
        if (isDepot)
            BattlefieldArt.Decorate(this, fog.SceneryMaterial);
        else
            foreach (var obstacle in scenario.Obstacles)
                GetNode<MeshInstance3D>($"{obstacle.NodeName}/Mesh").MaterialOverride = fog.SceneryMaterial;
        SetUpGraphics(scenario);
        _contactShadows = new BattlefieldContactShadows(this, BattlefieldNavigation.BoxBounds(groundCollision).End.Y);
        var session = new GameSession(world, configuration, navigation, sight);
        if (!isDepot)
            session.SyncRestoredConstructionNavigation();
        if (benchmark is { Depot: true })
        {
            NavigationServer3D.MapSetUseAsyncIterations(_navigationRegion.GetNavigationMap(), false);
            session = DepotBenchmarkScenario.Start(session, world, configuration, navigation, sight, completed);
            DepotBenchmarkScenario.SetCamera(GetNode<Node3D>("CameraRig"), GetViewport().GetCamera3D());
            _healthBars[DepotBenchmarkScenario.Tank].SetHitPoints(120);
        }
        _session = session;
        var menuLayer = new CanvasLayer { Name = "MatchMenuLayer", Layer = 2, ProcessMode = ProcessModeEnum.Always };
        var menu = new MatchMenu { Name = "MatchMenu" };
        menu.Initialize(session, LocalPlayer);
        if (benchmark is null)
        {
            var choice = new SkirmishChoice(economic ? "economy" : advanced ? "combat" : "legacy", scenario.Id);
            var slot = SaveSlot(choice);
            var save = new MatchSaveFile(ProjectSettings.GlobalizePath(slot), isDepot ? "battlefield-1" : scenario.Id,
                configuration, new ScenarioSaveIdentity(scenario.Version, scenario.Fingerprint), allowLegacyScenario: isDepot && scenario.Version == 1);
            menu.EnablePersistence(() => SaveMatch(save, fog),
                () => LoadMatch(save, world, legacyMap, configuration, navigation, sight, fog), () => save.Exists);
            _interfaceSettings = new InterfaceSettings(GetWindow());
            _interfaceSettings.Restore();
            GetWindow().SizeChanged += _interfaceSettings.Apply;
            menu.EnableSetup(choice, candidate => Godot.FileAccess.FileExists(SaveSlot(candidate)),
                candidate => _chosenSkirmish = candidate, _interfaceSettings, _graphics);
        }
        if (benchmark is null)
        {
            _audio = new BattlefieldAudio(this, GetNode<Camera3D>("CameraRig/OverviewCamera"));
            menu.EnableAudio(_audio.SetEffectsLevel, _audio.SetAmbienceLevel);
            _audio.SetEffectsLevel(_interfaceSettings?.Effects ?? 1);
            _audio.SetAmbienceLevel(_interfaceSettings?.Ambience ?? 1);
        }
        _matchMenu = menu;
        AddChild(menuLayer);
        menuLayer.AddChild(menu);
        if (_launchChoice is { Resume: true } resume)
        {
            _chosenSkirmish = resume with { Resume = false };
            menu.ResumeAtStartup();
        }

        if (benchmark is null && (!OS.IsDebugBuild() || !OS.GetCmdlineUserArgs().Contains("--passive-opponent")))
        {
            _enemyCommander = new EnemyCommander(configuration);
            _enemyCommands = session.Commands.ForPlayer(Opponent);
        }
#if DEBUG
        if (economic && OS.GetCmdlineUserArgs().Contains("--validation-duel"))
        {
            _testLocalCommander = new EnemyCommander(configuration);
            var args = OS.GetCmdlineUserArgs();
            var opening = Array.IndexOf(args, "--g1-opening");
            var seed = Array.IndexOf(args, "--g1-seed");
            if (opening >= 0 && opening + 1 < args.Length && seed >= 0 && seed + 1 < args.Length
                && int.TryParse(args[seed + 1], out var value) && value > 0)
                _gateProbe = new GateProbe(args[opening + 1], value, configuration.Workshop.Cost);
        }
#endif
        var selection = new UnitSelection(LocalPlayer, id => _session!.World.LivingUnitOwner(id));
        if (benchmark is { Ui: true })
        {
            _uiMetrics = _benchmark!.HudMetrics;
            selection.Select(_views.Where(view => view.Player == LocalPlayer).Take(40).Select(view => view.Id));
            session.Commands.ScheduleBuild(LocalPlayer, new EntityId(7), BuildingKind.ResearchCenter, new SimVector(-48, -14), 1);
        }
        var surfaces = new DepotImpactSurfaces(ground.GetNode<MeshInstance3D>("GroundMesh"), parcels);
        var feedback = new BattlefieldFeedback(this, canvas, surfaces, _audio, () => _graphics.Quality.Effects);
        _feedback = feedback;
        if (configuration.Formations is not null)
            _formationFeedback = new FormationFeedback(this, canvas, economic);
        _selectionPanel = new SelectionPanel(canvas, selection, configuration, _unitSelection);
        _unitSelection.Initialize(selection, _views, ground, GetNode<RtsCamera>("CameraRig"),
            (selected, destination, attackMove) =>
            {
                if (attackMove)
                    _session!.Commands.ScheduleAttackMove(LocalPlayer, selected, destination, formation: _formationFeedback?.Choice);
                else
                    _session!.Commands.ScheduleMove(LocalPlayer, selected, destination, formation: _formationFeedback?.Choice);
            },
            selected => _session!.Commands.ScheduleHoldPosition(LocalPlayer, selected),
            actor => actor switch
            {
                UnitView view when view.Player == Opponent && (advanced || !view.Kind.IsAirborne()) && fog.VisibleActors.Contains(view.Id) => view.Id,
                StaticBody3D body when _enemyBuildings.TryGetValue(body, out var id)
                    && fog.VisibleActors.Contains(id) => id,
                _ => null
            },
            (selected, target) => _session!.Commands.ScheduleAttack(LocalPlayer, selected, target),
            (selected, target) => _session!.Commands.ScheduleRepair(LocalPlayer, selected, target),
            reason => feedback.Reject(reason, _session!.World.Tick),
            actor =>
            {
                if (economic && SelectEconomicActor(actor))
                {
                    _productionPanel?.Select(null, _session!.World);
                    return true;
                }
                var building = actor is StaticBody3D body
                    ? _session!.LivingFriendlyBuilding(LocalPlayer, _buildings.FirstOrDefault(entry => entry.Value == body).Key)
                    : null;
                _productionPanel?.Select(building, _session!.World);
                return building is not null;
            }, configuration.Combat, configuration.Formations is not null, economic ? OrderEconomicTarget : null);
        if (advanced && !economic)
        {
            var modeLabel = HudStyle.Label("CombatProfile", 12, HudStyle.Amber);
            modeLabel.Text = economic ? "DESERT SUPPLY" : "ADVANCED COMBAT";
            modeLabel.Position = economic ? new Vector2(256, 46) : new Vector2(24, 16);
            canvas.AddChild(modeLabel);
        }
        if (economic)
            SetUpEconomy(canvas, scenario, selection);
        _productionPanel = new ProductionPanel(canvas, LocalPlayer, configuration,
            (producer, kind) => _session!.Commands.ScheduleTraining(LocalPlayer, producer, kind),
            center => _session!.Commands.ScheduleWorkshopResearch(LocalPlayer, center),
            (producer, order) => _session!.Commands.ScheduleTrainingCancellation(LocalPlayer, producer, order),
            producer => BeginRally(producer),
            producer => _session!.Commands.ScheduleRally(LocalPlayer, producer, default, clear: true),
            tacticalLayout: benchmark is null);
        if (benchmark is null)
        {
            var constructionMenu = new ConstructionMenu { Name = "ConstructionMenu" };
            constructionMenu.Initialize(canvas, this, configuration, LocalPlayer, _constructionGround, _buildingArt,
                () => _session!, () =>
                {
                    CancelRally();
                    _unitSelection.CancelConstructionInput();
                    _productionPanel.Select(null, _session!.World);
                });
            AddChild(constructionMenu);
            _constructionMenu = constructionMenu;
            menu.CloseConstruction = () => constructionMenu.Cancel() || CancelRally() || _unitSelection.CancelArmedOrder();
            _unitSelection.GroundAction = TrySetRally;
            _unitSelection.GroundActionArmed = () => _rallyProducer.HasValue && !constructionMenu.IsPlacing;
        }
        if (benchmark is null || benchmark.Ui)
            SetUpTacticalHud(canvas, scenario, selection, economic);
        _productionPanel.Update(session.World);
        sectorBoard.Update(session.World, fog.CanSeeGround);
        UpdateActorVisibility(fog.VisibleActors);
        UpdateUnitViews(session.World);
    }

#if DEBUG
    public long GetValidationTick() => _session!.World.Tick;
    public int GetValidationOutcome() => (int)_session!.World.Result;
    public string GetValidationRejections() => string.Join(", ", _testRejected.OrderBy(item => item.Key)
        .Select(item => $"{item.Key}={item.Value}"));
#endif

    private void AddUnitView(Unit unit)
    {
        var view = UnitView.Create(unit, _unitArt[unit.Owner!.Value]);
        _unitRoot.AddChild(view);
        if (_graphicsLevel >= 0)
            view.SetVisualLod(_graphicsLevel);
        view.ResetPhysicsInterpolation();
        _views.Add(view);
        var abrams = unit.Kind == UnitKind.Tank && VisualAssetRegistry.Tank.Belts is not null;
        var height = abrams ? 4.55f : unit.Kind.IsAirborne() ? 3.8f : 3.35f;
        _healthBars.Add(unit.Id, new HealthBar(view, unit.HitPoints, height, abrams ? 0.066f : 0.085f));
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_session is not { } session || _fog is not { } fog)
            return;

        _benchmark?.ScheduleOrders(session);
        var startedAt = _benchmark is null ? 0 : Stopwatch.GetTimestamp();
        var events = session.AdvanceOneTick();
        _benchmark?.RecordTick(startedAt, events, session.World, session.CombatMetrics);
        if (session.World.Result == MatchResult.Running
            && _enemyCommander is { } commander && _enemyCommands is { } commands
            && EnemyCommander.IsDecisionTick(session.World.Tick))
        {
            commander.Plan(session.Observe(Opponent), commands);
        }

#if DEBUG
        if (_testLocalCommander is not null && EnemyCommander.IsDecisionTick(session.World.Tick))
        {
            var local = session.Observe(LocalPlayer);
            if (!TryGateOpening(session, local))
                _testLocalCommander.Plan(local, session.Commands.ForPlayer(LocalPlayer));
        }
        RunGateProbe(session, events);
        if (_testLocalCommander is not null)
            foreach (var order in events.OfType<CommandProcessed>().Where(order => !order.Result.Accepted))
            {
                var code = order.Result.RejectionCode ?? "unknown";
                _testRejected[code] = _testRejected.GetValueOrDefault(code) + 1;
            }
#endif
        _visibleLosses.Clear();
        foreach (var gameEvent in events)
            if (gameEvent is EntityDestroyed loss && fog.VisibleActors.Contains(loss.Entity))
                _visibleLosses.Add(loss.Entity);

        var observation = session.Observe(LocalPlayer);
        fog.Update(observation);
        var visibleActors = fog.VisibleActors;
        UpdateEconomy(observation, fog);
        var destroyed = false;
        foreach (var gameEvent in events)
        {
            if (gameEvent is CommandProcessed order)
            {
                if (order.Result.Formation is { } plan)
                {
                    ClearFormationAim(plan.Actors.Where(actor => actor.Status == MoveActorStatus.Accepted).Select(actor => actor.Actor));
                    if (order.Command.Player == LocalPlayer)
                    {
                        _formationFeedback?.Show(plan, order.Tick);
                        var accepted = plan.Actors.Count(actor => actor.Status == MoveActorStatus.Accepted);
                        var deferred = plan.Actors.Count(actor => actor.Status == MoveActorStatus.Deferred);
                        _feedback?.ShowNotice($"{accepted} moving · {plan.Actors.Length - accepted - deferred} blocked · {deferred} pending", order.Tick);
                    }
                }
                else if (order.Result.Accepted)
                    ClearReplacedTankTargets(order.Command);
                else if (order.Command.Player == LocalPlayer)
                    _feedback?.Reject(order.Result.RejectionCode, order.Tick);
            }
            if (gameEvent is FormationResolved resolved)
            {
                if (resolved.Result.Status == MoveActorStatus.Accepted)
                    ClearFormationAim([resolved.Result.Actor]);
                else if (resolved.Player == LocalPlayer)
                    _feedback?.Reject(resolved.Result.Reason, resolved.Tick);
            }
            if (gameEvent is FiringPositionUnavailable failed && failed.Player == LocalPlayer)
                _feedback?.Reject("no_firing_position", failed.Tick);
            if (gameEvent is PowerChanged power && power.Player == LocalPlayer)
                _feedback?.ShowNotice(power.Power.Deficit ? "Low power · training and research at half speed" : "Power restored", power.Tick);
            if (gameEvent is ResourceTransaction transaction)
                PresentResourceTransaction(transaction, visibleActors);
            if (gameEvent is WorkshopResearchInterrupted interrupted && interrupted.Player == LocalPlayer)
                _feedback?.ShowNotice("Research paused. Select another research center to resume for free.", interrupted.Tick);
            if (gameEvent is ShotFired shot
                && (visibleActors.Contains(shot.Attacker) || _visibleLosses.Contains(shot.Attacker))
                && (visibleActors.Contains(shot.Target) || _visibleLosses.Contains(shot.Target))
                && FindActorPosition(shot.Attacker, session.World) is { } origin
                && FindActorPosition(shot.Target, session.World) is { } target
                && _views.Find(view => view.Id == shot.Attacker) is { } attacker)
            {
                attacker.PlayShot(origin, target, shot.Target);
                var impact = ResolveShotSurface(shot.Target, target);
                _feedback?.Fire(shot, attacker, impact,
                    _visibleLosses.Contains(shot.Attacker), _visibleLosses.Contains(shot.Target));
            }
            if (gameEvent is WeaponFired weapon
                && (visibleActors.Contains(weapon.Attacker) || _visibleLosses.Contains(weapon.Attacker))
                && (visibleActors.Contains(weapon.Target) || _visibleLosses.Contains(weapon.Target))
                && _views.Find(view => view.Id == weapon.Attacker) is { } firing)
            {
                var muzzlePosition = new Vector3(weapon.Origin.X, session.World.UnitAltitude(firing.Id), weapon.Origin.Z);
                var aim = new Vector3(weapon.Aim.X, weapon.TargetAltitude, weapon.Aim.Z);
                if (firing.Kind != UnitKind.Tank || weapon.DamageType == DamageType.Cannon)
                    firing.PlayShot(muzzlePosition, aim, weapon.Target);
                _feedback?.FireWeapon(weapon, firing, ResolveShotSurface(weapon.Target, aim),
                    _visibleLosses.Contains(weapon.Attacker), _visibleLosses.Contains(weapon.Target));
            }
            if (gameEvent is ProjectileImpacted impactEvent)
            {
                var site = new Vector3(impactEvent.Position.X, impactEvent.Altitude, impactEvent.Position.Z);
                if (fog.CanSeeEffect(impactEvent.Position, impactEvent.Altitude, observation))
                    _feedback?.ProjectileImpact(impactEvent, site);
            }
            if (gameEvent is EntityDamaged damage && _healthBars.TryGetValue(damage.Entity, out var bar))
                bar.SetHitPoints(damage.RemainingHitPoints);
            if (gameEvent is TankRepaired repair)
            {
                if (_healthBars.TryGetValue(repair.Tank, out var restoredBar))
                    restoredBar.SetHitPoints(repair.RemainingHitPoints);
                if (visibleActors.Contains(repair.Engineer) && visibleActors.Contains(repair.Tank)
                    && _views.Find(view => view.Id == repair.Engineer) is { } engineer
                    && _views.Find(view => view.Id == repair.Tank)?.ArmorMesh is { } armor)
                {
                    var contact = engineer.WeldContact(armor, repair.Tick);
                    if (engineer.TorchAt(contact.Point))
                        _feedback?.Weld(repair, contact);
                }
            }
            if (gameEvent is UnitSpawned spawn)
                AddUnitView(spawn.Unit);
            if (gameEvent is BuildingCompleted complete)
                AddConstructedBuilding(complete.Building.Id, complete.Building.Placement!, complete.Building.HitPoints);
            if (gameEvent is EntityDestroyed death)
            {
                DestroyView(death.Entity, death.Tick);
                destroyed = true;
            }
        }

        if (destroyed)
            _unitSelection.RefreshSelection();

        UpdateTacticalHud(observation, fog, events);
        UpdateConstructionSites(session.World, fog);
        UpdateBuildingProduction(session.World);
        _constructionMenu?.Update(events);
        _productionPanel?.Update(session.World, observation.Economy?.Power);
        _sectorBoard?.Update(session.World, fog.CanSeeGround);
        var selectionStartedAt = _uiMetrics is null ? 0 : Stopwatch.GetTimestamp();
        _selectionPanel?.Update(session.World, _views, observation);
        _uiMetrics?.AddSelection(selectionStartedAt);
        UpdateActorVisibility(visibleActors);
        UpdateUnitViews(session.World, emitEffects: true);
        PresentBuildingDamage(session.World);
        _feedback?.Update(session.World.Tick, fog);
        _formationFeedback?.Update(session.World.Tick);
        _casualties?.Advance(session.World.Tick, fog);
        if (session.World.Result != MatchResult.Running)
            _matchMenu?.ShowOutcome(session.World.Result);
    }

    public override void _Process(double delta)
    {
        RefreshGraphics(delta);
        _contactShadows?.Render(_views);
        var tickFraction = Engine.GetPhysicsInterpolationFraction();
        _audio?.FollowCamera();
        _feedback?.Render(tickFraction);
        _casualties?.Render(tickFraction);
        if (_benchmark is null || _navigation is null)
            return;

        try
        {
            if (_benchmark.RecordFrame(_views.Count, _navigation.PathRequests, _session!.World.Tick))
                GetTree().Quit();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            GD.PushError(exception.Message);
            GetTree().Quit(1);
        }
    }

    private static string SaveSlot(SkirmishChoice choice) => choice.Profile switch
    {
        "economy" => "user://match-desert_supply-economy.json",
        "combat" => $"user://match-{choice.Scenario}-advanced.json",
        _ when choice.Scenario == ScenarioLoader.DepotId => "user://match-save.json",
        _ => $"user://match-{choice.Scenario}.json"
    };

    public override void _ExitTree()
    {
        if (_interfaceSettings is not null)
            GetWindow().SizeChanged -= _interfaceSettings.Apply;
        _audio?.Dispose();
        _benchmark?.Dispose();
        _casualties?.Dispose();
        _fog?.Dispose();
        // Drain managed input and resource wrappers while the Godot runtime still owns their native objects.
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true);
        GC.WaitForPendingFinalizers();
    }

    private Vector3? FindActorPosition(EntityId id, IReadOnlyWorld world)
    {
        var height = Vector3.Up * 1.75f;
        if (world.TryGetUnitPosition(id, out var position))
            return new Vector3(position.X, height.Y, position.Z);
        if (_buildings.TryGetValue(id, out var building))
            return building.GlobalPosition + height;
        if (_views.Find(view => view.Id == id) is { } lastView)
            return lastView.GlobalPosition + height;
        return null;
    }

    private ShotSurface ResolveShotSurface(EntityId id, Vector3 center)
    {
        if (_views.Find(view => view.Id == id)?.ArmorMesh is { } armor)
            return new ShotSurface(center, armor, ImpactMaterial.Armor);
        if (_buildings.TryGetValue(id, out var building))
            return new ShotSurface(center, building.GetNode<MeshInstance3D>("Base"), ImpactMaterial.Concrete);
        return new ShotSurface(center);
    }

    private void UpdateActorVisibility(IReadOnlySet<EntityId> visibleActors)
    {
        foreach (var view in _views)
            SetActorVisible(view, view.Player == LocalPlayer || visibleActors.Contains(view.Id));
        foreach (var (building, id) in _enemyBuildings)
            SetActorVisible(building, visibleActors.Contains(id));
    }

    private static void SetActorVisible(StaticBody3D actor, bool visible)
    {
        if (actor.Visible == visible)
            return;

        actor.Visible = visible;
        actor.SetCollisionLayerValue(UnitView.PickingLayerNumber, visible);
    }

    private void UpdateUnitViews(IReadOnlyWorld world, bool emitEffects = false)
    {
        foreach (var view in _views)
        {
            if (!world.TryGetUnitPosition(view.Id, out var position))
                continue;

            var travelled = view.ApplyPosition(new Vector3(position.X, world.UnitAltitude(view.Id), position.Z),
                Engine.PhysicsTicksPerSecond);
            if (view.Kind.IsAirborne())
            {
                view.UpdateRotors(world.Tick, Engine.PhysicsTicksPerSecond);
                continue;
            }
            if (view.Kind.UsesCover())
            {
                if (view.Kind == UnitKind.EngineerSquad)
                    view.ShowRepair(world.RepairingTank(view.Id) is { } tank
                        ? _views.Find(candidate => candidate.Id == tank)?.ArmorMesh : null, world.Tick);
                view.ShowInfantryStatus(world.HasCover(view.Id), world.IsSuppressed(view.Id), snapPose: !emitEffects);
                if (view.TakeFootfall() is { } footfall && emitEffects && view.Visible)
                    _feedback?.FootstepDust(view.Id, world.Tick, footfall);
                continue;
            }

            if (world.TryGetHitPoints(view.Id, out var hitPoints))
                view.ShowTankDamage(hitPoints);
            UpdateTankAim(view, world);
            if (!emitEffects || !view.Visible)
                continue;

            if (travelled > 0f && view.AdvanceTreadMarks(travelled) is { } overshoot)
                _feedback?.TrackTerrain(view, world.Tick, overshoot, view.Player == LocalPlayer);
            if ((world.Tick + view.Id.Value) % EngineSmokeIntervalTicks == 0 && view.EngineSmokeOrigin is { } engine)
                _feedback?.EngineSmoke(view.Id, world.Tick, engine);
        }
    }

    private void UpdateTankAim(UnitView tank, IReadOnlyWorld world)
    {
        var target = world.FocusedTarget(tank.Id) ?? tank.LastTankTarget;
        if (target is { } id && _fog!.VisibleActors.Contains(id)
            && world.TryGetHitPoints(id, out var hitPoints) && hitPoints > 0)
        {
            var actor = _buildings.TryGetValue(id, out var building)
                ? (Node3D)building : _views.Find(view => view.Id == id);
            tank.ShowTankAim(actor);
            return;
        }

        tank.ClearShotTarget();
        tank.ShowTankAim(null);
    }

    private void ClearFormationAim(IEnumerable<EntityId> actors)
    {
        foreach (var id in actors)
            _views.Find(view => view.Id == id)?.ClearShotTarget();
    }

    private void ClearReplacedTankTargets(GameCommand command)
    {
        var units = command switch
        {
            MoveCommand move => move.Units,
            HoldPositionCommand hold => hold.Units,
            AttackCommand attack => attack.Units,
            _ => []
        };
        if (units.IsEmpty)
            return;

        foreach (var view in _views)
            if (view.Kind == UnitKind.Tank && units.Contains(view.Id))
                view.ClearShotTarget();
    }

    private void DestroyView(EntityId id, long tick)
    {
        if (RemoveConstructedBuilding(id))
            return;
        _healthBars.Remove(id);
        if (_buildings.TryGetValue(id, out var building))
        {
            RemoveBuildingBar(building);
            ShowBuildingRuin(building);
            return;
        }

        var index = _views.FindIndex(view => view.Id == id);
        if (index < 0)
            return;

        var view = _views[index];
        _views.RemoveAt(index);
        if (_visibleLosses.Contains(id))
        {
            var casualties = _casualties ??= new BattlefieldCasualties(this,
                BattlefieldNavigation.BoxBounds(GetNode<CollisionShape3D>("Terrain/GroundCollision")));
            casualties.Emit(view, tick, view.Player == LocalPlayer);
            if (view.Kind.IsArmoredVehicle())
                _feedback?.ExplodeTank(tick, view.GlobalPosition);
        }
        view.QueueFree();
    }
}
