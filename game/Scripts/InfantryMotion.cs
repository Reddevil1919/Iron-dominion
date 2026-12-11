using Godot;
using static IronDominion.Game.InfantryRig;

namespace IronDominion.Game;

internal sealed partial class InfantryMotion
{
    public const int BurstShots = 3;
    public const float ShotIntervalSeconds = 0.058f;
    public const float MaxTurnRate = 2.65f;
    private const float StanceFraction = 0.58f;
    private readonly Skeleton3D _skeleton;
    private readonly MeshInstance3D _skinView;
    private readonly InfantryArt _art;

    public void SetLod(int level) => _skinView.Mesh = _art.MeshFor(level);
    private readonly Transform3D[] _pose = new Transform3D[BonesPerSoldier];
    private readonly Vector3[] _muzzles = new Vector3[Formation.Length];
    private readonly Step[] _steps = new Step[Formation.Length];

    private float _turn;
    private float _suppression;
    private float _cover;
    private float _stationaryLow;
    private float _aim;
    private float _weld;
    private Vector3 _weldSite;
    private Vector3 _weldReach;
    private Vector3? _footfall;

    private struct Step
    {
        public float Phase;
        public float Pace;
        public float Stride;
        public Vector3 Direction;
    }

    public InfantryMotion(Node3D model, InfantryArt art, bool engineer)
    {
        _skeleton = new Skeleton3D { Name = "InfantryRig" };
        AddBones(_skeleton);
        _art = art;
        _skinView = new MeshInstance3D
        {
            Name = "InfantrySkin", Mesh = art.Mesh, Skin = art.Skin, Skeleton = new NodePath(".."),
            CustomAabb = engineer ? new Aabb(new Vector3(-5f, -0.1f, -5f), new Vector3(10f, 2.4f, 10f))
                : new Aabb(new Vector3(-2.6f, -0.1f, -2.8f), new Vector3(5.2f, 2.3f, 5.6f))
        };
        // Apply the scale before skinning by placing the whole skeleton and its mesh in the same space.
        _skeleton.Scale = Vector3.One * DisplayScale;
        model.AddChild(_skeleton);
        _skeleton.AddChild(_skinView);
        for (var soldier = 0; soldier < Formation.Length; soldier++)
            _steps[soldier] = new Step { Phase = soldier * 0.24f, Direction = Vector3.Forward };
        PoseSquad(null);
    }

    public Vector3 Muzzle(int soldier) => _skeleton.ToGlobal(_muzzles[soldier]);

    public Vector3? TakeFootfall()
    {
        var result = _footfall;
        _footfall = null;
        return result;
    }

    public static int Shooter(int shot) => shot % 2;

    public void BeginBurst()
    {
        _aim = 1f;
        PoseSquad(0f);
    }

    public bool TorchAt(Vector3 contact) => _weld > 0.80f && Muzzle(0).DistanceSquaredTo(contact) < 0.30f * 0.30f;

    public void SetRestingStance(bool covered, bool suppressed, Vector3? weld)
    {
        _cover = covered ? 1f : 0f;
        _suppression = suppressed ? 1f : 0f;
        _stationaryLow = !weld.HasValue && (covered || suppressed) ? 1f : 0f;
        _weld = weld.HasValue ? 1f : 0f;
        if (weld is { } site)
            _weldSite = site;
        _weldReach = WeldReach();
        PoseSquad(null);
    }

