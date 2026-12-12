using Godot;
using IronDominion.Infrastructure.Scenarios;

namespace IronDominion.Game;

public partial class RtsCamera : Node3D
{
    private float _minZoomSize;
    private float _maxZoomSize;
    private const float ZoomStep = 0.85f;
    private const float PanSpeedFactor = 0.60f;
    private const float EdgeMarginPixels = 24f;

    [Export] private Camera3D _view = null!;
    private Rect2 _panBounds;
    private float _groundHeight;
    internal bool RightButtonHeld { get; set; }

    internal void Configure(ScenarioCamera camera, Aabb bounds)
    {
        _groundHeight = bounds.End.Y;
        _panBounds = new Rect2(bounds.Position.X, bounds.Position.Z, bounds.Size.X, bounds.Size.Z);
        Position = new Vector3(camera.Focus.X, 0f, camera.Focus.Z);
        _view.Position = new Vector3(camera.OffsetX, camera.OffsetY, camera.OffsetZ);
        _view.Rotation = new Vector3(camera.Pitch, camera.Yaw, 0);
        _view.Size = camera.Zoom;
        _minZoomSize = camera.MinimumZoom;
        _maxZoomSize = camera.MaximumZoom;
    }

    internal void FrameOpening(IronDominion.Domain.SimVector focus, float metres)
    {
        FocusOn(focus);
        _view.Size = Mathf.Clamp(metres, _minZoomSize, _maxZoomSize);
    }

    public override void _Process(double delta)
    {
        if (RightButtonHeld)
            return;

        var direction = Input.GetVector("camera_pan_left", "camera_pan_right", "camera_pan_up", "camera_pan_down");
        if (Input.IsActionPressed("order_attack_move", exactMatch: true) && !Input.IsPhysicalKeyPressed(Key.Left))
        {
            direction = new Vector2(Input.GetActionStrength("camera_pan_right"),
                Input.GetAxis("camera_pan_up", "camera_pan_down")).LimitLength();
        }
        if (direction == Vector2.Zero)
            direction = GetEdgePanDirection();
        if (direction == Vector2.Zero)
            return;

        var basis = _view.GlobalBasis;
        var right = new Vector2(basis.X.X, basis.X.Z).Normalized();
        var back = new Vector2(basis.Z.X, basis.Z.Z).Normalized();
        var displacement = (right * direction.X + back * direction.Y) * (_view.Size * PanSpeedFactor * (float)delta);
        Pan(displacement);
    }

    internal void FocusOn(IronDominion.Domain.SimVector position) =>
        Pan(new Vector2(position.X - GlobalPosition.X, position.Z - GlobalPosition.Z));

    internal bool TryGroundCorner(int corner, out IronDominion.Domain.SimVector position)
    {
        var viewport = GetViewport().GetVisibleRect();
        var screen = corner switch
        {
            0 => viewport.Position,
            1 => new Vector2(viewport.End.X, viewport.Position.Y),
            2 => viewport.End,
            _ => new Vector2(viewport.Position.X, viewport.End.Y)
        };
        var hit = new Plane(Vector3.Up, _groundHeight).IntersectsRay(_view.ProjectRayOrigin(screen), _view.ProjectRayNormal(screen));
        position = hit is { } value ? new(value.X, value.Z) : default;
        return hit.HasValue;
    }

    internal void DragGround(Vector2 previous, Vector2 current)
    {
        var plane = new Plane(Vector3.Up, _groundHeight);
        if (plane.IntersectsRay(_view.ProjectRayOrigin(previous), _view.ProjectRayNormal(previous)) is { } before
            && plane.IntersectsRay(_view.ProjectRayOrigin(current), _view.ProjectRayNormal(current)) is { } after)
            Pan(new Vector2(before.X - after.X, before.Z - after.Z));
    }

    private void Pan(Vector2 displacement)
    {
        var focus = GlobalPosition;
        GlobalPosition = new Vector3(
            Mathf.Clamp(focus.X + displacement.X, _panBounds.Position.X, _panBounds.End.X),
            focus.Y,
            Mathf.Clamp(focus.Z + displacement.Y, _panBounds.Position.Y, _panBounds.End.Y));
    }

    public override void _UnhandledInput(InputEvent inputEvent)
    {
        if (inputEvent is not InputEventMouseButton { Pressed: true } wheel)
            return;

        var direction = wheel.ButtonIndex switch
        {
            MouseButton.WheelUp => 1,
            MouseButton.WheelDown => -1,
            _ => 0
        };
        if (direction == 0)
            return;

        var steps = wheel.Factor > 0 ? wheel.Factor : 1f;
        _view.Size = Mathf.Clamp(_view.Size * Mathf.Pow(ZoomStep, direction * steps), _minZoomSize, _maxZoomSize);
        GetViewport().SetInputAsHandled();
    }

    private Vector2 GetEdgePanDirection()
    {
        if (!GetWindow().HasFocus())
            return Vector2.Zero;

        var viewport = GetViewport();
        var rect = viewport.GetVisibleRect();
        var pointer = viewport.GetMousePosition();
        if (!rect.HasPoint(pointer))
            return Vector2.Zero;

        var margin = Mathf.Min(EdgeMarginPixels, Mathf.Min(rect.Size.X, rect.Size.Y) / 4f);
        return new Vector2(
            EdgeDirection(pointer.X, rect.Position.X, rect.End.X, margin),
            EdgeDirection(pointer.Y, rect.Position.Y, rect.End.Y, margin)).LimitLength();
    }

    private static int EdgeDirection(float pointer, float start, float end, float margin)
    {
        if (pointer < start + margin)
            return -1;
        return pointer >= end - margin ? 1 : 0;
    }
}
