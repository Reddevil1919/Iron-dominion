using Godot;
using IronDominion.Application;
using IronDominion.Domain;

namespace IronDominion.Game;

public partial class UnitSelectionController : Control
{
    private const float DragThreshold = 6f;
    private static readonly Color BoxColor = new("dcff67");
    private static readonly Color BoxFill = new(BoxColor, 0.16f);

    private readonly Queue<Action> _pending = new();
    private UnitSelection? _selection;
    private CombatProfile? _combat;
    private bool _formations;
    private Func<GodotObject, IReadOnlyList<EntityId>, bool>? _economicOrder;
    private IReadOnlyList<UnitView> _units = [];
    private StaticBody3D _ground = null!;
    private RtsCamera _camera = null!;
    private Action<IReadOnlyList<EntityId>, SimVector, bool> _move = null!;
    private Action<IReadOnlyList<EntityId>> _hold = null!;
    private Func<GodotObject, EntityId?> _hostile = null!;
    private Action<IReadOnlyList<EntityId>, EntityId> _attack = null!;
    private Action<IReadOnlyList<EntityId>, EntityId> _repair = null!;
    private Action<string> _reject = null!;
    private Func<GodotObject?, bool> _selectBuilding = null!;
    private Vector2? _start;
    private Vector2 _pointer;
    private bool _dragging;
    private Vector2? _rightStart;
    private Vector2 _rightPointer;
    private bool _panning;
    private bool _mouseInWindow = true;
    private bool _windowFocused = true;
    private Input.CursorShape _cursor = Input.CursorShape.Arrow;

    internal Func<SimVector, bool>? GroundAction { get; set; }
    internal Func<bool>? GroundActionArmed { get; set; }
    internal enum PointerOrder { Move, Attack, Repair }
    internal PointerOrder? ArmedOrder { get; private set; }
    public bool AttackMoveArmed { get; private set; }

    public bool HasAttackCursor() => _cursor == Input.CursorShape.Cross;
    public bool HasRepairCursor() => _cursor == Input.CursorShape.Help;

    public void Initialize(UnitSelection selection, IReadOnlyList<UnitView> units,
        StaticBody3D ground, RtsCamera camera, Action<IReadOnlyList<EntityId>, SimVector, bool> move,
        Action<IReadOnlyList<EntityId>> hold,
        Func<GodotObject, EntityId?> hostile, Action<IReadOnlyList<EntityId>, EntityId> attack,
        Action<IReadOnlyList<EntityId>, EntityId> repair, Action<string> reject, Func<GodotObject?, bool> selectBuilding, CombatProfile? combat, bool formations = false, Func<GodotObject, IReadOnlyList<EntityId>, bool>? economicOrder = null)
    {
        _selection = selection;
        _combat = combat;
        _formations = formations;
        _economicOrder = economicOrder;
        _units = units;
        _ground = ground;
        _camera = camera;
        _move = move;
        _hold = hold;
        _hostile = hostile;
        _attack = attack;
        _repair = repair;
        _reject = reject;
        _selectBuilding = selectBuilding;
    }

    public override void _Ready()
    {
        var window = GetWindow();
        using var wrench = GD.Load<Texture2D>("res://Assets/repair_cursor.svg");
        Input.SetCustomMouseCursor(wrench, Input.CursorShape.Help, new Vector2(18, 17));
        window.FocusExited += OnFocusExited;
        window.FocusEntered += OnFocusEntered;
        window.MouseExited += OnMouseExited;
        window.MouseEntered += OnMouseEntered;
    }

    public override void _ExitTree()
    {
        var window = GetWindow();
        window.FocusExited -= OnFocusExited;
        window.FocusEntered -= OnFocusEntered;
        window.MouseExited -= OnMouseExited;
        window.MouseEntered -= OnMouseEntered;
        SetCursor(Input.CursorShape.Arrow);
        Input.SetCustomMouseCursor(null, Input.CursorShape.Help);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationPaused)
            CancelInput();
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (_selection is not { } selection)
            return;

