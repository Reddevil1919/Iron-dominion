using Godot;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Infrastructure.Scenarios;
using NumericsVector = System.Numerics.Vector2;

namespace IronDominion.Game;

internal partial class TacticalMinimap : Control
{
    private static readonly Color Friendly = new("73c9ff");
    private static readonly Color Hostile = new("ff8269");
    private static readonly Color Stock = new("eecb75");
    private static readonly Color Alert = new("ffba54");
    private readonly Vector2[] _outlines = new Vector2[5];
    private readonly Color[] _terrain = new Color[BattlefieldFog.Resolution * BattlefieldFog.Resolution];
    private readonly List<MapMarker> _markers = [];
    private ConstructionBounds _bounds;
    private RtsCamera _camera = null!;
    private Image? _image;
    private ImageTexture? _texture;
    private long _fogRevision = -1;
    private bool _dragging;
    private Action<SimVector, EntityId?, string?, bool> _order = null!;
    private Func<bool> _attackArmed = null!;
    private Func<bool> _positionOrderArmed = null!;

    internal void Initialize(ScenarioDefinition scenario, RtsCamera camera,
        Action<SimVector, EntityId?, string?, bool> order, Func<bool> attackArmed, Func<bool> positionOrderArmed)
    {
        _bounds = scenario.Bounds.ToSimulation();
        _camera = camera;
        _order = order;
        _attackArmed = attackArmed;
        _positionOrderArmed = positionOrderArmed;
        CustomMinimumSize = new(174, 158);
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Nearest;
        var resolution = BattlefieldFog.Resolution;
        for (var z = 0; z < resolution; z++)
        for (var x = 0; x < resolution; x++)
        {
            var min = _bounds.Minimum;
            var max = _bounds.Maximum;
            var point = new SimVector(Mathf.Lerp(min.X, max.X, (x + 0.5f) / resolution),
                Mathf.Lerp(min.Z, max.Z, (z + 0.5f) / resolution));
            _terrain[z * resolution + x] = scenario.Obstacles.Any(obstacle => obstacle.Bounds.ToSimulation().Contains(point))
                ? new Color("a39478") : new Color("686955");
        }
        _image = Image.CreateEmpty(resolution, resolution, false, Image.Format.Rgb8);
        _texture = ImageTexture.CreateFromImage(_image);
    }

    internal void Refresh(PlayerObservation observation, BattlefieldFog fog, IReadOnlySet<EntityId> selected,
        IReadOnlyList<TacticalAlert> alerts)
    {
        if (_fogRevision != fog.Revision && _image is not null && _texture is not null)
        {
            _fogRevision = fog.Revision;
            var resolution = BattlefieldFog.Resolution;
            var cells = fog.Cells;
            for (var z = 0; z < resolution; z++)
            for (var x = 0; x < resolution; x++)
            {
                var index = z * resolution + x;
                var color = cells[index] switch
                {
                    0 => new Color("172128"),
                    128 => _terrain[index].Darkened(0.56f),
                    _ => _terrain[index]
                };
                _image.SetPixel(x, z, color);
            }
            _texture.Update(_image);
        }

        _markers.Clear();
        foreach (var sector in observation.Sectors)
        {
            if (fog.HasExplored(sector.Position))
            {
                var owner = fog.CanSeeGround(sector.Position) || sector.Owner == observation.Player ? sector.Owner : null;
                _markers.Add(new(sector.Position, owner is null ? new Color("bbc0b6")
                    : owner == observation.Player ? Friendly : Hostile, MarkerShape.Ring));
            }
        }

        if (observation.Economy is { } economy)
            foreach (var source in economy.Resources)
            {
                var visible = fog.CanSeeGround(source.Position);
                var stock = visible ? economy.Stocks.FirstOrDefault(node => node.Id == source.Id) : null;
                _markers.Add(new(source.Position, Stock, stock is { Available: 0, Reserved: 0 }
                    ? MarkerShape.Ring : MarkerShape.Diamond, Resource: source.Id));
            }
        foreach (var building in observation.Buildings)
        {
            var marked = selected.Contains(building.Id);
            _markers.Add(new(building.Position, marked ? Colors.White : Friendly, MarkerShape.Square, building.Id));
            if (building.Rally is { } rally)
                _markers.Add(new(rally, marked ? Colors.White : Friendly, MarkerShape.Cross));
        }
        foreach (var unit in observation.Units)
            _markers.Add(new(unit.Position, selected.Contains(unit.Id) ? Colors.White : Friendly, MarkerShape.Dot, unit.Id));
        foreach (var contact in observation.Contacts)
            _markers.Add(new(contact.Position, Hostile, MarkerShape.Cross, contact.Id));
        foreach (var alert in alerts)
            _markers.Add(new(alert.Position, Alert, MarkerShape.Alert));
        QueueRedraw();
    }

#if DEBUG
    public int[] MarkerEntityIds() => _markers.Where(marker => marker.Entity.HasValue)
        .Select(marker => marker.Entity!.Value.Value).ToArray();

