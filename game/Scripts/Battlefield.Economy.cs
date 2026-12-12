using Godot;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

public partial class Battlefield
{
    private readonly Dictionary<StaticBody3D, ScenarioResource> _resources = [];
    private UnitSelection? _economicSelection;
    private Label? _economyReadout;
    private PanelContainer? _logisticsPanel;
    private Button? _resumeCollection;
    private Button? _cancelSite;
    private ScenarioResource? _selectedResource;
    private BuildingPlacement? _selectedSite;
    private long _latestDeliveryTick = -500;
    private int _latestDelivery;

    private void SetUpEconomy(Node canvas, ScenarioDefinition scenario, UnitSelection selection)
    {
        _economicSelection = selection;
        var panel = HudStyle.Panel("LogisticsPanel", Control.MouseFilterEnum.Stop);
        _logisticsPanel = panel;
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        panel.OffsetLeft = -282;
        panel.OffsetRight = -14;
        panel.OffsetTop = -205;
        panel.OffsetBottom = -76;
        panel.Hide();
        var column = new VBoxContainer();
        panel.AddChild(column);
        _economyReadout = HudStyle.Label("EconomicReadout", 14, HudStyle.Text);
        column.AddChild(_economyReadout);
        _resumeCollection = new Button { Name = "ResumeCollection", Text = "Resume collection", Visible = false };
        _resumeCollection.Pressed += () =>
        {
            foreach (var id in SelectedTrucks(selection.Selected))
                _session!.Commands.ScheduleLogistics(LocalPlayer, id);
        };
        HudStyle.StyleButton(_resumeCollection);
        column.AddChild(_resumeCollection);
        _cancelSite = new Button { Name = "CancelSite", Text = "Cancel construction", Visible = false };
        _cancelSite.Pressed += () =>
        {
            if (_selectedSite is { } site)
                _session!.Commands.ScheduleSite(LocalPlayer, site.Position, cancel: true);
        };
        HudStyle.StyleButton(_cancelSite);
        column.AddChild(_cancelSite);
        canvas.AddChild(panel);

        foreach (var stock in scenario.ResourceNodes)
        {
            var body = new StaticBody3D { Name = $"Stock_{stock.Id}", Visible = false, CollisionLayer = 0,
                CollisionMask = 0, Position = new Vector3(stock.Position.X, 0, stock.Position.Z) };
            body.AddChild(new MeshInstance3D { Name = "StockpileArt", Mesh = DesertPresentation.Stockpile() });
            body.AddChild(new CollisionShape3D { Position = Vector3.Up, Shape = new BoxShape3D { Size = new(5, 2, 4) } });
            AddChild(body);
            _resources.Add(body, stock);
        }
    }

    private IEnumerable<EntityId> SelectedTrucks(IReadOnlyList<EntityId> selection) =>
        selection.Where(id => _views.Any(view => view.Id == id && view.Kind == UnitKind.SupplyTruck));

    private bool SelectEconomicActor(GodotObject? actor)
    {
        _selectedResource = actor is StaticBody3D body ? _resources.GetValueOrDefault(body) : null;
        _selectedSite = _siteViews.FirstOrDefault(pair => pair.Key.Owner == LocalPlayer && actor is Node node
            && pair.Value.Root.IsAncestorOf(node)).Key;
        return _selectedResource is not null || _selectedSite is not null;
    }

    private bool OrderEconomicTarget(GodotObject actor, IReadOnlyList<EntityId> selection)
    {
        if (actor is not StaticBody3D body)
            return false;
        var depot = _buildings.FirstOrDefault(entry => entry.Value == body).Key;
        var isSupplyCenter = _session!.LivingFriendlyBuilding(LocalPlayer, depot) is { Kind: BuildingKind.SupplyCenter };
        var handled = false;
        if (_resources.TryGetValue(body, out var resource) || isSupplyCenter)
        {
            foreach (var id in SelectedTrucks(selection))
            {
                _session.Commands.ScheduleLogistics(LocalPlayer, id, resource?.Id, isSupplyCenter ? depot : null);
                handled = true;
            }
        }
        var site = _siteViews.FirstOrDefault(pair => pair.Key.Owner == LocalPlayer && pair.Value.Root.IsAncestorOf(body)).Key;
        if (site is not null && _views.FirstOrDefault(view => selection.Contains(view.Id)
            && view.Kind == UnitKind.ConstructionBulldozer) is { } builder)
        {
            _session.Commands.ScheduleSite(LocalPlayer, site.Position, builder.Id);
            handled = true;
        }
        return handled;
    }

    private void UpdateEconomy(PlayerObservation observation, BattlefieldFog fog)
    {
        if (observation.Economy is not { } economy || _economyReadout is null)
            return;

        foreach (var (body, resource) in _resources)
            SetActorVisible(body, fog.CanSeeGround(resource.Position.ToSimulation()));
        var trucks = economy.Trucks.Where(truck => _economicSelection!.Selected.Contains(truck.Truck)).ToArray();
        foreach (var truck in economy.Trucks)
            _views.Find(view => view.Id == truck.Truck)?.ShowCargo(truck.Cargo, truck.Phase);
        var recent = observation.Tick - _latestDeliveryTick < 100 ? $"  +{_latestDelivery} delivered" : "";
        var text = $"Power {economy.Power.Supply}/{economy.Power.Demand}" + (economy.Power.Deficit ? " · LOW" : "")
            + $"\nLogistics {economy.Ledger.Delivered} cr{recent}"
            + $"\nIdle {economy.IdleTrucks} trucks · {economy.IdleBuilders} builders";
        if (economy.Trucks.Any(truck => truck.Phase == LogisticsPhase.Blocked))
            text += "\nLogistics blocked · retrying";
        if (_selectedResource is { } selected && fog.CanSeeGround(selected.Position.ToSimulation())
            && economy.Stocks.FirstOrDefault(stock => stock.Id == selected.Id) is { } stock)
            text += $"\nStock {stock.Available} · {stock.Reserved} reserved";
        if (trucks.Length > 0)
            text += $"\nCargo {trucks.Sum(truck => (long)truck.Cargo)} · {trucks[0].Phase}";
        var site = _session!.World.ConstructionSites.FirstOrDefault(site => site.Placement == _selectedSite);
        if (site is not null)
            text += $"\n{(site.Builder.HasValue ? "Builder assigned" : "Awaiting builder")} · {site.RemainingTicks / 20f:0.0}s work";
        _logisticsPanel!.Visible = trucks.Length > 0 || site is not null || _selectedResource is not null
            || OS.GetCmdlineUserArgs().Contains("--hud-diagnostics");
        HudStyle.SetText(_economyReadout, text);
        _resumeCollection!.Visible = trucks.Length > 0;
        _cancelSite!.Visible = site is not null;
    }

    private void PresentResourceTransaction(ResourceTransaction transaction, IReadOnlySet<EntityId> visible)
    {
        if (transaction.Operation == "delivery" && transaction.Player == LocalPlayer)
        {
            _latestDelivery = transaction.Amount;
            _latestDeliveryTick = transaction.Tick;
        }
        if (transaction.Operation is "loading" or "delivery" && visible.Contains(transaction.Truck)
            && _views.Find(view => view.Id == transaction.Truck) is { } truck)
            _audio?.Queue(BattlefieldCue.Weld, truck.GlobalPosition, transaction.Tick, truck.Id);
    }
}