        if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button)
        {
            if (_rightStart.HasValue)
                return;

            var point = button.Position;
            if (GroundActionArmed?.Invoke() == true)
            {
                if (GetViewport().GetCamera3D() is { } camera && new Plane(Vector3.Up, 0)
                    .IntersectsRay(camera.ProjectRayOrigin(point), camera.ProjectRayNormal(point)) is { } ground)
                    GroundAction?.Invoke(new SimVector(ground.X, ground.Z));
                GetViewport().SetInputAsHandled();
                return;
            }
            if (AttackMoveArmed || ArmedOrder.HasValue)
            {
                var attackMove = AttackMoveArmed;
                var direct = ArmedOrder;
                AttackMoveArmed = false;
                ArmedOrder = null;
                _pending.Enqueue(() => OrderSelected(selection, point, attackMove, direct));
            }
            else
            {
                _start = _pointer = point;
            }
            GetViewport().SetInputAsHandled();
        }
        else if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } move)
        {
            if (_start.HasValue)
                return;

            _rightStart = _rightPointer = move.Position;
            _camera.RightButtonHeld = true;
            GetViewport().SetInputAsHandled();
        }
        else if (inputEvent.IsActionPressed("order_attack_move", exactMatch: true))
        {
            ArmAttackMove();
            GetViewport().SetInputAsHandled();
        }
        else if (inputEvent.IsActionPressed("order_hold_position", exactMatch: true))
        {
            RequestHoldPosition();
            GetViewport().SetInputAsHandled();
        }
        else if (inputEvent is InputEventKey { Pressed: true, Echo: false } key)
        {
            var code = key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode;
            var group = (int)code - (int)Key.Key1 + 1;
            if (group is < 1 or > 9)
                return;

            if (key.CtrlPressed)
                _pending.Enqueue(() => selection.AssignGroup(group));
            else
            {
                CancelArmedOrder();
                _pending.Enqueue(() =>
                {
                    _selectBuilding(null);
                    selection.RecallGroup(group);
                });
            }

            GetViewport().SetInputAsHandled();
        }
    }

    public override void _Input(InputEvent inputEvent)
    {
        if (_selection is not { } selection)
            return;

        if (_rightStart is { } rightStart && HandleRightGesture(inputEvent, selection, rightStart))
            return;

        if (_start is not { } start)
            return;

        if (inputEvent is InputEventMouseMotion motion)
        {
            _pointer = motion.Position;
            _dragging |= start.DistanceSquaredTo(_pointer) >= DragThreshold * DragThreshold;
            QueueRedraw();
        }
        else if (inputEvent is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } button)
        {
            if (!button.Canceled)
            {
                var pointer = button.Position;
                var isBox = _dragging || start.DistanceSquaredTo(pointer) >= DragThreshold * DragThreshold;
                var toggle = button.ShiftPressed;
                var bounds = new Rect2(start, pointer - start).Abs();
                _pending.Enqueue(() => SelectAt(selection, pointer, isBox ? bounds : null, toggle));
            }

            CancelGesture();
            GetViewport().SetInputAsHandled();
        }
    }

    private bool HandleRightGesture(InputEvent input, UnitSelection selection, Vector2 start)
    {
        var viewport = GetViewport();
        if (input is InputEventMouseMotion motion)
        {
            PanTo(start, motion.Position);
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: false } button)
        {
            if (!button.Canceled)
            {
                PanTo(start, button.Position);
                if (!_panning && viewport.GuiGetHoveredControl() is null)
                {
                    AttackMoveArmed = false;
                    var point = button.Position;
                    _pending.Enqueue(() => OrderSelected(selection, point));
                }
            }
            CancelRightGesture();
        }
        else
        {
            return false;
        }

        viewport.SetInputAsHandled();
        return true;
    }

    private void PanTo(Vector2 start, Vector2 pointer)
    {
        if (!_panning && start.DistanceSquaredTo(pointer) < DragThreshold * DragThreshold)
            return;

        _panning = true;
        _camera.DragGround(_rightPointer, pointer);
        _rightPointer = pointer;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_selection is not { } selection)
            return;

        if (_pending.Count != 0)
        {
            while (_pending.TryDequeue(out var update))
                update();
            ShowSelection(selection);
        }

        var viewport = GetViewport();
        if (_panning)
        {
            SetCursor(Input.CursorShape.Drag);
            return;
        }
        if (!_mouseInWindow || !_windowFocused || _start.HasValue || _rightStart.HasValue || AttackMoveArmed
            || viewport.GuiGetHoveredControl() is not null)
        {
            SetCursor(Input.CursorShape.Arrow);
            return;
        }

        using var hit = RaycastOrderTarget(viewport.GetMousePosition());
        var actor = HitActor(hit);
        var repair = FriendlyTank(actor, selection) is not null
            && _units.Any(view => view.Kind == UnitKind.EngineerSquad && selection.Selected.Contains(view.Id));
        var attack = actor is not null && _hostile(actor).HasValue
            && (selection.Selected.IsEmpty || CanAimSelection(selection, actor));
        SetCursor(repair ? Input.CursorShape.Help : attack ? Input.CursorShape.Cross : Input.CursorShape.Arrow);
    }

    private void SetCursor(Input.CursorShape cursor)
    {
        if (_cursor == cursor)
            return;
        _cursor = cursor;
        Input.SetDefaultCursorShape(cursor);
    }

    private void OnFocusExited()
    {
        _windowFocused = false;
        CancelInput();
    }

    private void OnFocusEntered() => _windowFocused = true;

    private void OnMouseExited()
    {
        _mouseInWindow = false;
        CancelRightGesture();
        SetCursor(Input.CursorShape.Arrow);
    }

    private void OnMouseEntered() => _mouseInWindow = true;

    public void ArmAttackMove()
    {
        if (_selection is not { Selected.IsEmpty: false } selection || !HasCombatSelection(selection))
            return;

        CancelGesture();
        ArmedOrder = null;
        AttackMoveArmed = true;
    }

    internal void Arm(PointerOrder order)
    {
        if (_selection is not { Selected.IsEmpty: false })
            return;
        CancelInput();
        ArmedOrder = order;
    }

    internal bool CancelArmedOrder()
    {
        if (!AttackMoveArmed && ArmedOrder is null)
            return false;
        CancelInput();
        return true;
    }

    public void RequestHoldPosition()
    {
        if (_selection is not { } selection)
            return;

        CancelInput();
        _pending.Enqueue(() =>
        {
            if (!selection.Selected.IsEmpty)
                _hold(selection.Selected);
        });
    }

    internal void CancelConstructionInput() => CancelInput();

    public void ResetForLoad()
    {
        _pending.Clear();
        CancelInput();
        _selection?.Reset();
    }

    public void RefreshSelection()
    {
        if (_selection is not { } selection)
            return;

        selection.Select(selection.Selected);
        if (selection.Selected.IsEmpty)
            CancelArmedOrder();
        ShowSelection(selection);
    }

    private void ShowSelection(UnitSelection selection)
    {
        foreach (var unit in _units)
            unit.ShowSelection(selection.Selected.Contains(unit.Id));
    }

    public override void _Draw()
    {
        if (_dragging && _start is { } start)
        {
            var bounds = new Rect2(start, _pointer - start).Abs();
            DrawRect(bounds, BoxFill);
            DrawRect(bounds, BoxColor, filled: false, width: 1f);
        }
    }

    private void SelectAt(UnitSelection selection, Vector2 point, Rect2? box, bool toggle)
    {
        if (box is { } bounds)
        {
            _selectBuilding(null);
            selection.Select(BoxHits(bounds), toggle);
            return;
        }

        using var hit = RaycastOrderTarget(point);
        if (_selectBuilding(HitActor(hit)))
            selection.Select([]);
        else
            selection.Select(ClickHits(point), toggle);
    }

    private IEnumerable<EntityId> ClickHits(Vector2 point)
    {
        using var hit = Raycast(point, UnitView.PickingLayer);
        if (hit is not null && hit.TryGetValue("collider", out var collider) && collider.AsGodotObject() is UnitView unit)
            yield return unit.Id;
    }

    private void OrderSelected(UnitSelection selection, Vector2 point, bool attackMove = false,
        PointerOrder? direct = null)
    {
        if (selection.Selected.IsEmpty)
            return;

        if (!attackMove && direct is not (PointerOrder.Attack or PointerOrder.Repair) && selection.Selected.All(id => _units.Any(view => view.Id == id && view.Kind.IsAirborne())))
        {
            var viewport = GetViewport();
            if (viewport.GetCamera3D() is { } camera && viewport.GetVisibleRect().HasPoint(point)
                && new Plane(Vector3.Up, 0f).IntersectsRay(camera.ProjectRayOrigin(point),
                    camera.ProjectRayNormal(point)) is { } flightTarget)
                _move(selection.Selected, new SimVector(flightTarget.X, flightTarget.Z), false);
            else
                _reject("outside_battlefield");
            return;
        }

        using var hit = RaycastOrderTarget(point);
        if (hit is null || HitActor(hit) is not { } actor)
        {
            _reject("outside_battlefield");
            return;
        }

        if (!attackMove && direct != PointerOrder.Move && TryOrderActor(selection, actor, direct))
            return;
        if (direct is PointerOrder.Attack or PointerOrder.Repair)
        {
            _reject(direct == PointerOrder.Attack ? "invalid_target" : "invalid_repair_target");
            return;
        }

        if (actor == _ground)
        {
            var target = hit["position"].AsVector3();
            _move(selection.Selected, new SimVector(target.X, target.Z), attackMove);
        }
        else if (_formations && GetViewport().GetCamera3D() is { } camera
            && new Plane(Vector3.Up, 0f).IntersectsRay(camera.ProjectRayOrigin(point),
                camera.ProjectRayNormal(point)) is { } adjusted)
        {
            // The advanced planner may find nearby slots or accept only the independent air group.
            _move(selection.Selected, new SimVector(adjusted.X, adjusted.Z), attackMove);
        }
        else
        {
            _reject("blocked_ground");
        }
    }

    internal void OrderFromMap(SimVector destination, GodotObject? actor, bool attackMove)
    {
        if (_selection is not { Selected.IsEmpty: false } selection)
            return;
        var direct = ArmedOrder;
        CancelInput();
        _pending.Enqueue(() =>
        {
            if (selection.Selected.IsEmpty)
                return;
            if (!attackMove && direct != PointerOrder.Move && actor is not null
                && IsInstanceValid(actor) && TryOrderActor(selection, actor, direct))
                return;
            if (direct is PointerOrder.Attack or PointerOrder.Repair)
                _reject(direct == PointerOrder.Attack ? "invalid_target" : "invalid_repair_target");
            else
                _move(selection.Selected, destination, attackMove);
        });
    }

    private bool TryOrderActor(UnitSelection selection, GodotObject actor, PointerOrder? direct)
    {
        if (direct is null && _economicOrder?.Invoke(actor, selection.Selected) == true)
            return true;

        if (direct != PointerOrder.Repair && _hostile(actor) is { } targetId)
        {
            var combat = _units.Where(view => selection.Selected.Contains(view.Id)
                && (_combat is { } profile ? profile.CanTarget(view.Kind,
                    actor is UnitView target && target.Kind.IsAirborne() ? TargetDomain.Air : TargetDomain.Ground)
                    : view.Kind.CanAttack())).Select(view => view.Id).ToArray();
            if (combat.Length == 0)
                _reject("unit_cannot_attack");
            else
            {
                _attack(combat, targetId);
                if (combat.Length < selection.Selected.Length)
                    _reject("partial_attack");
            }
            return true;
        }

        if (direct == PointerOrder.Attack || FriendlyTank(actor, selection) is not { } tank)
            return false;
        var engineers = _units.Where(view => view.Kind == UnitKind.EngineerSquad && selection.Selected.Contains(view.Id))
            .Select(view => view.Id).ToArray();
        if (engineers.Length == 0)
            _reject("blocked_ground");
        else
            _repair(engineers, tank.Id);
        return true;
    }

    private Godot.Collections.Dictionary? RaycastOrderTarget(Vector2 point) =>
        Raycast(point, _ground.CollisionLayer | UnitView.PickingLayer);

    private static GodotObject? HitActor(Godot.Collections.Dictionary? hit) =>
        hit is not null && hit.TryGetValue("collider", out var collider) ? collider.AsGodotObject() : null;

    private Godot.Collections.Dictionary? Raycast(Vector2 point, uint mask)
    {
        var viewport = GetViewport();
        if (!viewport.GetVisibleRect().HasPoint(point) || viewport.GetCamera3D() is not { } camera)
            return null;

        var start = camera.ProjectRayOrigin(point);
        var end = start + camera.ProjectRayNormal(point) * camera.Far;
        using var query = PhysicsRayQueryParameters3D.Create(start, end, mask);
        return camera.GetWorld3D().DirectSpaceState.IntersectRay(query);
    }

    private IEnumerable<EntityId> BoxHits(Rect2 box)
    {
        var viewport = GetViewport();
        if (viewport.GetCamera3D() is not { } camera)
            yield break;

        var bounds = viewport.GetVisibleRect().Intersection(box);
        foreach (var unit in _units)
        {
            var center = unit.SelectionCenter;
            if (!camera.IsPositionBehind(center) && bounds.HasPoint(camera.UnprojectPosition(center)))
                yield return unit.Id;
        }
    }

    private void CancelInput()
    {
        AttackMoveArmed = false;
        ArmedOrder = null;
        CancelGesture();
        CancelRightGesture();
        SetCursor(Input.CursorShape.Arrow);
    }

    private bool CanAimSelection(UnitSelection selection, GodotObject actor)
    {
        if (_combat is not { } profile)
            return HasCombatSelection(selection);
        var domain = actor is UnitView view && view.Kind.IsAirborne() ? TargetDomain.Air : TargetDomain.Ground;
        return _units.Where(view => selection.Selected.Contains(view.Id)).All(view => profile.CanTarget(view.Kind, domain));
    }

    private bool HasCombatSelection(UnitSelection selection) =>
        _units.Any(view => (_combat is { } profile ? !profile.Units[view.Kind].Weapons.IsEmpty
            : view.Kind.CanAttack()) && selection.Selected.Contains(view.Id));

    private static UnitView? FriendlyTank(GodotObject? actor, UnitSelection selection) =>
        actor is UnitView { Kind: UnitKind.Tank } tank && selection.CanSelect(tank.Id) ? tank : null;

    private void CancelRightGesture()
    {
        _rightStart = null;
        _panning = false;
        if (_camera is not null)
            _camera.RightButtonHeld = false;
    }

    private void CancelGesture()
    {
        _start = null;
        _dragging = false;
        QueueRedraw();
    }
}
