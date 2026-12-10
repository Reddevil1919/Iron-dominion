using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed class ConstructionSiteView
{
    private readonly int _duration;
    private readonly MeshInstance3D _frame;
    private readonly MeshInstance3D _cladding;
    private readonly Label3D _progress;
    private bool _waiting;
    private long _displayedPercent = -1;

    public Node3D Root { get; } = new() { Name = "ConstructionSite" };

    public ConstructionSiteView(DepotBuildingArt art, BuildingKind kind, ConstructionDefinition plan, Color team)
    {
        _duration = plan.BuildTicks;
        var (foundation, frame, cladding) = art.ConstructionLayers(kind, plan, team);
        Root.AddChild(new MeshInstance3D { Name = "Foundations", Mesh = foundation });
        _frame = new MeshInstance3D { Name = "Structure", Mesh = frame };
        _cladding = new MeshInstance3D { Name = "Finishing", Mesh = cladding };
        _progress = new Label3D
        {
            Name = "Progress", Position = Vector3.Up * (ConstructionModels.Height(kind) + 0.6f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = 0.053f,
            FontSize = 25, OutlineSize = 7, Modulate = HudStyle.Amber
        };
        Root.AddChild(_frame);
        Root.AddChild(_cladding);
        Root.AddChild(_progress);
    }

    public void Update(int remainingTicks, bool waiting = false)
    {
        var percent = (_duration - remainingTicks) * 100L / _duration;
        if (percent == _displayedPercent && waiting == _waiting)
            return;

        _waiting = waiting;
        _displayedPercent = percent;
        _frame.Visible = percent >= 35;
        _cladding.Visible = percent >= 75;
        var stage = _cladding.Visible ? "Finishing" : _frame.Visible ? "Structure" : "Foundations";
        _progress.Text = waiting ? $"Awaiting builder · {percent}%" : $"{stage} · {percent}%";
    }
}
