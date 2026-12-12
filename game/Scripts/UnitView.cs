using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

public partial class UnitView : StaticBody3D
{
    public const int PickingLayerNumber = 2;
    public const uint PickingLayer = 1u << (PickingLayerNumber - 1);
    private const float ShotAimDuration = 0.48f;

    private MeshInstance3D _ring = null!;
    private Label3D? _coverIndicator;
    private InfantryMotion? _infantry;
    private TankMotion? _tank;
    private HelicopterMotion? _helicopter;
    private long? _launchTick;
    private Label3D? _cargo;
    private MeshInstance3D? _cargoCrate;
    internal void ShowCargo(int cargo, LogisticsPhase phase)
    {
        if (_cargo is null)
        {
            _cargo = new Label3D { Name = "Cargo", Position = Vector3.Up * 3.2f, FontSize = 21, OutlineSize = 4,
                PixelSize = 0.05f, Modulate = Colors.Gold, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled };
            AddChild(_cargo);
            _cargoCrate = new MeshInstance3D
            {
                Name = "SupplyCargo", Position = new Vector3(0, 1.65f, 0.85f),
                Mesh = new BoxMesh { Size = new Vector3(1.3f, 0.64f, 1.65f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("aa8548"), Roughness = 0.9f }
            };
            _model.AddChild(_cargoCrate);
        }
        _cargoCrate!.Visible = cargo > 0;
        _cargoCrate.Scale = phase == LogisticsPhase.Unloading ? new Vector3(1, 1.15f, 1) : Vector3.One;
        _cargo.Visible = cargo > 0 || phase is LogisticsPhase.Loading or LogisticsPhase.Unloading;
        _cargo.Text = phase switch
        {
            LogisticsPhase.Loading => "Loading",
            LogisticsPhase.Unloading => $"Unloading {cargo}",
            _ => cargo.ToString()
        };
    }

    private Node3D _model = null!;
    private MeshInstance3D? _airDefense;
    private float _movementHeading;
    private Node3D? _tankAimTarget;
    private float _speed;
    private float _poseElapsed;
    internal int VisualLevel { get; private set; }
    private float _shotTime;
    private bool _covered;
    private bool _suppressed;
    private MeshInstance3D? _repairArmor;
    private long _repairTick;

    public EntityId Id { get; private set; }
    public UnitKind Kind { get; private set; }
    public PlayerId Player { get; private set; }

    public Vector3 ShotOrigin(int rifle = 0) => _tank?.Muzzle ?? _infantry?.Muzzle(rifle) ?? _model.ToGlobal(new Vector3(0, 2.2f, -0.64f));
    internal Vector3 RifleOrigin(int rifle) => _tank?.SecondaryMuzzle ?? ShotOrigin(rifle);

    internal void SetVisualLod(int level)
    {
        if (VisualLevel == level)
            return;
        VisualLevel = level;
        _tank?.SetLod(level);
        _infantry?.SetLod(level);
    }

    public Mesh? TurretMesh => _tank?.TurretMesh;
    internal MeshInstance3D? ArmorMesh => _tank?.Hull ?? _airDefense;
    internal Transform3D ContactPose => _model.GetGlobalTransformInterpolated();
    internal Vector3? EngineSmokeOrigin => _tank?.EngineSmokeOrigin;
    internal Vector3 TrackForward => -_model.GlobalBasis.Z;
    internal Vector3 RearTrack(int side) => _model.ToGlobal(new Vector3(side * TankArt.TrackGauge, 0f, 2.08f));

    public Vector3 SelectionCenter => GlobalPosition + Vector3.Up;

    internal static UnitView Create(Unit unit, UnitArt art)
    {
        var tank = unit.Kind == UnitKind.Tank;
        var aircraft = unit.Kind.IsAirborne();
        var view = new UnitView
        {
            Name = $"Unit{unit.Id.Value}",
            Id = unit.Id,
            _launchTick = unit.LaunchTick,
            Kind = unit.Kind,
            Player = unit.Owner!.Value,
            Position = new Vector3(unit.Position.X, 0f, unit.Position.Z),
            CollisionLayer = PickingLayer,
            CollisionMask = 0
        };
        view.AddChild(new CollisionShape3D
        {
            Position = Vector3.Up * 1.5f,
            Shape = new BoxShape3D
            {
                Size = aircraft ? new Vector3(3.2f, 3, 7) : tank ? new Vector3(7, 3, 6) : new Vector3(5, 3, 5)
            }
        });
        view.AddChild(new MeshInstance3D
        {
            Name = "SelectionRing",
            Position = Vector3.Up * 0.12f,
            Mesh = SelectionMarker.Mesh(tank || aircraft ? 3.45f : unit.Kind.UsesCover() ? 3.95f : 2.70f),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color("b4c4a4"),
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        });
        view._ring = view.GetNode<MeshInstance3D>("SelectionRing");

        var heading = view.Player.Value == 1 ? -Mathf.Pi / 2f : Mathf.Pi / 2f;
        view._movementHeading = heading;
        view._model = new Node3D { Name = "Model", Rotation = new Vector3(0f, heading, 0f) };
        view.AddChild(view._model);
        if (tank)
            view._tank = new TankMotion(view._model, art.Tank, unit.HitPoints);
        else if (unit.Kind == UnitKind.MobileAirDefense)
        {
            view._airDefense = new MeshInstance3D { Name = "AirDefenseCarrier", Mesh = art.AirDefense, MaterialOverride = art.SupportFinish };
            view._model.AddChild(view._airDefense);
        }
        else if (unit.Kind is UnitKind.SupplyTruck or UnitKind.ConstructionBulldozer)
        {
            view._airDefense = new MeshInstance3D { Name = "UtilityVehicle", Mesh = art.UtilityModel(unit.Kind == UnitKind.ConstructionBulldozer), MaterialOverride = art.SupportFinish };
            view._model.AddChild(view._airDefense);
        }
        else if (aircraft)
            view._helicopter = new HelicopterMotion(view._model, art.Identification, art.Desert);
        else
            view.AddInfantry(art);

        return view;
    }

    public void ShowSelection(bool selected) => _ring.Visible = selected;

    public float ApplyPosition(Vector3 position, float tickRate)
    {
        var step = (position - Position) with { Y = 0 };
        var distance = step.Length();
        _speed = distance * tickRate;
        if (_speed > 0.05f)
            _movementHeading = Heading(step);
        Position = position;
        return distance;
    }

    internal void UpdateRotors(long tick, double tickRate) =>
        _helicopter?.UpdateRotors(_launchTick is { } launch
            ? (tick - launch) / tickRate : tick / tickRate + 2);

    internal float? AdvanceTreadMarks(float distance) => _tank?.AdvanceTreadMarks(distance);

    internal Vector3? TakeFootfall() => _infantry?.TakeFootfall();

    internal void ShowTankDamage(int hitPoints) => _tank?.ShowDamage(hitPoints);

    internal void ShowRepair(MeshInstance3D? armor, long tick)
    {
        _repairArmor = armor;
        _repairTick = tick;
    }

    internal bool TorchAt(Vector3 contact) => _infantry?.TorchAt(contact) == true;

    internal SurfaceImpact WeldContact(MeshInstance3D armor, double tick)
    {
        var direction = armor.GlobalPosition - GlobalPosition;
        var lead = InfantryRig.Formation[0].Rotated(Vector3.Up, Heading(direction));
        var seam = Mathf.Sin((float)(tick % 160) * Mathf.Tau / 40f) * 0.22f;
        return DepotImpactSurfaces.WeldOnArmor(armor, GlobalPosition + lead, seam);
    }

    internal InfantryMotion? DetachInfantry(Node3D parent)
    {
        if (_infantry is not { } infantry)
            return null;

        _model.Reparent(parent);
        _model.ResetPhysicsInterpolation();
        _infantry = null;
        SetProcess(false);
        return infantry;
    }

    internal EntityId? LastTankTarget { get; private set; }

    internal void ClearShotTarget() => LastTankTarget = null;

    internal void ShowTankAim(Node3D? target) => _tankAimTarget = target;

    public void PlayShot(Vector3 origin, Vector3 target, EntityId targetId)
    {
        var direction = target - origin;
        if (new Vector2(direction.X, direction.Z).LengthSquared() < 0.001f)
            return;

        var aim = Heading(direction);
        _shotTime = ShotAimDuration;
        if (_infantry is { } infantry)
        {
            if (_speed < 0.05f)
                _movementHeading = aim;
            infantry.BeginBurst();
        }
        else if (_airDefense is not null)
        {
            if (_speed < 0.05f)
                _movementHeading = aim;
        }
        else if (_tank is { } tank)
        {
            LastTankTarget = targetId;
            tank.Fire(_model.Rotation.Y, aim);
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
            return;

        var seconds = (float)delta;
        var aiming = _shotTime > 0f;
        var recoil = Mathf.Clamp((_shotTime - 0.27f) / 0.21f, 0f, 1f);
        var weld = GodotObject.IsInstanceValid(_repairArmor) && _repairArmor is { } armor
            ? WeldContact(armor, _repairTick + Engine.GetPhysicsInterpolationFraction()).Point : (Vector3?)null;
        // Infantry travel heading and shot timing are independent while the squad moves.
        var desiredHeading = weld is { } contact ? Heading(contact - GlobalPosition) : _movementHeading;
        var previousHeading = _model.Rotation.Y;
        var turn = 1f - Mathf.Exp(-seconds * 11f);
        var rotation = Mathf.AngleDifference(previousHeading, desiredHeading) * turn;
        if (_infantry is not null)
            rotation = Mathf.Clamp(rotation, -InfantryMotion.MaxTurnRate * seconds, InfantryMotion.MaxTurnRate * seconds);
        var heading = previousHeading + rotation;
        _model.Rotation = new Vector3(0f, heading, 0f);
        if (_tank is { } tank)
            tank.Update(seconds, _speed, previousHeading, heading, TankAimHeading(), TankAimPitch(), recoil);
        else if (_helicopter is { } helicopter)
            helicopter.UpdateTilt(seconds, _speed);
        else if (_infantry is { } infantry && seconds > 0f)
        {
            // Planted contacts and transitions must follow every rendered movement step.
            var farIdle = VisualLevel == 2 && !aiming && !_covered && !_suppressed && weld is null
                && _speed < 0.05f && Mathf.Abs(rotation) < 0.0001f;
            _poseElapsed += seconds;
            if (farIdle && _poseElapsed < 1f / 24)
                return;
            var poseStep = farIdle ? _poseElapsed : seconds;
            _poseElapsed = 0;
            var localVelocity = Vector3.Forward.Rotated(Vector3.Up, _movementHeading - heading) * _speed;
            infantry.Update(poseStep, localVelocity, rotation / seconds,
                aiming ? ShotAimDuration - _shotTime : null, _covered, _suppressed, weld);
        }
        _shotTime = Mathf.Max(0f, _shotTime - seconds);
    }

    private float? TankAimHeading()
    {
        if (!GodotObject.IsInstanceValid(_tankAimTarget) || _tankAimTarget is not { } target)
            return null;

        var direction = target.GetGlobalTransformInterpolated().Origin - GetGlobalTransformInterpolated().Origin;
        return new Vector2(direction.X, direction.Z).LengthSquared() > 0.001f ? Heading(direction) : null;
    }

    private float? TankAimPitch()
    {
        if (_tank is not { } tank || !GodotObject.IsInstanceValid(_tankAimTarget) || _tankAimTarget is not { } target)
            return null;
        var aim = target.GetGlobalTransformInterpolated().Origin + Vector3.Up * 1.1f - tank.Muzzle;
        var horizontal = new Vector2(aim.X, aim.Z).Length();
        return horizontal > 0.3f ? Mathf.Clamp(Mathf.Atan2(aim.Y, horizontal), -0.12f, 0.27f) : null;
    }

    private static float Heading(Vector3 direction) => Mathf.Atan2(-direction.X, -direction.Z);

    public void ShowInfantryStatus(bool covered, bool suppressed, bool snapPose)
    {
        _covered = covered;
        _suppressed = suppressed;
        if (snapPose && _infantry is { } infantry)
        {
            Vector3? weld = _repairArmor is { } armor ? WeldContact(armor, _repairTick).Point : null;
            if (weld is { } contact)
            {
                _movementHeading = Heading(contact - GlobalPosition);
                _model.Rotation = Vector3.Up * _movementHeading;
                _model.ResetPhysicsInterpolation();
            }
            infantry.SetRestingStance(covered, suppressed, weld);
        }
        if (_coverIndicator is not { } indicator)
            return;

        indicator.Visible = covered;
    }

    public override void _ExitTree() => _tank?.Dispose();

    private void AddInfantry(UnitArt art)
    {
        _coverIndicator = new Label3D
        {
            Name = "CoverIndicator",
            Text = "COVER",
            Position = Vector3.Up * 6f,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FontSize = 28,
            OutlineSize = 6,
            Modulate = new Color("f6d88d"),
            PixelSize = 0.065f,
            Visible = false
        };
        AddChild(_coverIndicator);
        var engineer = Kind == UnitKind.EngineerSquad;
        _infantry = new InfantryMotion(_model, engineer ? art.Engineers
            : Kind == UnitKind.AntiTankSquad ? art.AntiTank : art.Infantry, engineer);
    }
}
