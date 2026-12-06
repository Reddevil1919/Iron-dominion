using Godot;
using IronDominion.Domain;

namespace IronDominion.Game;

internal sealed class BattlefieldAudio : IDisposable
{
    private const int VoiceCount = 20;
    private const int ReservedHeavyVoices = 6;
    private const int PendingLimit = 144;
    private const float SoundRange = 105f;
    private const float AmbienceVolumeDb = -21f;
    private readonly BattlefieldSoundBank _bank = new();
    private readonly Camera3D _camera;
    private readonly AudioListener3D _listener = new() { Name = "TacticalListener" };
    private readonly AudioStreamPlayer _ambience = new() { Name = "DepotAmbience", VolumeDb = AmbienceVolumeDb };
    private readonly AudioStreamPlayer3D[] _voices = new AudioStreamPlayer3D[VoiceCount];
    private readonly float[] _voiceVolumeDb = new float[VoiceCount];
    private readonly int[] _voicePriority = new int[VoiceCount];
    private readonly List<PendingCue> _pending = [];
    private float _effectsLevel = 1f;
    private int _nextVoice;

    public BattlefieldAudio(Node3D battlefield, Camera3D camera)
    {
        _camera = camera;
        var root = new Node3D { Name = "BattlefieldAudio" };
        battlefield.AddChild(root);
        root.AddChild(_listener);
        root.AddChild(_ambience);
        _listener.MakeCurrent();
        FollowCamera();

        for (var index = 0; index < _voices.Length; index++)
        {
            var voice = new AudioStreamPlayer3D
            {
                Name = $"Voice{index}",
                UnitSize = 19f,
                MaxDistance = SoundRange,
                AttenuationFilterDb = -9f
            };
            root.AddChild(voice);
            _voices[index] = voice;
        }
        _ambience.Stream = _bank.Get(BattlefieldCue.Ambience);
        _ambience.Play();
    }

    public void FollowCamera()
    {
        // Listen above the camera's ground focus. A high orthographic camera
        // would otherwise make nearby units sound distant at every zoom.
        var forward = -_camera.GlobalBasis.Z;
        var cameraPosition = _camera.GlobalPosition;
        var focus = cameraPosition - forward * (cameraPosition.Y / forward.Y);
        _listener.GlobalPosition = focus + Vector3.Up * 8;
        _listener.Rotation = new Vector3(0f, _camera.GlobalRotation.Y, 0f);
    }

    public void Queue(BattlefieldCue cue, Vector3 position, double tick, EntityId? source = null, EntityId? target = null)
    {
        if (_pending.Count < PendingLimit)
            _pending.Add(new PendingCue(cue, position, tick, source, target));
    }

    public void Advance(IReadOnlySet<EntityId> visibleActors) =>
        _pending.RemoveAll(cue => !cue.IsVisible(visibleActors));

    public void Render(double time)
    {
        // Keep insertion order when several sounds occur in the same frame.
        var remaining = 0;
        for (var index = 0; index < _pending.Count; index++)
        {
            var cue = _pending[index];
            if (cue.Tick <= time)
                Play(cue);
            else
                _pending[remaining++] = cue;
        }
        _pending.RemoveRange(remaining, _pending.Count - remaining);
    }

    private void Play(PendingCue cue)
    {
        if (_effectsLevel <= 0 || cue.Position.DistanceSquaredTo(_listener.GlobalPosition) >= SoundRange * SoundRange)
            return;

        var priority = cue.Kind switch
        {
            BattlefieldCue.Explosion => 2,
            BattlefieldCue.Cannon or BattlefieldCue.ShellImpact => 1,
            _ => 0
        };
        var index = FindVoice(priority);
        if (index < 0)
            return;

        var voice = _voices[index];
        var volume = cue.Kind switch
        {
            BattlefieldCue.Explosion => -8f,
            BattlefieldCue.Cannon => -5f,
            BattlefieldCue.ShellImpact => -16f,
            BattlefieldCue.Rifle => -9f,
            BattlefieldCue.ArmorImpact => -21f,
            BattlefieldCue.Weld => -23f,
            BattlefieldCue.Footstep => -24f,
            _ => -23f
        };
        voice.GlobalPosition = cue.Position;
        voice.Stream = _bank.Get(cue.Kind);
        _voiceVolumeDb[index] = volume;
        _voicePriority[index] = priority;
        voice.VolumeDb = volume + Mathf.LinearToDb(_effectsLevel);
        var variation = (float)(cue.Tick * 0.071 + Math.Abs(cue.Position.X) * 0.13) % 0.10f;
        voice.PitchScale = cue.Kind == BattlefieldCue.Rifle || cue.Kind == BattlefieldCue.Cannon
            ? 0.98f + variation * 0.4f
            : 0.95f + variation;
        voice.Play();
    }

    private int FindVoice(int priority)
    {
        var count = priority > 0 ? VoiceCount : VoiceCount - ReservedHeavyVoices;
        var replacement = -1;
        for (var offset = 0; offset < count; offset++)
        {
            var index = (_nextVoice + offset) % count;
            if (!_voices[index].Playing)
            {
                _nextVoice = (index + 1) % count;
                return index;
            }
            if (_voicePriority[index] < priority
                && (replacement < 0 || _voicePriority[index] < _voicePriority[replacement]))
                replacement = index;
        }

        // A busy fight may drop a light tail to preserve a cannon shot or a tank loss.
        if (replacement >= 0)
            _nextVoice = (replacement + 1) % count;
        return replacement;
    }

    public void SetEffectsLevel(float level)
    {
        _effectsLevel = level;
        for (var index = 0; index < _voices.Length; index++)
            _voices[index].VolumeDb = _voiceVolumeDb[index] + LevelToDb(level);
    }

    public void SetAmbienceLevel(float level) => _ambience.VolumeDb = AmbienceVolumeDb + LevelToDb(level);

    public void Reset()
    {
        _pending.Clear();
        foreach (var voice in _voices)
        {
            voice.Stop();
            voice.Stream = null;
        }
        _nextVoice = 0;
    }

    private static float LevelToDb(float level) => level <= 0f ? -80f : Mathf.LinearToDb(level);

    public void Dispose()
    {
        _ambience.Stop();
        _ambience.Stream = null;
        Reset();
        _bank.Dispose();
    }

    private readonly record struct PendingCue(BattlefieldCue Kind, Vector3 Position, double Tick,
        EntityId? Source, EntityId? Target)
    {
        public bool IsVisible(IReadOnlySet<EntityId> actors) =>
            (Source is not { } source || actors.Contains(source))
            && (Target is not { } target || actors.Contains(target));
    }
}
