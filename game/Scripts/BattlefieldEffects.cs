using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed partial class BattlefieldEffects
{
    private static readonly Color RifleFlash = new("fff1db");
    private static readonly Color CannonFlash = new("fbc58c");
    private static readonly Color Smoke = new("74736b");
    private static readonly Color PaleSmoke = new("bcb8ac");
    private static readonly Color Dust = new("b09a7d");
    private static readonly Color EngineSoot = new("474340");

    private readonly Node3D _battlefield;
    private readonly Func<float> _detail;
    private readonly DepotImpactSurfaces _surfaces;
    private readonly BattlefieldAudio? _audio;
    private readonly Dictionary<ImpactMaterial, EffectBatch> _impactBatches = [];
    private readonly EffectBatch _rifles;
    private readonly EffectBatch _cannons;
    private readonly EffectBatch _shells;
    private readonly EffectBatch _dust;
    private readonly EffectBatch _footstepDust;
    private readonly TrackMarkBatch _trackMarks;
    private EffectBatch? _engineSmoke;
    private EffectBatch? _explosions;
    private EffectBatch? _welding;
    private long _tick = -1;

    public BattlefieldEffects(Node3D battlefield, DepotImpactSurfaces surfaces, BattlefieldAudio? audio, Func<float> detail)
    {
        _battlefield = battlefield;
        _detail = detail;
        _surfaces = surfaces;
        _audio = audio;
        using var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/battlefield_effect.gdshader") };
        _rifles = new EffectBatch(battlefield, "RifleBursts", material, 144);
        _cannons = new EffectBatch(battlefield, "CannonBursts", material, 96);
        _shells = new EffectBatch(battlefield, "CannonShells", material, 24);
        _dust = new EffectBatch(battlefield, "TrackDust", material, 96);
        _footstepDust = new EffectBatch(battlefield, "FootstepDust", material, 96);
        _trackMarks = new TrackMarkBatch(battlefield);
    }

    public int ActiveParticles => _rifles.Count + _cannons.Count + _shells.Count + _dust.Count + _footstepDust.Count
        + (_engineSmoke?.Count ?? 0) + (_explosions?.Count ?? 0) + (_welding?.Count ?? 0)
        + _impactBatches.Values.Sum(batch => batch.Count);

    public void Fire(ShotFired shot, UnitView attacker, ShotSurface target,
        bool sourceDestroyed, bool targetDestroyed)
    {
        var visibility = new Visibility(sourceDestroyed ? null : shot.Attacker, targetDestroyed ? null : shot.Target);
        if (attacker.Kind == UnitKind.Tank)
            FireCannon(visibility, shot.Tick, attacker.ShotOrigin(), target);
        else
            FireRifles(visibility, shot.Tick, attacker, target);
    }

    public void FireWeapon(WeaponFired shot, UnitView attacker, ShotSurface target,
        bool sourceDestroyed, bool targetDestroyed)
    {
        var visibility = new Visibility(sourceDestroyed ? null : shot.Attacker, targetDestroyed ? null : shot.Target);
        var muzzle = attacker.ShotOrigin();
        if (shot.ImpactTick == shot.Tick)
        {
            if (shot.DamageType == DamageType.Cannon)
                FireCannon(visibility, shot.Tick, muzzle, target);
            else
                FireRifles(visibility, shot.Tick, attacker, target);
            return;
        }

        var flight = (float)(shot.ImpactTick - shot.Tick);
        var end = target.Center + Vector3.Up * 1.1f;
        var direction = (end - muzzle).Normalized();
        _audio?.Queue(BattlefieldCue.Cannon, muzzle, shot.Tick, visibility.Source, visibility.Target);
        _cannons.Emit(new Particle(visibility, shot.Tick, 2.5f, muzzle, direction * 1.8f,
            0.9f, CannonFlash, 1f, Shape.Blast));
        _shells.Emit(new Particle(visibility, shot.Tick, flight, muzzle,
            (end - muzzle) * (Engine.PhysicsTicksPerSecond / flight), 0.32f, new Color("facd82"), 1f, Shape.Shell));
    }

    private void FireRifles(Visibility visibility, long tick, UnitView attacker, ShotSurface target)
    {
        var spacing = InfantryMotion.ShotIntervalSeconds * Engine.PhysicsTicksPerSecond;
        for (var pulse = 0; pulse < InfantryMotion.BurstShots; pulse++)
        {
            var born = tick + (double)spacing * pulse;
            var muzzle = attacker.RifleOrigin(InfantryMotion.Shooter(pulse));
            var hit = _surfaces.Resolve(target, muzzle, (pulse - 1) * 0.34f);
            var direction = (hit.Point - muzzle).Normalized();
            var flash = muzzle + direction * 0.11f;
            _audio?.Queue(BattlefieldCue.Rifle, muzzle, born, visibility.Source, visibility.Target);
            _rifles.Emit(new Particle(visibility, born, 0.85f, flash, direction * 1.8f,
                0.34f, RifleFlash, 0.96f, Shape.Flash));
            if (pulse < (_detail() < 0.6f ? 1 : 2))
                _rifles.Emit(new Particle(visibility, born + 0.24, 7.5f, flash,
                    direction * 0.82f + Vector3.Up * 0.60f, 0.31f, PaleSmoke, 0.40f, Shape.Cloud));

            EmitSurfaceImpact(visibility, born + 0.8, hit, direction, heavy: false);
        }
    }

    private void FireCannon(Visibility visibility, long tick, Vector3 muzzle, ShotSurface target)
    {
        var hit = _surfaces.Resolve(target, muzzle, 0f);
        var direction = (hit.Point - muzzle).Normalized();
        var sideways = direction.Cross(Vector3.Up).Normalized();
        var flash = muzzle + direction * 0.35f;
        _audio?.Queue(BattlefieldCue.Cannon, muzzle, tick, visibility.Source, visibility.Target);
        _cannons.Emit(new Particle(visibility, tick, 1.85f, flash, direction * 4f,
            1.65f, CannonFlash, 0.98f, Shape.Blast));
        _cannons.Emit(new Particle(visibility, tick + 0.10, 17f, flash,
            direction * 2.1f + Vector3.Up * 1.5f, 1.55f, PaleSmoke, 0.72f, Shape.Cloud));
        _cannons.Emit(new Particle(visibility, tick + 0.45, 21f, flash + sideways * 0.34f,
            direction * 1.0f + Vector3.Up * 1.15f - sideways * 0.82f,
            1.18f, Smoke, 0.58f, Shape.Cloud));
        _cannons.Emit(new Particle(visibility, tick + 0.15, 13f, new Vector3(flash.X, 0.11f, flash.Z),
            direction * 1.8f, 2.6f, Dust, 0.48f, Shape.GroundDust));

        // This presentation flight follows the shot event. Simulation damage is already resolved.
        var path = hit.Point - muzzle;
        var travel = path.Length();
        var flight = Mathf.Clamp(travel * 0.18f, 1.15f, 2.7f);
        if (travel > 0.85f)
            _shells.Emit(new Particle(visibility, tick + 0.22, flight, muzzle,
                path * (Engine.PhysicsTicksPerSecond / flight), 0.22f, new Color("8c8571"), 1f, Shape.Shell));

        if (_detail() >= 0.70f && travel > 3f)
        {
            // A short, cool exhaust trace stays visually separate from the hot muzzle and compact shell.
            var trail = muzzle + path * 0.24f;
            _cannons.Emit(new Particle(visibility, tick + 0.70, 7f, trail,
                direction * 0.58f + Vector3.Up * 0.83f, 0.48f, PaleSmoke, 0.29f, Shape.Cloud));
        }

        EmitSurfaceImpact(visibility, tick + 0.22 + flight, hit, direction, heavy: true);
    }

    public void ExplodeTank(long tick, Vector3 site)
    {
        if (_explosions is null)
        {
            using var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/battlefield_effect.gdshader") };
            _explosions = new EffectBatch(_battlefield, "TankExplosions", material, 144);
        }

        // This site was observed at destruction. The burst stays at that fixed location.
        var origin = site + Vector3.Up * 1.45f;
        _audio?.Queue(BattlefieldCue.Explosion, origin, tick);
        _explosions.Emit(new Particle(default, tick, 5.2f, origin, Vector3.Up * 2.2f,
            3.7f, new Color("f98d48"), 0.94f, Shape.Blast));
        _explosions.Emit(new Particle(default, tick, 2.55f, origin + Vector3.Up * 0.45f, Vector3.Up * 3.0f,
            1.9f, CannonFlash, 1f, Shape.Blast));
        _explosions.Emit(new Particle(default, tick + 0.6, 26f, site + Vector3.Up * 0.1f, Vector3.Zero,
            4.35f, Dust, 0.68f, Shape.GroundDust));

        _explosions.Emit(new Particle(default, tick + 4.0, 24f, origin - Vector3.Up * 0.72f,
            Vector3.Up * 0.24f, 1.13f, new Color("da6c31"), 0.62f, Shape.Blast));

        for (var lobe = 0; lobe < Mathf.RoundToInt(5 * _detail()); lobe++)
        {
            var angle = lobe * 2.4f;
            var sideways = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            _explosions.Emit(new Particle(default, tick + 1.1 + lobe * 1.15, 39f + lobe * 2f,
                origin + sideways * (0.34f + lobe * 0.18f),
                sideways * 1.1f + Vector3.Up * (1.6f + lobe * 0.27f), 2.15f + lobe * 0.16f,
                new Color("393634"), 0.76f, Shape.Cloud));
        }
        for (var spark = 0; spark < Mathf.RoundToInt(10 * _detail()); spark++)
        {
            var angle = spark * 2.4f;
            var velocity = new Vector3(Mathf.Cos(angle) * 6.6f, 4.1f + spark * 0.37f, Mathf.Sin(angle) * 6.6f);
            _explosions.Emit(new Particle(default, tick + spark * 0.14, 13f + spark * 0.42f,
                origin, velocity, 0.18f + spark % 3 * 0.035f, RifleFlash, 0.94f, Shape.Spark));
        }
    }

    public void BuildingSmoke(EntityId building, long tick, Vector3 position)
    {
        var batch = SmokeBatch();
        batch.Emit(new Particle(new Visibility(building, null), tick, 27f, position,
            new Vector3(0.64f, 1.8f, 0.32f), 1.02f, EngineSoot, 0.54f, Shape.Cloud));
    }

    public void EngineSmoke(EntityId tank, long tick, Vector3 position)
    {
        var batch = SmokeBatch();
        var drift = Mathf.Sin(tick * 0.37f);
        var velocity = new Vector3(1.05f + drift * 0.32f, 3.15f, -0.38f + drift * 0.29f);
        batch.Emit(new Particle(new Visibility(tank, null), tick, 42f, position,
            velocity, 1.36f + drift * 0.18f, EngineSoot, 0.93f, Shape.Cloud));
    }

    private EffectBatch SmokeBatch()
    {
        if (_engineSmoke is null)
        {
            using var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/battlefield_effect.gdshader") };
            _engineSmoke = new EffectBatch(_battlefield, "DamagedTankSmoke", material, 240);
        }

        return _engineSmoke;
    }


    public void Weld(TankRepaired repair, SurfaceImpact contact)
    {
        if (_welding is null)
        {
            using var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/battlefield_effect.gdshader") };
            _welding = new EffectBatch(_battlefield, "WeldingSparks", material, 128);
        }

        var visibility = new Visibility(repair.Engineer, repair.Tank);
        var point = contact.Point + contact.Normal * 0.055f;
        _audio?.Queue(BattlefieldCue.Weld, point, repair.Tick, repair.Engineer, repair.Tank);
        var local = contact.Anchor?.ToLocal(point) ?? point;
        _welding.Emit(new Particle(visibility, repair.Tick, 2.15f, local, Vector3.Zero,
            0.32f, new Color("8cdbff"), 0.94f, Shape.Flash, Anchor: contact.Anchor));
        _welding.Emit(new Particle(visibility, repair.Tick, 1.4f, local, Vector3.Zero,
            0.14f, new Color("fbffff"), 1f, Shape.Flash, Anchor: contact.Anchor));

        var sideways = contact.Normal.Cross(Vector3.Up);
        for (var spark = 0; spark < 7; spark++)
        {
            var scatter = Mathf.Sin(repair.Tick * 0.47f + spark * 2.4f);
            var velocity = contact.Normal * (1.45f + spark * 0.18f) + sideways * scatter * 2.1f
                + Vector3.Up * (0.55f + spark * 0.29f);
            _welding.Emit(new Particle(visibility, repair.Tick + 0.10 * spark, 4.8f + spark * 0.34f,
                point, velocity, 0.094f, new Color(spark < 2 ? "fff3c2" : "ffb155"), 1f, Shape.Spark));
        }
    }

    public void Advance(long tick, BattlefieldFog fog)
    {
        var visibleActors = fog.VisibleActors;
        _tick = tick;
        _audio?.Advance(visibleActors);
        _rifles.Prune(tick, visibleActors);
        _cannons.Prune(tick, visibleActors);
        _shells.Prune(tick, visibleActors);
        _dust.Prune(tick, visibleActors);
        _footstepDust.Prune(tick, visibleActors);
        _trackMarks.Advance(tick, fog);
        _engineSmoke?.Prune(tick, visibleActors);
        _explosions?.Prune(tick, visibleActors);
        _welding?.Prune(tick, visibleActors);
        foreach (var batch in _impactBatches.Values)
            batch.Prune(tick, visibleActors);
    }

    public void Render(double fraction)
    {
        if (_tick < 0)
            return;

        var time = _tick + fraction;
        _audio?.Render(time);
        _rifles.Render(time);
        _cannons.Render(time);
        _shells.Render(time);
        _dust.Render(time);
        _footstepDust.Render(time);
        _engineSmoke?.Render(time);
        _explosions?.Render(time);
        _welding?.Render(time);
        foreach (var batch in _impactBatches.Values)
            batch.Render(time);
    }

    public void Reset()
    {
        _tick = -1;
        _audio?.Reset();
        _rifles.Reset();
        _cannons.Reset();
        _shells.Reset();
        _dust.Reset();
        _footstepDust.Reset();
        _trackMarks.Reset();
        _engineSmoke?.Reset();
        _explosions?.Reset();
        _welding?.Reset();
        foreach (var batch in _impactBatches.Values)
            batch.Reset();
    }

    private enum Shape { Cloud, Flash, Spark, Blast, Shell, GroundDust, Chip, Scar }

    private readonly record struct Visibility(EntityId? Source, EntityId? Target)
    {
        public bool IsVisible(IReadOnlySet<EntityId> actors) =>
            (Source is not { } source || actors.Contains(source))
            && (Target is not { } target || actors.Contains(target));
    }

    private readonly record struct Particle(Visibility Visibility, double Born, float Lifetime,
        Vector3 Origin, Vector3 Velocity, float Radius, Color Color, float Opacity, Shape Shape,
        Vector3 Normal = default, MeshInstance3D? Anchor = null);

    private sealed class EffectBatch
    {
        private readonly int? _capacity;
        private readonly ImmediateMesh _mesh = new();
        private readonly MeshInstance3D _view;
        private readonly List<Particle> _particles = new();
        private double _lastTime = -1;

        public EffectBatch(Node3D battlefield, string name, ShaderMaterial material, int? capacity = null)
        {
            _capacity = capacity;
            _view = new MeshInstance3D
            {
                Name = name, Mesh = _mesh, Visible = false,
                MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            battlefield.AddChild(_view);
        }

        public int Count => _particles.Count;

        public void Emit(Particle particle)
        {
            if (_particles.Count == _capacity)
                _particles.RemoveAt(0);
            _particles.Add(particle);
            _lastTime = -1;
        }

        public void Prune(long tick, IReadOnlySet<EntityId> actors)
        {
            if (_particles.Count == 0)
                return;

            var removed = _particles.RemoveAll(particle => tick - particle.Born >= particle.Lifetime
                || !particle.Visibility.IsVisible(actors)
                || (particle.Anchor is { } anchor && !GodotObject.IsInstanceValid(anchor)));
            if (removed > 0)
                _lastTime = -1;
        }

        public void Render(double time)
        {
            if (_lastTime == time || (_particles.Count == 0 && !_view.Visible))
                return;
            _lastTime = time;

            var camera = _view.GetViewport().GetCamera3D()?.GlobalBasis ?? Basis.Identity;
            _mesh.ClearSurfaces();
            var drawing = false;
            foreach (var particle in _particles)
            {
                var age = (float)(time - particle.Born);
                if (age < 0f || age >= particle.Lifetime)
                    continue;
                var center = particle.Origin;
                var normal = particle.Normal;
                if (particle.Anchor is { } anchor)
                {
                    if (!GodotObject.IsInstanceValid(anchor) || !anchor.IsVisibleInTree())
                        continue;
                    var transform = anchor.GetGlobalTransformInterpolated();
                    center = transform * center;
                    normal = (transform.Basis * normal).Normalized();
                }

                var seconds = age / Engine.PhysicsTicksPerSecond;
                var movement = particle.Velocity * seconds;
                if (particle.Shape is Shape.Spark or Shape.Chip)
                    movement.Y -= 7f * seconds * seconds;

                if (!drawing)
                {
                    _mesh.SurfaceBegin(Mesh.PrimitiveType.Triangles);
                    drawing = true;
                }

                var progress = age / particle.Lifetime;
                var opacity = particle.Shape switch
                {
                    Shape.Shell => 1f,
                    Shape.Scar => 1f - Mathf.SmoothStep(0.71f, 1f, progress),
                    _ => 1f - progress
                };
                _mesh.SurfaceSetColor(new Color(particle.Color, particle.Opacity * opacity));
                DrawParticle(center + movement, normal, particle, progress, camera);
            }

            if (drawing)
                _mesh.SurfaceEnd();
            _view.Visible = drawing;
        }

        private void DrawParticle(Vector3 center, Vector3 normal, Particle particle, float progress, Basis camera)
        {
            var scale = particle.Shape switch
            {
                Shape.Cloud => 0.56f + progress * 1.25f,
                Shape.GroundDust => 0.55f + progress * 1.64f,
                Shape.Blast => 0.79f + progress * 0.41f,
                Shape.Shell or Shape.Scar => 1f,
                _ => 1f - progress * 0.57f
            };
            var size = particle.Radius * scale;
            var x = camera.X;
            var y = camera.Y;
            if (particle.Shape == Shape.GroundDust)
            {
                x = Vector3.Right;
                y = Vector3.Back;
            }
            else if (particle.Shape == Shape.Scar)
            {
                var reference = Mathf.Abs(normal.Y) > 0.92f ? Vector3.Right : Vector3.Up;
                x = normal.Cross(reference).Normalized();
                y = normal.Cross(x).Normalized() * 0.81f;
            }
            else if (particle.Shape is Shape.Flash or Shape.Shell)
            {
                var projected = particle.Velocity.Slide(camera.Z);
                if (projected.LengthSquared() > 0.001f)
                {
                    x = projected.Normalized() * 1.36f;
                    y = camera.Z.Cross(x).Normalized();
                }
            }

            Quad(center, x * size, y * size, particle.Shape);
        }

        private void Quad(Vector3 center, Vector3 x, Vector3 y, Shape shape)
        {
            var low = (int)shape;
            const float edge = 0.0001f;
            var high = low + 1f - edge;
            Vertex(center - x - y, low, 0f);
            Vertex(center + x - y, high, 0f);
            Vertex(center - x + y, low, 1f);
            Vertex(center - x + y, low, 1f);
            Vertex(center + x - y, high, 0f);
            Vertex(center + x + y, high, 1f);
        }

        private void Vertex(Vector3 position, float x, float y)
        {
            _mesh.SurfaceSetUV(new Vector2(x, y));
            _mesh.SurfaceAddVertex(position);
        }

        public void Reset()
        {
            _lastTime = -1;
            _particles.Clear();
            _mesh.ClearSurfaces();
            _view.Hide();
        }
    }
}