    public void Update(float delta, Vector3 velocity, float turnRate, float? shotAge, bool covered, bool suppressed,
        Vector3? weld)
    {
        var aiming = shotAge.HasValue;
        var targetTurn = Mathf.Abs(turnRate) < 0.025f ? 0f : Mathf.Clamp(turnRate / MaxTurnRate, -1f, 1f);
        var targetSuppression = suppressed ? 1f : 0f;
        var targetCover = covered ? 1f : 0f;
        var moving = !velocity.IsZeroApprox();
        var working = weld.HasValue && !moving;
        var lowAtRest = (covered || suppressed) && !moving && !working ? 1f : 0f;
        var targetAim = aiming ? 1f : 0f;
        var rising = AdvanceRise(delta, moving);
        if (!moving && !rising && !weld.HasValue && _weld == 0f && targetTurn == 0f && _turn == 0f && !HasActiveSteps()
            && targetSuppression == _suppression
            && targetCover == _cover && lowAtRest == _stationaryLow && targetAim == 0f && _aim == 0f)
            return;

        _turn = Approach(_turn, targetTurn, delta, 10f);
        _suppression = Approach(_suppression, targetSuppression, delta, suppressed ? 13f : 6f);
        _cover = Approach(_cover, targetCover, delta, covered ? 7f : 5f);
        _stationaryLow = Approach(_stationaryLow, lowAtRest, delta, lowAtRest > 0f ? 4.6f : 8f);
        _aim = Approach(_aim, targetAim, delta, aiming ? 14f : 7f);
        if (working)
            _weldSite = weld!.Value;
        _weld = Approach(_weld, working ? 1f : 0f, delta, working ? 6.6f : 10f);
        var previousReach = _weldReach;
        _weldReach = WeldReach();
        var weldStep = (_weldReach - previousReach) * (DisplayScale / delta);
        var crouch = Crouch;
        var steer = 1f - Mathf.Exp(-delta * 15f);
        var footfall = -1;
        for (var soldier = 0; soldier < Formation.Length; soldier++)
        {
            ref var step = ref _steps[soldier];
            // A turning formation gives each soldier a different direction and speed across the ground.
            var travel = velocity + Vector3.Up.Cross(Formation[soldier]) * turnRate;
            if (soldier == 0)
                travel += weldStep;
            var speed = travel.Length();
            if (speed > 0.05f)
                step.Direction = step.Direction.Lerp(travel / speed, steer);
            else
                speed = 0f;
            step.Pace = Approach(step.Pace, Mathf.Clamp(speed / 4f, 0f, 1f), delta, 9f);
            step.Stride = Mathf.Lerp(0.99f, 1.49f, step.Pace) * (1f - 0.19f * crouch)
                * (1f - 0.32f * Mathf.Abs(step.Direction.X));
            var nextPhase = step.Phase + speed * delta / (DisplayScale * step.Stride);
            var landed = soldier == 0 && speed > 0.2f && _stationaryLow < 0.45f
                && Mathf.FloorToInt(nextPhase * 2f) != Mathf.FloorToInt(step.Phase * 2f);
            step.Phase = Mathf.PosMod(nextPhase, 1f);
            if (landed)
                footfall = (step.Phase < 0.5f ? LeftHip : RightHip) + 2;
        }
        PoseSquad(shotAge, footfall);
    }

    private bool HasActiveSteps()
    {
        foreach (var step in _steps)
            if (step.Pace > 0f)
                return true;
        return false;
    }

    private Vector3 WeldReach()
    {
        if (_weld == 0f)
            return Vector3.Zero;

        var weld = _skeleton.GetGlobalTransformInterpolated().AffineInverse() * _weldSite;
        var direction = (weld - Offset(0)).Slide(Vector3.Up);
        var reach = Mathf.Clamp(direction.Length() - 0.58f, 0f, 2.4f);
        return direction.Normalized() * reach * Mathf.SmoothStep(0f, 1f, _weld);
    }

    private float Crouch => Mathf.Max(_suppression, _cover * 0.82f);

    private static float Approach(float value, float target, float delta, float response)
    {
        var next = Mathf.Lerp(value, target, 1f - Mathf.Exp(-response * delta));
        return Mathf.Abs(target - next) <= 0.003f ? target : next;
    }

