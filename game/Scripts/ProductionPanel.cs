using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed class ProductionPanel
{
    private const int PanelWidth = 310;
    private readonly PlayerId _player;
    private readonly int _tickRate;
    private readonly GameConfiguration _configuration;
    private readonly WorkshopRules _workshop;
    private readonly Label _credits = HudStyle.Label("Credits", 24, HudStyle.Text);
    private readonly Label _income = HudStyle.Label("Income", 14, HudStyle.Green);
    private readonly PanelContainer _panel = HudStyle.Panel("ProductionPanel", Control.MouseFilterEnum.Stop);
    private readonly Label _title = HudStyle.Label("BuildingTitle", 20, HudStyle.Text);
    private readonly TextureRect? _thumbnail;
    private readonly Label _health = HudStyle.Label("BuildingHealth", 15, HudStyle.Green);
    private readonly Label _empty = HudStyle.Label("ProductionAvailability", 14, HudStyle.Muted);
    private readonly Label _queue = HudStyle.Label("TrainingQueue", 14, HudStyle.Text);
    private readonly ProgressBar _progress = HudStyle.Progress("TrainingProgress", HudStyle.Blue);
    private readonly VBoxContainer _training = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly ScrollContainer _queueScroll = new()
    {
        CustomMinimumSize = new Vector2(0, 68),
        HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        VerticalScrollMode = ScrollContainer.ScrollMode.Auto
    };
    private readonly List<(UnitDefinition Unit, Button Button)> _options = [];
    private readonly Dictionary<UnitKind, UnitDefinition> _definitions;
    private readonly VBoxContainer _research = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly ProgressBar _researchProgress = HudStyle.Progress("WorkshopProgress", HudStyle.Blue);
    private readonly Label _researchStatus = HudStyle.Label("WorkshopStatus", 14, HudStyle.Muted);
    private readonly Button _researchButton = new()
    {
        Name = "ResearchWorkshop",
        FocusMode = Control.FocusModeEnum.None,
        CustomMinimumSize = new Vector2(0, 32)
    };
    private readonly OptionButton? _managedOrders;
    private readonly Button? _cancelOrder;
    private readonly Label? _rallyStatus;
    private readonly Label _powerStatus = HudStyle.Label("ProductionPower", 13, HudStyle.Amber);
    private long[] _orderIds = [];
    private Building? _selected;

    internal EntityId? Selection => _selected?.Id;

    public ProductionPanel(Node canvas, PlayerId player, GameConfiguration configuration, Action<EntityId, UnitKind> train,
        Action<EntityId> research, Action<EntityId, long> cancel, Func<EntityId, bool> rally,
        Action<EntityId> clearRally, bool tacticalLayout)
    {
        _player = player;
        _configuration = configuration;
        _tickRate = configuration.TickRate;
        _workshop = configuration.Workshop;
        _definitions = configuration.Units.ToDictionary(unit => unit.Kind);

        var economy = HudStyle.Panel("EconomyPanel");
        economy.Visible = configuration.Economic is null;
        var budget = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        budget.AddThemeConstantOverride("separation", 12);
        _income.VerticalAlignment = VerticalAlignment.Center;
        economy.AddChild(budget);
        budget.AddChild(_credits);
        budget.AddChild(_income);
        canvas.AddChild(economy);
        PlaceBottomLeft(economy, 24, false);

        _panel.CustomMinimumSize = new Vector2(PanelWidth, 0);
        _panel.Hide();
        canvas.AddChild(_panel);
        PlaceBottomLeft(_panel, configuration.Economic is null ? 92 : 12, tacticalLayout && configuration.Economic is not null);

        var content = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        content.AddThemeConstantOverride("separation", 6);
        _panel.AddChild(content);
        var heading = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _health.VerticalAlignment = VerticalAlignment.Center;
        if (configuration.Economic is not null)
        {
            _thumbnail = new TextureRect { Name = "BuildingThumbnail", Texture = CommandHud.Icon("hq"),
                CustomMinimumSize = new Vector2(39, 36), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
            heading.AddChild(_thumbnail);
        }
        heading.AddChild(_title);
        heading.AddChild(_health);
        content.AddChild(heading);
        content.AddChild(_empty);
        _powerStatus.Visible = false;
        content.AddChild(_powerStatus);

        Container buttons = configuration.Combat is null ? new HBoxContainer() : new VBoxContainer();
        buttons.MouseFilter = Control.MouseFilterEnum.Ignore;
        buttons.AddThemeConstantOverride("separation", 6);
        _training.AddChild(buttons);
        foreach (var unit in configuration.Units)
        {
            var name = UnitName(unit.Kind);
            var button = new Button
            {
                Name = unit.Kind switch
                {
                    UnitKind.ReconHelicopter => "TrainReconHelicopter",
                    UnitKind.AntiTankSquad => "TrainAntiTankSquad",
                    UnitKind.MobileAirDefense => "TrainMobileAirDefense",
                    UnitKind.SupplyTruck => "TrainSupplyTruck",
                    UnitKind.ConstructionBulldozer => "TrainConstructionBulldozer",
                    _ => $"Train{name}"
                },
                Text = $"{name} · {unit.Cost} cr",
                FocusMode = Control.FocusModeEnum.None,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                CustomMinimumSize = new Vector2(0, 32)
            };
            HudStyle.StyleButton(button);
            CommandHud.Arm(button, CommandHud.Unit(unit.Kind));
            button.AddThemeFontSizeOverride("font_size", 14);
            button.Pressed += () =>
            {
                if (_selected is { } building)
                    train(building.Id, unit.Kind);
            };
            buttons.AddChild(button);
            _options.Add((unit, button));
        }
        var queueTitle = HudStyle.Label("QueueTitle", 13, HudStyle.Muted);
        queueTitle.Text = "Training queue";
        _training.AddChild(queueTitle);
        _training.AddChild(_progress);
        _queueScroll.AddChild(_queue);
        _training.AddChild(_queueScroll);
        if (configuration.Economic is not null)
        {
            _managedOrders = new OptionButton { Name = "ManagedTrainingOrders", FitToLongestItem = false };
            _cancelOrder = new Button { Name = "CancelTrainingOrder", Text = "Cancel order" };
            _rallyStatus = HudStyle.Label("RallyStatus", 13, HudStyle.Muted);
            var management = new HBoxContainer();
            _managedOrders.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            _managedOrders.TooltipText = "Select a training order from this building.";
            _cancelOrder.TooltipText = "Refund half the cost for the head order or the full cost for a waiting order.";
            HudStyle.StyleButton(_managedOrders);
            HudStyle.StyleButton(_cancelOrder);
            _cancelOrder.Pressed += () =>
            {
                if (_selected is { } building && _managedOrders.Selected >= 0
                    && _managedOrders.Selected < _orderIds.Length)
                    cancel(building.Id, _orderIds[_managedOrders.Selected]);
            };
            management.AddChild(_managedOrders);
            management.AddChild(_cancelOrder);
            _training.AddChild(management);

            var rallyButtons = new HBoxContainer();
            var set = new Button { Name = "SetRally", Text = "Set rally", TooltipText = "Choose ground on the map or battlefield." };
            var clear = new Button { Name = "ClearRally", Text = "Clear rally" };
            HudStyle.StyleButton(set);
            HudStyle.StyleButton(clear);
            set.Pressed += () => { if (_selected is { } building) rally(building.Id); };
            clear.Pressed += () => { if (_selected is { } building) clearRally(building.Id); };
            rallyButtons.AddChild(set);
            rallyButtons.AddChild(clear);
            _training.AddChild(rallyButtons);
            _training.AddChild(_rallyStatus);
        }
        content.AddChild(_training);

        _research.AddThemeConstantOverride("separation", 6);
        var technology = HudStyle.Label("WorkshopTitle", 16, HudStyle.Text);
        technology.Text = "Workshop tooling";
        var effect = HudStyle.Label("WorkshopEffect", 14, HudStyle.Muted);
        effect.Text = "Engineer repair  30 → 35 HP/s";
        HudStyle.StyleButton(_researchButton);
        _researchButton.Pressed += () =>
        {
            if (_selected is { Kind: BuildingKind.ResearchCenter } center)
                research(center.Id);
        };
        _research.AddChild(technology);
        _research.AddChild(effect);
        _research.AddChild(_researchButton);
        _research.AddChild(_researchProgress);
        _research.AddChild(_researchStatus);
        content.AddChild(_research);
    }

    public void Select(Building? building, IReadOnlyWorld world)
    {
        if (_selected?.Id == building?.Id)
            return;

        _selected = building;
        _orderIds = [];
        _managedOrders?.Clear();
        _panel.Visible = building is not null;
        if (building is null)
            return;

        _title.Text = ConstructionMenu.DisplayName(building.Kind);
        if (_thumbnail is not null) _thumbnail.Texture = CommandHud.Icon(CommandHud.Building(building.Kind));
        var hasProduction = false;
        foreach (var (unit, button) in _options)
        {
            button.Visible = _configuration.CanTrain(building, unit.Kind);
            hasProduction |= button.Visible;
        }
        _training.Visible = hasProduction;
        _research.Visible = building.Kind == BuildingKind.ResearchCenter;
        _empty.Visible = !hasProduction && !_research.Visible;
        _empty.Text = building.Kind == BuildingKind.Airport ? "No aircraft available" : "No units available";
        _queueScroll.ScrollVertical = 0;
        UpdateBuilding(world, building);
        _panel.ResetSize();
    }

    public void Update(IReadOnlyWorld world, PowerBalance? power = null)
    {
        _powerStatus.Visible = _selected is not null && power is { Deficit: true } && (_training.Visible || _research.Visible);
        if (_powerStatus.Visible)
            HudStyle.SetText(_powerStatus, _selected?.Kind == BuildingKind.Headquarters
                ? "Low power · builder training exempt" : "Low power · half work speed");
        var credits = world.Credits(_player);
        HudStyle.SetText(_credits, $"{credits} credits");
        HudStyle.SetText(_income, $"+{world.IncomePerSecond(_player)} credits/s");
        if (_selected is { } building)
            UpdateBuilding(world, building);
    }

    private void UpdateBuilding(IReadOnlyWorld world, Building building)
    {
        if (!world.TryGetHitPoints(building.Id, out var hitPoints) || hitPoints <= 0)
        {
            Select(null, world);
            return;
        }

        HudStyle.SetText(_health, $"{hitPoints} / {building.HitPoints} HP");
        HudStyle.SetTextColor(_health, HudStyle.HealthColor((double)hitPoints / building.HitPoints));
        if (_research.Visible)
            UpdateResearch(world, building.Id);
        if (!_training.Visible)
            return;

        var credits = world.Credits(_player);
        var queue = world.TrainingQueue(building.Id);
        var managed = _configuration.Economic is not null;
        foreach (var (unit, button) in _options.Where(option => option.Button.Visible))
        {
            var full = managed && queue.Count >= ProductionRules.ManagedQueueCapacity;
            button.Disabled = credits < unit.Cost || full;
            button.TooltipText = full ? "The training queue is full."
                : credits < unit.Cost ? $"Requires {unit.Cost} credits"
                : $"{UnitName(unit.Kind)} · {FormatTime(unit.BuildTicks)}. {RoleHint(unit.Kind)}";
        }

        if (managed)
        {
            UpdateManagedOrders(queue);
            HudStyle.SetText(_rallyStatus!, world.RallyPoint(building.Id) is { } point
                ? $"Rally · {point.X:0}, {point.Z:0}" : "Rally · production exit");
        }
        if (queue.Count == 0)
        {
            HudStyle.SetText(_queue, "Idle");
            HudStyle.SetTextColor(_queue, HudStyle.Muted);
            _progress.Value = 0;
            return;
        }

        var active = queue[0];
        var blocked = active.RemainingTicks == 0;
        var blockedReason = active.Kind.IsAirborne() ? "Pad occupied" : "Exit blocked";
        HudStyle.SetText(_queue, string.Join("\n", queue.Select((order, index) =>
            $"{index + 1}. {UnitName(order.Kind)} · {(index == 0 && blocked ? blockedReason : FormatTime(order.RemainingTicks))}")));
        HudStyle.SetTextColor(_queue, blocked ? HudStyle.Amber : HudStyle.Text);
        HudStyle.SetProgressColor(_progress, blocked ? HudStyle.Amber : HudStyle.Blue);
        var duration = Math.Max(1, _definitions[active.Kind].BuildTicks);
        _progress.Value = 1 - (double)active.RemainingTicks / duration;
    }

    private void UpdateManagedOrders(IReadOnlyList<TrainingOrder> queue)
    {
        var options = _managedOrders!;
        _cancelOrder!.Disabled = queue.Count == 0;
        var ids = queue.Select(order => order.Id).ToArray();
        if (_orderIds.AsSpan().SequenceEqual(ids))
            return;
        var previouslySelected = options.Selected is var index && index >= 0 && index < _orderIds.Length
            ? _orderIds[index] : 0;
        _orderIds = ids;
        options.Clear();
        for (var i = 0; i < queue.Count; i++)
            options.AddItem($"{i + 1}. {UnitName(queue[i].Kind)}");
        if (queue.Count > 0)
            options.Select(Math.Max(0, Array.IndexOf(_orderIds, previouslySelected)));
    }

    private void UpdateResearch(IReadOnlyWorld world, EntityId center)
    {
        var state = world.WorkshopResearch(_player);
        var canAfford = world.Credits(_player) >= _workshop.Cost;
        var paused = state is { RemainingTicks: > 0, Center: null };
        _researchButton.Text = paused ? "Resume · No additional cost" : $"Research · {_workshop.Cost} cr";
        _researchButton.Disabled = !paused && (state is not null || !canAfford);
        var remaining = state?.RemainingTicks ?? _workshop.DurationTicks;
        _researchProgress.Value = 1 - (double)remaining / _workshop.DurationTicks;
        HudStyle.SetProgressColor(_researchProgress, paused ? HudStyle.Amber : HudStyle.Blue);
        HudStyle.SetText(_researchStatus, state switch
        {
            null when !canAfford => $"Not enough credits · {FormatTime(remaining)}",
            null => $"Available · {FormatTime(remaining)}",
            { RemainingTicks: 0 } => "Acquired",
            { Center: null } => $"Paused · Progress saved · {FormatTime(remaining)} left",
            { Center: { } id } when id != center => $"Researching at another center · {FormatTime(remaining)} left",
            _ => $"Researching · {FormatTime(remaining)} left"
        });
    }

    private static void PlaceBottomLeft(Control panel, int bottom, bool tacticalLayout)
    {
        var left = tacticalLayout ? 226 : 24;
        var viewport = panel.GetViewport();
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        panel.CustomMinimumSize = new Vector2(PanelWidth, 0);
        panel.Resized += Reposition;
        viewport.SizeChanged += Reposition;
        panel.TreeExiting += () => viewport.SizeChanged -= Reposition;
        Reposition();

        void Reposition()
        {
            if (panel.IsInsideTree())
                panel.Position = new Vector2(tacticalLayout ? Math.Max(246, panel.GetViewportRect().End.X * 0.5f - PanelWidth * 0.5f) : left, Math.Max(8, panel.GetViewportRect().End.Y - bottom - panel.Size.Y));
        }
    }

    private string FormatTime(int ticks) => $"{Math.Ceiling((double)ticks / _tickRate):0}s";

    private static string RoleHint(UnitKind kind) => kind switch
    {
        UnitKind.AntiTankSquad => "Effective against armor. Vulnerable to rifle fire.",
        UnitKind.MobileAirDefense => "Engages aircraft. Vulnerable to ground armor.",
        UnitKind.InfantrySquad => "Captures sectors and fights infantry. Weak against heavy armor.",
        UnitKind.Tank => "Fights vehicles and buildings. Keep away from anti-tank squads.",
        UnitKind.ReconHelicopter => "Scouts over obstacles. Unarmed and vulnerable to air defense.",
        UnitKind.EngineerSquad => "Repairs friendly vehicles. Unarmed.",
        UnitKind.SupplyTruck => "Collects and delivers finite resources. Unarmed.",
        UnitKind.ConstructionBulldozer => "Builds and resumes sites. Unarmed.",
        _ => ""
    };

    private static string UnitName(UnitKind kind) => kind switch
    {
        UnitKind.InfantrySquad => "Infantry",
        UnitKind.EngineerSquad => "Engineers",
        UnitKind.Tank => "Tank",
        UnitKind.ReconHelicopter => "Recon helicopter",
        UnitKind.AntiTankSquad => "Anti-Tank Squad",
        UnitKind.SupplyTruck => "Supply Truck",
        UnitKind.ConstructionBulldozer => "Construction Bulldozer",
        UnitKind.MobileAirDefense => "Mobile Air Defense",
        _ => kind.ToString()
    };
}
