using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed class FormationFeedback
{
    private readonly ImmediateMesh _mesh = new();
    private long _expires;
    public OptionButton Selector { get; } = new() { Name = "FormationChoice", FocusMode = Control.FocusModeEnum.None };
    public FormationKind Choice => (FormationKind)Selector.GetSelectedId();

    public FormationFeedback(Node3D battlefield, Node canvas, bool commandDock = false)
    {
        foreach (var kind in Enum.GetValues<FormationKind>())
            Selector.AddItem(kind.ToString(), (int)kind);
        Selector.Select((int)FormationKind.Box);
        Selector.TooltipText = "Formation applied to your next move or attack-move";
        Selector.Position = new Vector2(24, 42);
        canvas.AddChild(Selector);
        if (commandDock)
        {
            HudStyle.StyleButton(Selector);
            Selector.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomRight);
            Selector.OffsetLeft = -331;
            Selector.OffsetRight = -209;
            Selector.OffsetTop = -46;
            Selector.OffsetBottom = -12;
        }
        battlefield.AddChild(new MeshInstance3D
        {
            Name = "FormationPreview",
            Mesh = _mesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                VertexColorUseAsAlbedo = true }
        });
    }

    public void Show(FormationPlan plan, long tick)
    {
        _mesh.ClearSurfaces();
        _mesh.SurfaceBegin(Mesh.PrimitiveType.Lines);
        var center = Point(plan.Center);
        var forward = Point(plan.Forward) with { Y = 0 };
        var end = center + forward * 4;
        var right = forward.Cross(Vector3.Up);
        Line(center, end, Colors.White);
        Line(end, end - forward + right, Colors.White);
        Line(end, end - forward - right, Colors.White);
        foreach (var actor in plan.Actors)
        {
            if (actor.Status == MoveActorStatus.Rejected)
                continue;
            var point = Point(actor.Destination);
            var color = actor.Status == MoveActorStatus.Accepted ? Colors.PaleGreen : Colors.Gold;
            Line(point - Vector3.Right * 0.6f, point + Vector3.Right * 0.6f, color);
            Line(point - Vector3.Forward * 0.6f, point + Vector3.Forward * 0.6f, color);
        }
        _mesh.SurfaceEnd();
        _expires = tick + 75;
    }

    public void Update(long tick)
    {
        if (_expires > 0 && tick >= _expires)
            Clear();
    }

    public void Clear()
    {
        _mesh.ClearSurfaces();
        _expires = 0;
    }

    private void Line(Vector3 from, Vector3 to, Color color)
    {
        _mesh.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(from);
        _mesh.SurfaceSetColor(color);
        _mesh.SurfaceAddVertex(to);
    }

    private static Vector3 Point(SimVector point) => new(point.X, 0.18f, point.Z);
}
