using System.Buffers.Binary;
using Godot;

namespace IronDominion.Game;

// Render short pressure pulses, filtered noise and early reflections into
// reusable samples. The tactical scene plays the reports as point sources.
internal static class WeaponReports
{
    public const int VariantCount = 3;
    private const int SampleRate = 48000;
    private static readonly (double Delay, double Gain)[] RifleReflections =
        [(0.036, 0.19), (0.061, -0.10), (0.094, 0.07), (0.143, -0.04)];
    private static readonly (double Delay, double Gain)[] CannonReflections =
        [(0.052, 0.22), (0.088, -0.16), (0.134, 0.14), (0.201, 0.09), (0.308, -0.05), (0.421, 0.03)];

    public static AudioStreamWav Render(BattlefieldCue cue, int variant)
    {
        var cannon = cue == BattlefieldCue.Cannon;
        var dry = new double[(int)(SampleRate * (cannon ? 0.76 : 0.13))];
        var random = new Random((cannon ? 9173 : 181) + variant * 43);
        var lowest = 0d;
        var low = 0d;
        var middle = 0d;
        var upper = 0d;
        var air = 0d;
        var bassFilter = Coefficient(120);
        var lowFilter = Coefficient(360);
        var middleFilter = Coefficient(1600);
        var upperFilter = Coefficient(5300);
        var airFilter = Coefficient(10500);
        var variation = 1.0 + (variant - 1) * 0.07;
        for (var sample = 0; sample < dry.Length; sample++)
        {
            var time = (double)sample / SampleRate;
            var noise = random.NextDouble() * 2 - 1;
            lowest += (noise - lowest) * bassFilter;
            low += (noise - low) * lowFilter;
            middle += (noise - middle) * middleFilter;
            upper += (noise - upper) * upperFilter;
            air += (noise - air) * airFilter;

            if (cannon)
            {
                var crack = (air - middle) * 2.5 * Math.Exp(-190 * time);
                var body = ((low - lowest) * 2.9 + (middle - low) * 1.5) * Math.Exp(-31 * time);
                var pressure = 0.84 * Pulse(time, 0.0026 * variation)
                    + 0.30 * Pulse(time, 0.0081 * variation);
                var rumble = (lowest * 4.9 + (low - lowest) * 1.8) * Math.Exp(-7.2 * time);
                var recoil = (upper - low) * (0.55 * Tap(time, 0.046 * variation, 175)
                    + 0.19 * Tap(time, 0.075 * variation, 120));
                dry[sample] = crack + body + pressure + rumble + recoil;
            }
            else
            {
                var crack = (air - low) * 2.8 * Math.Exp(-240 * time)
                    + 0.82 * Pulse(time, 0.00053 * variation);
                var body = ((middle - lowest) * 2.5 + 1.05 * low) * Math.Exp(-81 * time);
                var action = (upper - low) * (0.42 * Tap(time, 0.019 * variation, 300)
                    + 0.25 * Tap(time, 0.033 * variation, 220));
                dry[sample] = crack + body + action;
            }
            dry[sample] *= Math.Min(1.0, time / 0.00018);
        }

        var mixed = new double[(int)(SampleRate * (cannon ? 1.20 : 0.29))];
        dry.CopyTo(mixed, 0);
        var reflections = cannon ? CannonReflections : RifleReflections;
        foreach (var (delay, gain) in reflections)
        {
            var first = (int)(delay * variation * SampleRate);
            var reflected = 0d;
            var damping = Coefficient(cannon ? 1600 / (1 + 3 * delay) : 2700 / (1 + 7 * delay));
            var reflectedLength = Math.Min(dry.Length, mixed.Length - first);
            for (var index = 0; index < reflectedLength; index++)
            {
                reflected += (dry[index] - reflected) * damping;
                mixed[first + index] += reflected * gain;
            }
        }

        // Soft-clip only the strongest transients, then leave headroom for
        // overlapping reports in the positional mixer.
        var peak = 0d;
        for (var index = 0; index < mixed.Length; index++)
        {
            var fade = Math.Min(1.0, (mixed.Length - 1 - index) / (SampleRate * 0.035));
            mixed[index] = Math.Tanh(mixed[index] * 0.88) * fade;
            peak = Math.Max(peak, Math.Abs(mixed[index]));
        }

        var data = new byte[mixed.Length * sizeof(short)];
        var scale = (cannon ? 0.94 : 0.90) * short.MaxValue / peak;
        for (var index = 0; index < mixed.Length; index++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(index * sizeof(short)),
                (short)(mixed[index] * scale));
        }

        return new AudioStreamWav
        {
            ResourceName = cue.ToString(),
            MixRate = SampleRate,
            Format = AudioStreamWav.FormatEnum.Format16Bits,
            Data = data
        };
    }

    private static double Coefficient(double cutoff) => 1 - Math.Exp(-Math.Tau * cutoff / SampleRate);

    private static double Pulse(double time, double width)
    {
        var phase = time / width;
        return (1 - phase) * Math.Exp(-phase);
    }

    private static double Tap(double time, double delay, double decay)
    {
        var age = time - delay;
        return age < 0 ? 0 : Math.Min(1, age * 3000) * Math.Exp(-age * decay);
    }
}
