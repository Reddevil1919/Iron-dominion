using Godot;
using IronDominion.Application;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed class SelectionPanel
{
    private readonly UnitSelection _selection;
    private readonly UnitSelectionController _orders;
    private readonly Button _attackMove;
    private readonly Button? _move;
    private readonly Button? _attack;
    private readonly Button? _repair;
    private readonly Label? _orderState;
    private readonly IReadOnlyDictionary<UnitKind, int> _maximumHealth;
    private readonly PanelContainer _panel = HudStyle.Panel("SelectionPanel");
    private readonly Label _title = HudStyle.Label("SelectionTitle", 20, HudStyle.Text);
    private readonly Label _composition = HudStyle.Label("Composition", 14, HudStyle.Muted);
    private readonly Label _health = HudStyle.Label("SelectionHealth", 16, HudStyle.Green);
    private readonly ProgressBar _healthBar = HudStyle.Progress("SelectionHealthBar", HudStyle.Green);
    private readonly TextureRect? _portrait;
    private readonly Label _cover = HudStyle.Label("SelectionCover", 14, HudStyle.Amber);
    private readonly Label _engineering = HudStyle.Label("EngineeringStatus", 13, HudStyle.Muted);

    public SelectionPanel(Node canvas, UnitSelection selection, GameConfiguration configuration,
        UnitSelectionController orders)
    {
        _selection = selection;
        _orders = orders;
        _maximumHealth = configuration.Units.ToDictionary(unit => unit.Kind, unit => unit.MaxHp);
        _panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
        _panel.OffsetLeft = -292;
        _panel.OffsetRight = -24;
        _panel.OffsetTop = configuration.Economic is null ? -198 : -248;
        _panel.OffsetBottom = -24;
        if (configuration.Economic is not null)
        {
            _panel.AnchorLeft = 0.5f;
            _panel.AnchorRight = 0.5f;
            _panel.OffsetLeft = -214;
            _panel.OffsetRight = 136;
            _panel.OffsetTop = -201;
            _panel.OffsetBottom = -17;
        }
        _panel.Visible = false;
        canvas.AddChild(_panel);

        var rows = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        rows.AddThemeConstantOverride("separation", 7);
        _panel.AddChild(rows);
        if (configuration.Economic is not null)
        {
            var identity = new HBoxContainer();
            identity.AddThemeConstantOverride("separation", 12);
            _portrait = new TextureRect { Name = "UnitPortrait", Texture = CommandHud.Icon("rifle"),
                CustomMinimumSize = new Vector2(49, 43), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore };
            identity.AddChild(_portrait);
            identity.AddChild(_title);
            rows.AddChild(identity);
        }
        else
            rows.AddChild(_title);
        rows.AddChild(_composition);
        rows.AddChild(_health);
        _healthBar.CustomMinimumSize = new Vector2(154, 3);
        _healthBar.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        rows.AddChild(_healthBar);
        rows.AddChild(_cover);
        rows.AddChild(_engineering);

        var orderButtons = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        orderButtons.AddThemeConstantOverride("separation", 6);
        rows.AddChild(orderButtons);
        _attackMove = AddOrderButton(orderButtons, "AttackMoveButton", "Attack move", "Shift+A, then click a destination",
            orders.ArmAttackMove);
        AddOrderButton(orderButtons, "HoldPositionButton", configuration.Economic is null ? "Hold position" : "Stop / Hold",
            "Stop movement and clear the current manual order.", orders.RequestHoldPosition);
        if (configuration.Economic is not null)
        {
            _orderState = HudStyle.Label("UnitOrderState", 13, HudStyle.Muted);
            rows.AddChild(_orderState);
            var context = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            rows.AddChild(context);
            _move = AddOrderButton(context, "MoveOrder", "Move", "Click a destination after selecting Move.",
                () => orders.Arm(UnitSelectionController.PointerOrder.Move));
            _attack = AddOrderButton(context, "AttackOrder", "Attack", "Focus a visible enemy with compatible weapons.",
                () => orders.Arm(UnitSelectionController.PointerOrder.Attack));
            _repair = AddOrderButton(context, "RepairOrder", "Repair", "Select the friendly tank to repair.",
                () => orders.Arm(UnitSelectionController.PointerOrder.Repair));
        }
    }

    public void Update(IReadOnlyWorld world, IReadOnlyList<UnitView> views, PlayerObservation? observation = null)
    {
        var selected = _selection.Selected;
        if (selected.IsEmpty)
        {
            _panel.Visible = false;
            return;
        }

        var infantry = 0;
        var tanks = 0;
        var selectedIds = selected.Length < 8 ? null : selected.ToHashSet();
        var engineers = 0;
        var aircraft = 0;
        var portraitKind = UnitKind.InfantrySquad;
        var antiTank = 0;
        var airDefense = 0;
        var trucks = 0;
        var builders = 0;
        var repairing = 0;
        var protectedUnits = 0;
        long hp = 0;
        long maxHp = 0;
        foreach (var view in views)
        {
            if (!(selectedIds?.Contains(view.Id) ?? selected.Contains(view.Id)) || !world.TryGetHitPoints(view.Id, out var current) || current <= 0)
                continue;

            portraitKind = view.Kind;
            if (view.Kind == UnitKind.InfantrySquad)
                infantry++;
            else if (view.Kind == UnitKind.Tank)
                tanks++;
            else if (view.Kind == UnitKind.AntiTankSquad)
                antiTank++;
            else if (view.Kind == UnitKind.MobileAirDefense)
                airDefense++;
            else if (view.Kind == UnitKind.SupplyTruck)
                trucks++;
            else if (view.Kind == UnitKind.ConstructionBulldozer)
                builders++;
            else if (view.Kind.IsAirborne())
                aircraft++;
            else
            {
                engineers++;
                if (world.RepairingTank(view.Id).HasValue)
                    repairing++;
            }
            if (world.HasCover(view.Id))
                protectedUnits++;
            hp += current;
            maxHp += _maximumHealth[view.Kind];
        }

        var count = infantry + tanks + engineers + aircraft + antiTank + airDefense + trucks + builders;
        _panel.Visible = count > 0;
        if (count == 0)
            return;

        if (_portrait is not null) _portrait.Texture = CommandHud.Icon(CommandHud.Unit(portraitKind));

        var attackMoveLabel = _orders.AttackMoveArmed ? "Click ground" : "Attack move";
        if (_attackMove.Text != attackMoveLabel)
            _attackMove.Text = attackMoveLabel;
        var canAttack = infantry + tanks + antiTank + airDefense > 0;
        _attackMove.Disabled = !canAttack;
        if (_orderState is { } orderState)
        {
            _attackMove.Visible = canAttack;
            _attack!.Visible = canAttack;
            _repair!.Visible = engineers > 0;
            _move!.Text = _orders.ArmedOrder == UnitSelectionController.PointerOrder.Move ? "Set destination" : "Move";
            var moving = observation?.Units.Count(unit => unit.IsMoving && (selectedIds?.Contains(unit.Id) ?? selected.Contains(unit.Id))) ?? 0;
            var suppressed = selected.Count(world.IsSuppressed);
            HudStyle.SetText(orderState, _orders.ArmedOrder switch
            {
                UnitSelectionController.PointerOrder.Attack => "Choose a visible enemy",
                UnitSelectionController.PointerOrder.Repair => "Choose a friendly tank",
                _ when suppressed > 0 => $"{moving} moving · {suppressed} slowed by fire",
                _ when moving > 0 => $"{moving} moving",
                _ when selected.Any(id => world.FocusedTarget(id).HasValue) => "Engaging",
                _ when repairing > 0 => "Repairing",
                _ => "Standing by"
            });
        }
        var title = trucks == 1 ? "Supply Truck" : builders == 1 ? "Construction Bulldozer" : antiTank == 1 ? "Anti-Tank Squad" : airDefense == 1 ? "Mobile Air Defense"
            : aircraft == 1 ? "Recon helicopter"
            : engineers == 1 ? "Engineers" : infantry == 1 ? "Infantry squad" : "Tank";
        HudStyle.SetText(_title, count == 1 ? title : $"{count} units selected");
        _composition.Visible = count > 1;
        if (count > 1)
        {
            var composition = $"{infantry} infantry · {tanks} {(tanks == 1 ? "tank" : "tanks")}";
            if (engineers > 0)
                composition += $" · {engineers} eng.";
            if (aircraft > 0)
                composition += $" · {aircraft} air";
            if (antiTank > 0)
                composition += $" · {antiTank} AT";
            if (airDefense > 0)
                composition += $" · {airDefense} AA";
            if (trucks > 0) composition += $" · {trucks} trucks";
            if (builders > 0) composition += $" · {builders} builders";
            HudStyle.SetText(_composition, composition);
        }
        HudStyle.SetText(_health, $"{hp} / {maxHp} HP");
        var ratio = (double)hp / maxHp;
        _healthBar.Value = ratio;
        var healthColor = HudStyle.HealthColor(ratio);
        HudStyle.SetTextColor(_health, healthColor);
        HudStyle.SetProgressColor(_healthBar, healthColor);
        _cover.Visible = protectedUnits > 0;
        if (_cover.Visible)
            HudStyle.SetText(_cover, count == 1 ? "In cover" : $"{protectedUnits} in cover");
        _engineering.Visible = engineers > 0 && (count == 1 || repairing > 0);
        if (_engineering.Visible)
            HudStyle.SetText(_engineering, repairing > 0 ? "Repairing tank" : "Right-click a friendly tank to repair");
    }

    private static Button AddOrderButton(Node row, string name, string label, string hint, Action pressed)
    {
        var button = new Button
        {
            Name = name,
            Text = label,
            TooltipText = hint,
            FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, 28)
        };
        HudStyle.StyleButton(button);
        CommandHud.Arm(button, name switch
        {
            "HoldPositionButton" => "hold", "RepairOrder" => "repair", "MoveOrder" => "move", _ => "attack"
        }, 15);
        button.AddThemeFontSizeOverride("font_size", 13);
        button.Pressed += pressed;
        row.AddChild(button);
        return button;
    }
}
