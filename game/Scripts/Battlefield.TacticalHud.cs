using System.Diagnostics;
using Godot;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

public partial class Battlefield
{
    private TacticalMinimap? _minimap;
    private TacticalAlerts? _tacticalAlerts;
    private Button[] _alertButtons = [];
    private Label? _topInformation;
    private Label? _topPower;
    private UnitSelection? _tacticalSelection;
    private EntityId? _rallyProducer;
    private PlayerObservation? _lastTacticalObservation;
    private long _nextMapRefresh;
    private bool _economicHud;

    private void SetUpTacticalHud(Node canvas, ScenarioDefinition scenario, UnitSelection selection, bool economic)
    {
        _economicHud = economic;
        _tacticalSelection = selection;
        var camera = GetNode<RtsCamera>("CameraRig");
        _tacticalAlerts = new TacticalAlerts();
        var panel = HudStyle.Panel("MinimapPanel", Control.MouseFilterEnum.Stop);
        canvas.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        var withAlerts = economic || _uiMetrics is not null;
        panel.OffsetLeft = economic ? 12 : 346;
        panel.OffsetRight = panel.OffsetLeft + (economic ? 224 : 204);
        panel.OffsetBottom = -12;
        panel.OffsetTop = economic ? -273 : withAlerts ? -280 : -198;
        var column = new VBoxContainer();
        panel.AddChild(column);
        var title = HudStyle.Label("MapHeading", 13, HudStyle.Text);
        title.Text = economic ? "TACTICAL MAP" : "Tactical map";
        column.AddChild(title);

        var minimap = new TacticalMinimap { Name = "Minimap" };
        minimap.Initialize(scenario, camera, OrderFromMinimap, () => _unitSelection.AttackMoveArmed,
            () => (_rallyProducer.HasValue || _unitSelection.ArmedOrder.HasValue) && _constructionMenu?.IsPlacing != true);
        if (economic) minimap.CustomMinimumSize = new Vector2(204, 170);
        column.AddChild(minimap);
        _minimap = minimap;
        minimap.GuiInput += @event =>
        {
            if (@event is InputEventMouseMotion motion && _lastTacticalObservation is { } observation && _fog is { } fog)
            {
                var status = minimap.StatusAt(motion.Position, observation, fog);
                minimap.TooltipText = status.Length == 0 ? "Left-click or drag to pan. Right-click to order." : status;
            }
        };

        _alertButtons = new Button[TacticalAlerts.VisibleLimit];
        for (var i = 0; i < _alertButtons.Length; i++)
        {
            var index = i;
            var button = new Button
            {
                Name = $"TacticalAlert{i + 1}",
                CustomMinimumSize = new Vector2(0, 23),
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                FocusMode = Control.FocusModeEnum.None,
                Visible = false
            };
            button.AddThemeFontSizeOverride("font_size", 12);
            HudStyle.StyleButton(button);
            button.Pressed += () =>
            {
                if (_tacticalAlerts?.Visible.ElementAtOrDefault(index) is { Code: not null } alert)
                    camera.FocusOn(alert.Position);
            };
            _alertButtons[i] = button;
            column.AddChild(button);
        }

        if (!economic)
            return;

        var top = HudStyle.Panel("TopInformationBar");
        top.Position = new Vector2(12, 8);
        var status = new HBoxContainer();
        status.AddThemeConstantOverride("separation", 12);
        var badge = HudStyle.Label("Operation", 13, HudStyle.Amber);
        badge.Text = "DESERT SUPPLY";
        status.AddChild(badge);
        status.AddChild(new VSeparator());
        var creditIcon = new TextureRect { Texture = CommandHud.Icon("credits"),
            CustomMinimumSize = new Vector2(22, 22), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
        status.AddChild(creditIcon);
        var line = HudStyle.Label("MatchInformation", 14, HudStyle.Text);
        status.AddChild(line);
        status.AddChild(new VSeparator());
        status.AddChild(new TextureRect { Texture = CommandHud.Icon("power_stat"),
            CustomMinimumSize = new Vector2(18, 22), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore });
        _topPower = HudStyle.Label("PowerInformation", 14, HudStyle.Green);
        status.AddChild(_topPower);
        top.AddChild(status);
        canvas.AddChild(top);
        _topInformation = line;
    }

    private bool BeginRally(EntityId producer)
    {
        if (_session?.LivingFriendlyBuilding(LocalPlayer, producer) is not { } building
            || building.ProductionExit is null)
            return false;
        _constructionMenu?.Cancel();
        _unitSelection.CancelConstructionInput();
        _rallyProducer = producer;
        _feedback?.ShowNotice("Choose a rally point on the battlefield or tactical map.", _session.World.Tick);
        return true;
    }

    private bool CancelRally()
    {
        if (_rallyProducer is null)
            return false;
        _rallyProducer = null;
        return true;
    }

    private bool TrySetRally(SimVector position)
    {
        if (_rallyProducer is not { } producer)
            return false;
        _session!.Commands.ScheduleRally(LocalPlayer, producer, position);
        return CancelRally();
    }

    private void OrderFromMinimap(SimVector point, EntityId? entity, string? resource, bool attackMove)
    {
        if (_constructionMenu?.IsPlacing == true || _session is null)
            return;
        if (TrySetRally(point))
            return;
        var selected = _tacticalSelection!.Selected;
        if (!attackMove && _unitSelection.ArmedOrder is null && resource is not null && _lastTacticalObservation?.Economy?.Resources.Any(source => source.Id == resource) == true)
        {
            var trucks = SelectedTrucks(selected).ToArray();
            foreach (var truck in trucks)
                _session.Commands.ScheduleLogistics(LocalPlayer, truck, resource);
            if (trucks.Length != 0)
                return;
        }

        if (entity is { } id && _fog!.VisibleActors.Contains(id))
        {
            GodotObject? actor = _views.FirstOrDefault(view => view.Id == id);
            actor ??= _buildings.GetValueOrDefault(id);
            _unitSelection.OrderFromMap(point, actor, attackMove);
        }
        else
        {
            _unitSelection.OrderFromMap(point, null, attackMove);
        }
    }

    private void UpdateTacticalHud(PlayerObservation observation, BattlefieldFog fog, IReadOnlyList<IGameEvent> events)
    {
        if (_minimap is not { } minimap || _tacticalAlerts is not { } alerts)
            return;

        var startedAt = _uiMetrics is null ? 0 : Stopwatch.GetTimestamp();
        if (_economicHud || _uiMetrics is not null)
            UpdateAlerts(observation, fog, events, alerts);
        if (observation.Tick < _nextMapRefresh || _session is null)
        {
            minimap.RemoveHiddenContacts(fog.VisibleActors);
            return;
        }

        _nextMapRefresh = observation.Tick + 4;
        _lastTacticalObservation = observation;
        alerts.Advance(observation.Tick);
        for (var index = 0; index < _alertButtons.Length; index++)
        {
            var button = _alertButtons[index];
            button.Visible = index < alerts.Visible.Count;
            if (button.Visible && button.Text != alerts.Visible[index].Text)
            {
                button.Text = alerts.Visible[index].Text;
                button.TooltipText = button.Text;
            }
        }
        if (_topInformation is { } top && observation.Economy is { } economy)
        {
            var elapsed = TimeSpan.FromSeconds(observation.Tick / GameConfiguration.FixedTickRate);
            var logistics = observation.Tick - _latestDeliveryTick < 100 ? $"  +{_latestDelivery} supply" : "";
            var power = economy.Power;
            HudStyle.SetText(top, $"{observation.Credits:N0} cr  +{_session.World.IncomePerSecond(LocalPlayer)}/s{logistics}");
            HudStyle.SetText(_topPower!, $"{power.Supply}/{power.Demand}{(power.Deficit ? " LOW" : "")}   {elapsed:mm\\:ss}");
            HudStyle.SetTextColor(_topPower!, power.Deficit ? HudStyle.Amber : HudStyle.Green);
        }
        var selected = _tacticalSelection!.Selected.ToHashSet();
        if (_productionPanel?.Selection is { } producer)
            selected.Add(producer);
        var mapStartedAt = _uiMetrics is null ? 0 : Stopwatch.GetTimestamp();
        minimap.Refresh(observation, fog, selected, alerts.Visible);
        _uiMetrics?.Add(startedAt, mapStartedAt, alerts.Visible.Count);
    }

    private void UpdateAlerts(PlayerObservation observation, BattlefieldFog fog, IReadOnlyList<IGameEvent> events, TacticalAlerts alerts)
    {
        var tick = observation.Tick;
        foreach (var item in events)
        {
            switch (item)
            {
                case UnitSpawned spawn when spawn.Unit.Owner == LocalPlayer:
                    alerts.Report("trained", "Unit ready", spawn.Unit.Position, tick);
                    break;
                case BuildingCompleted complete when complete.Building.Owner == LocalPlayer:
                    alerts.Report("built", "Construction complete", complete.Building.Position, tick);
                    break;
                case EntityDamaged damage:
                    var building = observation.Buildings.FirstOrDefault(value => value.Id == damage.Entity);
                    if (building is not null)
                        alerts.Report("building_attack", "Building under attack", building.Position, tick);
                    else if (observation.Units.FirstOrDefault(value => value.Id == damage.Entity) is { Id.Value: > 0 } unit)
                        alerts.Report("unit_attack", "Unit under attack", unit.Position, tick);
                    break;
                case RallyDispatchFailed dispatch when dispatch.Player == LocalPlayer:
                    _feedback?.ShowNotice("Unit ready · rally route unavailable", tick);
                    break;
            }
        }
        if (tick % 20 != 0 || observation.Economy is not { } economy)
            return;
        if (economy.Power.Deficit && observation.Buildings.FirstOrDefault(building => building.Kind == BuildingKind.Headquarters) is { } hq)
            alerts.Report("low_power", "Low power · work slowed", hq.Position, tick);
        var assigned = _session!.World.ConstructionSites.Where(site => site.Builder.HasValue)
            .Select(site => site.Builder!.Value).ToHashSet();
        if (economy.IdleBuilders > 0 && observation.Units.FirstOrDefault(unit => unit.Kind == UnitKind.ConstructionBulldozer
            && !unit.IsMoving && !assigned.Contains(unit.Id)) is { Id.Value: > 0 } builder)
            alerts.Report("idle_builder", "Idle builder", builder.Position, tick);
        foreach (var phase in new[] { LogisticsPhase.Idle, LogisticsPhase.Blocked })
            if (economy.Trucks.FirstOrDefault(truck => truck.Phase == phase) is { } truck
                && observation.Units.FirstOrDefault(unit => unit.Id == truck.Truck) is { Id.Value: > 0 } actor)
                alerts.Report(phase == LogisticsPhase.Idle ? "idle_truck" : "blocked_truck",
                    phase == LogisticsPhase.Idle ? "Idle supply truck" : "Logistics blocked", actor.Position, tick);
        foreach (var stock in economy.Stocks.Where(stock => stock.Available == 0 && stock.Reserved == 0))
            if (economy.Resources.FirstOrDefault(node => node.Id == stock.Id) is { } node && fog.CanSeeGround(node.Position))
                alerts.Report($"exhausted:{stock.Id}", "Resource reserve exhausted", node.Position, tick);
    }

    private void ResetTacticalHud()
    {
        _tacticalAlerts?.Reset();
        _nextMapRefresh = 0;
        _lastTacticalObservation = null;
        CancelRally();
    }
}

internal sealed class TacticalAlerts
{
    internal const int VisibleLimit = 3;
    private readonly Dictionary<string, long> _reported = new();
    private readonly List<TacticalAlert> _visible = [];
    internal IReadOnlyList<TacticalAlert> Visible => _visible;

    internal void Report(string code, string text, SimVector position, long tick)
    {
        if (_reported.TryGetValue(code, out var prior) && tick - prior < 240)
            return;
        _reported[code] = tick;
        _visible.Insert(0, new TacticalAlert(code, text, position, tick));
        if (_visible.Count > VisibleLimit)
            _visible.RemoveAt(VisibleLimit);
    }

    internal void Advance(long tick) => _visible.RemoveAll(alert => tick - alert.Tick >= 220);

    internal void Reset()
    {
        _reported.Clear();
        _visible.Clear();
    }
}
