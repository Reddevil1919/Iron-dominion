using System.Buffers.Binary;
using Godot;

namespace IronDominion.Game;

internal enum BattlefieldCue
{
    Rifle, Cannon, Impact, ArmorImpact, ShellImpact, Explosion, Footstep, Weld, Ambience
}

// Original synthesized Foley. The presentation layer owns the samples and its
// random seed, so audio cannot change a replay or a saved match.
internal sealed class BattlefieldSoundBank : IDisposable
{
    private const int SampleRate = 24000;
    private readonly Dictionary<BattlefieldCue, AudioStreamWav> _streams = new();

    private readonly AudioStreamWav[] _rifleReports = RenderReports(BattlefieldCue.Rifle);
    private readonly AudioStreamWav[] _cannonReports = RenderReports(BattlefieldCue.Cannon);
    private int _nextRifle;
    private int _nextCannon;

    private static AudioStreamWav[] RenderReports(BattlefieldCue cue) =>
        Enumerable.Range(0, WeaponReports.VariantCount).Select(variant => WeaponReports.Render(cue, variant)).ToArray();

    public AudioStreamWav Get(BattlefieldCue cue)
    {
        if (cue == BattlefieldCue.Rifle)
            return NextReport(_rifleReports, ref _nextRifle);
        if (cue == BattlefieldCue.Cannon)
            return NextReport(_cannonReports, ref _nextCannon);
        if (!_streams.TryGetValue(cue, out var stream))
        {
            stream = Render(cue);
            _streams.Add(cue, stream);
        }
        return stream;
    }

    private static AudioStreamWav NextReport(AudioStreamWav[] reports, ref int index)
    {
        var report = reports[index];
        index = (index + 1) % reports.Length;
        return report;
    }

    private static AudioStreamWav Render(BattlefieldCue cue)
    {
        var duration = cue switch
        {
            BattlefieldCue.ArmorImpact => 0.24,
            BattlefieldCue.ShellImpact => 0.48,
            BattlefieldCue.Explosion => 1.20,
            BattlefieldCue.Footstep => 0.15,
            BattlefieldCue.Weld => 0.08,
            BattlefieldCue.Ambience => 12.0,
            _ => 0.14
        };
        var loop = cue == BattlefieldCue.Ambience;
        var attackTime = loop ? 0.22 : 0.0015;
        var releaseTime = loop ? 0.22 : 0.019;
        var samples = (int)(duration * SampleRate);
        var bytes = new byte[samples * sizeof(short)];
        var random = new Random(9187 + (int)cue);
        var bass = 0d;
        var mid = 0d;
        for (var index = 0; index < samples; index++)
        {
            var t = (double)index / SampleRate;
            var noise = random.NextDouble() * 2 - 1;
            bass += 0.023 * (noise - bass);
            mid += 0.20 * (noise - mid);
            var grit = noise - mid;
            var value = cue switch
            {
                BattlefieldCue.Impact => (0.53 * mid + 0.22 * grit) * Decay(t, 34),
                BattlefieldCue.ArmorImpact => 0.46 * grit * Decay(t, 72)
                    + (0.17 * Wave(t, 1269) + 0.14 * Wave(t, 2017)) * Decay(t, 24),
                BattlefieldCue.ShellImpact => (0.40 * grit + 0.65 * mid) * Decay(t, 23)
                    + (1.2 * bass + 0.32 * Wave(t, 99, -60)) * Decay(t, 9),
                BattlefieldCue.Explosion => (0.42 * grit + 0.81 * mid) * Decay(t, 13)
                    + (1.55 * bass + 0.54 * Wave(t, 59, -19)) * Decay(t, 4.8)
                    + 0.23 * grit * Decay(t, 4.0) * Math.Pow(0.5 + 0.5 * Wave(t, 23), 5),
                BattlefieldCue.Footstep => (0.31 * mid + 0.18 * grit) * Decay(t, 28)
                    + 0.33 * Wave(t, 103, -92) * Decay(t, 41),
                BattlefieldCue.Weld => (0.46 * grit + 0.10 * Wave(t, 220))
                    * (0.21 + 0.79 * Math.Pow(0.5 + 0.5 * Wave(t, 140), 4)) * Decay(t, 13),
                _ => (0.54 + 0.35 * Wave(t, 0.25) + 0.10 * Wave(t, 5.0 / 12.0)) * (0.9 * bass + 0.16 * mid)
                    + 0.035 * Wave(t, 49) + 0.018 * Wave(t, 99.75)
            };
            var envelope = Math.Min(1.0, t / attackTime)
                * Math.Min(1.0, (samples - 1 - index) / (SampleRate * releaseTime));
            var pcm = (short)(Math.Tanh(value * 1.3) * envelope * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(index * sizeof(short)), pcm);
        }

        return new AudioStreamWav
        {
            ResourceName = cue.ToString(),
            Data = bytes,
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            MixRate = SampleRate,
            LoopMode = loop ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
            LoopEnd = samples
        };
    }

    private static double Wave(double time, double frequency, double sweep = 0) =>
        Math.Sin(Math.Tau * time * (frequency + time * sweep));

    private static double Decay(double time, double rate) => Math.Exp(-time * rate);

    public void Dispose()
    {
        foreach (var stream in _streams.Values)
            stream.Dispose();
        _streams.Clear();
        foreach (var stream in _rifleReports)
            stream.Dispose();
        foreach (var stream in _cannonReports)
            stream.Dispose();
    }
}