    public Vector2 ProjectWorld(Vector2 world) => ToGodot(Project().ToMap(new SimVector(world.X, world.Y)));
#endif

    internal void RemoveHiddenContacts(IReadOnlySet<EntityId> visible)
    {
        if (_markers.RemoveAll(marker => marker.Color == Hostile && marker.Entity is { } entity && !visible.Contains(entity)) > 0)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_texture is not { } texture)
            return;

        var projection = Project();
        var area = new Rect2(ToGodot(projection.Origin), ToGodot(projection.Size));
        DrawTextureRect(texture, area, false);
        foreach (var marker in _markers)
            DrawMarker(ToGodot(projection.ToMap(marker.Position)), marker);

        for (var i = 0; i < 4; i++)
            if (_camera.TryGroundCorner(i, out var corner))
            {
                var position = ToGodot(projection.ToMap(corner));
                _outlines[i] = position.Clamp(area.Position, area.End);
            }
        _outlines[4] = _outlines[0];
        DrawPolyline(_outlines, Colors.White, 1);
        DrawRect(area, new Color("9eb7ba"), false, 1);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex is MouseButton.Left or MouseButton.Right)
        {
            AcceptEvent();
            if (!mouse.Pressed)
            {
                if (mouse.ButtonIndex == MouseButton.Left)
                    _dragging = false;
                return;
            }
            if (!Project().TryToWorld(ToNumerics(mouse.Position), out var point))
                return;
            var attackMove = _attackArmed();
            if (mouse.ButtonIndex == MouseButton.Left && !attackMove && !_positionOrderArmed())
            {
                _dragging = true;
                _camera.FocusOn(point);
                return;
            }
            var target = _markers.Where(marker => marker.Entity.HasValue || marker.Resource is not null)
                .Select(marker => (Marker: marker, Distance: ToGodot(Project().ToMap(marker.Position)).DistanceSquaredTo(mouse.Position)))
                .Where(marker => marker.Distance <= 36).OrderBy(marker => marker.Distance)
                .Select(marker => marker.Marker).FirstOrDefault();
            _order(point, target.Entity, target.Resource, attackMove);
        }
        else if (@event is InputEventMouseMotion drag && _dragging)
        {
            AcceptEvent();
            _dragging = (drag.ButtonMask & MouseButtonMask.Left) != 0;
            if (_dragging && Project().TryToWorld(ToNumerics(drag.Position), out var point, clamp: true))
                _camera.FocusOn(point);
        }
    }

    internal string StatusAt(Vector2 position, PlayerObservation observation, BattlefieldFog fog)
    {
        if (observation.Economy is not { } economy)
            return "";
        foreach (var source in economy.Resources)
        {
            if (ToGodot(Project().ToMap(source.Position)).DistanceSquaredTo(position) > 49)
                continue;
            var stock = fog.CanSeeGround(source.Position) ? economy.Stocks.FirstOrDefault(node => node.Id == source.Id) : null;
            return stock is null ? "Surveyed reserve · stock out of sight"
                : $"Resource reserve · {stock.Available + stock.Reserved} remaining";
        }
        return "";
    }

    public override void _ExitTree()
    {
        _texture?.Dispose();
        _image?.Dispose();
    }

    private void DrawMarker(Vector2 point, MapMarker marker)
    {
        switch (marker.Shape)
        {
            case MarkerShape.Square:
                DrawRect(new Rect2(point - Vector2.One * 2.4f, Vector2.One * 4.8f), marker.Color);
                break;
            case MarkerShape.Cross:
                DrawLine(point - new Vector2(2, 2), point + new Vector2(2, 2), marker.Color, 1);
                DrawLine(point - new Vector2(-2, 2), point + new Vector2(-2, 2), marker.Color, 1);
                break;
            case MarkerShape.Diamond:
                DrawRect(new Rect2(point - Vector2.One * 3, Vector2.One * 6), marker.Color, false, 1);
                break;
            case MarkerShape.Alert:
                DrawArc(point, 5, 0, Mathf.Tau, 10, marker.Color, 1.5f);
                DrawLine(point - new Vector2(0, 2), point + new Vector2(0, 2), marker.Color, 1);
                break;
            case MarkerShape.Ring:
                DrawArc(point, 3.5f, 0, Mathf.Tau, 8, marker.Color, 1);
                break;
            default:
                DrawCircle(point, marker.Color == Colors.White ? 2.7f : 1.8f, marker.Color);
                break;
        }
    }

    private MinimapProjection Project() => new(_bounds, ToNumerics(Size));
    private static Vector2 ToGodot(NumericsVector vector) => new(vector.X, vector.Y);
    private static NumericsVector ToNumerics(Vector2 vector) => new(vector.X, vector.Y);
    private enum MarkerShape { Dot, Square, Cross, Diamond, Ring, Alert }
    private readonly record struct MapMarker(SimVector Position, Color Color, MarkerShape Shape,
        EntityId? Entity = null, string? Resource = null);
}

internal readonly record struct TacticalAlert(string Code, string Text, SimVector Position, long Tick);