    private void PoseSquad(float? shotAge, int footfall = -1)
    {
        var crouch = Crouch;
        var worldToRig = IsRising || _weld > 0f ? _skeleton.GetGlobalTransformInterpolated().AffineInverse() : Transform3D.Identity;
        var weld = worldToRig * _weldSite;
        for (var soldier = 0; soldier < Formation.Length; soldier++)
        {
            var step = _steps[soldier];
            var recoil = shotAge is { } age ? RifleKick(soldier, age) : 0f;
            var front = soldier < 2;
            var settled = Mathf.SmoothStep(0.05f + soldier * 0.15f, 0.98f, _stationaryLow)
                * (1f - 0.65f * step.Pace * Mathf.Abs(_turn));
            var kneeSide = front ? (soldier == 0 ? 1 : -1) : 0;
            var aim = _aim * (front ? 1f : 1f - settled * 0.52f);
            var phase = step.Phase;
            var cycle = phase * Mathf.Tau;
            var shift = Mathf.Sin(cycle) * 0.024f * step.Pace;
            var bob = Mathf.Cos(cycle * 2f) * 0.020f * step.Pace;
            var offset = Offset(soldier);
            var welding = soldier == 0 ? Mathf.SmoothStep(0.20f, 0.96f, _weld) : 0f;
            if (soldier == 0)
                offset += _weldReach;
            var pelvisPitch = 0.06f * step.Pace + 0.13f * crouch;
            var hipDrop = settled * (front ? 0.26f : 0.105f);
            var pelvis = new Transform3D(new Basis(Vector3.Back, _turn * 0.09f) * new Basis(Vector3.Right, pelvisPitch), offset
                + new Vector3(shift + kneeSide * settled * 0.034f,
                    0.902f - 0.105f * step.Pace - 0.17f * crouch - hipDrop + bob - 0.15f * welding, 0.09f * crouch));
            RisePose? rise = front && IsRising ? SampleRise(soldier, worldToRig) : null;
            if (rise is { } transfer)
                pelvis = transfer.MovePelvis(pelvis);
            _pose[Pelvis] = pelvis;

            var watch = front ? 0f : (soldier == 2 ? -0.19f : 0.23f) * settled;
            var twist = (Mathf.Sin(cycle) * 0.16f * step.Pace + watch + _turn * 0.19f) * (1f - 0.72f * aim);
            var chestPitch = 0.045f + 0.17f * step.Pace + 0.24f * crouch
                - settled * (front ? 0.12f : 0.015f) + 0.12f * _cover * _suppression - 0.047f * recoil
                - (rise?.ForwardLean ?? 0f) - welding * 0.26f;
            var chest = new Transform3D(new Basis(Vector3.Right, chestPitch) * new Basis(Vector3.Up, twist),
                pelvis * (ChestPosition - Joints[Pelvis].BindPosition));
            _pose[Chest] = chest;
            _pose[Head] = new Transform3D(new Basis(Vector3.Right, chestPitch * 0.20f)
                * new Basis(Vector3.Up, (watch + _turn * 0.32f) * (1f - aim)),
                chest * (HeadPosition - ChestPosition));

            var gearPitch = -0.43f * (1f - aim) + 0.055f * recoil;
            var gearPosition = chest * new Vector3(0.112f, 0.095f + aim * 0.132f, -0.19f + recoil * 0.055f);
            var gear = new Transform3D(new Basis(Vector3.Right, gearPitch), gearPosition);
            if (welding > 0f)
            {
                var torchDirection = (weld - (chest.Origin + new Vector3(0.02f, 0.03f, 0f))).Normalized();
                var torch = new Transform3D(Basis.LookingAt(torchDirection), weld - torchDirection * 0.40f);
                gear = gear.InterpolateWith(torch, welding);
            }
            _pose[Equipment] = gear;
            _muzzles[soldier] = gear * new Vector3(0f, 0.005f, -0.40f);

            PoseLeg(LeftHip, -1, phase, step, offset, pelvis, crouch, settled, kneeSide, rise);
            PoseLeg(RightHip, 1, Mathf.PosMod(phase + 0.5f, 1f), step, offset, pelvis, crouch, settled, kneeSide, rise);
            if (soldier == 0 && footfall >= 0 && rise is null)
                _footfall = _skeleton.ToGlobal(_pose[footfall].Origin);
            PoseArm(LeftShoulder, -1, chest, gear, new Vector3(-0.022f, -0.036f, Mathf.Lerp(-0.20f, -0.13f, welding)));
            PoseArm(RightShoulder, 1, chest, gear, new Vector3(0.01f, -0.062f, 0.027f));

            var boneOffset = soldier * BonesPerSoldier;
            for (var bone = 0; bone < Joints.Length; bone++)
                _skeleton.SetBonePose(boneOffset + bone, LocalPose(bone));
        }
        if (!IsRising && _stationaryLow >= KneelingThreshold)
            _kneelingFrame = _skeleton.GetGlobalTransformInterpolated();
    }

    private Transform3D LocalPose(int bone)
    {
        var parent = Joints[bone].Parent;
        return parent < 0 ? _pose[bone] : _pose[parent].Inverse() * _pose[bone];
    }

    private static float RifleKick(int soldier, float age)
    {
        for (var shot = BurstShots - 1; shot >= 0; shot--)
        {
            var sinceShot = age - shot * ShotIntervalSeconds;
            if (Shooter(shot) == soldier && sinceShot >= 0f)
                return Mathf.Max(0f, 1f - sinceShot / 0.10f);
        }
        return 0f;
    }

    private void PoseLeg(int bone, int side, float phase, Step step, Vector3 offset, Transform3D pelvis,
        float crouch, float settled, int kneeSide, RisePose? rise)
    {
        var swing = Mathf.Clamp((phase - StanceFraction) / (1f - StanceFraction), 0f, 1f);
        // A planted foot travels against its soldier's movement, including the lateral part of a turn.
        var stanceTravel = Mathf.Min(phase, StanceFraction) * step.Stride;
        var swingReturn = Mathf.SmoothStep(0f, 1f, swing) * step.Stride * StanceFraction;
        var strideBlend = Mathf.Clamp(step.Pace / 0.52f, 0f, 1f);
        var excursion = -step.Direction * ((stanceTravel - swingReturn - step.Stride * StanceFraction * 0.5f) * strideBlend);
        var lift = Mathf.Sin(swing * Mathf.Pi) * step.Pace;
        var rearKnee = kneeSide == side;
        var stanceZ = kneeSide == 0 ? side * 0.16f : rearKnee ? 0.55f : -0.40f;
        // The lead boot reaches its support early. The trailing knee lowers after the plant.
        var placement = kneeSide == 0 || rearKnee ? settled : Mathf.SmoothStep(0f, 0.60f, settled);
        var placementLift = placement * (1f - placement) * 0.27f;
        var width = HipWidth + 0.020f + 0.016f * crouch + 0.031f * settled;
        var ankle = offset + new Vector3(side * Mathf.Max(0.045f, width + side * excursion.X * (1f - placement)),
            AnkleHeight + lift * (0.16f - 0.065f * crouch) * (1f - placement)
                + placementLift + (rearKnee ? 0.065f * settled : 0f),
            Mathf.Lerp(excursion.Z + side * 0.063f * (1f - step.Pace), stanceZ, placement));
        var hip = pelvis * (Vector3.Right * (side * HipWidth));
        var footPitch = 0.18f * lift * Mathf.Cos(swing * Mathf.Pi) * (1f - settled)
            - (rearKnee ? 0.82f * settled : 0f);
        var foot = new Basis(Vector3.Right, footPitch)
            * new Basis(Vector3.Up, -side * 0.07f - step.Direction.X * 0.30f * strideBlend);
        var target = new Transform3D(foot, ankle);
        if (rise is { } transfer)
        {
            target = transfer.MoveBoot(target, rearKnee);
            settled = Mathf.Max(settled, 1f - transfer.RearSwing);
        }
        var knee = rearKnee ? Vector3.Forward.Lerp(new Vector3(0f, -1f, -0.15f), settled) : Vector3.Forward;
        PoseChain(bone, hip, target.Origin, knee, Thigh, Shin, target.Basis);
    }

    private void PoseArm(int bone, int side, Transform3D chest, Transform3D gear, Vector3 grip)
    {
        var shoulder = chest * (Joints[bone].BindPosition - ChestPosition);
        var elbowDirection = new Vector3(side * 0.72f, -0.77f, 0.10f);
        var wrist = gear * grip;
        var hand = AlongLimb(wrist - shoulder);
        PoseChain(bone, shoulder, wrist, elbowDirection, UpperArmLength, ForearmLength, hand);
    }

    private void PoseChain(int bone, Vector3 root, Vector3 target, Vector3 pole, float first, float second, Basis end)
    {
        var axis = (target - root).Normalized();
        var distance = Mathf.Clamp(root.DistanceTo(target), Mathf.Abs(first - second) + 0.001f, first + second - 0.001f);
        var reachable = root + axis * distance;
        var along = (first * first - second * second + distance * distance) / (2f * distance);
        var height = Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
        var joint = root + axis * along + pole.Slide(axis).Normalized() * height;
        _pose[bone] = new Transform3D(AlongLimb(joint - root), root);
        _pose[bone + 1] = new Transform3D(AlongLimb(reachable - joint), joint);
        _pose[bone + 2] = new Transform3D(end, reachable);
    }

    private static Basis AlongLimb(Vector3 direction)
    {
        var y = -direction.Normalized();
        var reference = Mathf.Abs(y.X) < 0.9f ? Vector3.Right : Vector3.Back;
        var x = reference.Slide(y).Normalized();
        return new Basis(x, y, x.Cross(y));
    }
}
