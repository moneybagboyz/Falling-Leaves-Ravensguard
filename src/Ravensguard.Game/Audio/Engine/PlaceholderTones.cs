using System;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>
/// Placeholder sound until the files arrive (D3, P8-AU-2): a quiet tone or noise burst made from the name of the sound, 16-bit mono PCM. The same name and variant always give the same
/// samples. Loops are whole cycles so they join without a click.
/// </summary>
public static class PlaceholderTones
{
    public const int Rate = 22_050;

    static uint Fnv(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return h; }

    /// <summary>A one-shot: a decaying tone (sharp, with noise, for blows and breaks; a held two-note for horns).</summary>
    public static short[] OneShot(string name, int variant, int ms)
    {
        uint h = Fnv(name);
        double f = 140 + h % 700 + variant * 23;
        int n = Rate * Math.Max(40, ms) / 1000;
        var d = new short[n];
        uint seed = h ^ (uint)(variant * 2654435761u);
        bool horn = name.Contains("horn", StringComparison.Ordinal);
        bool noisy = !horn && (name.Contains("hit", StringComparison.Ordinal) || name.Contains("block", StringComparison.Ordinal) || name.Contains("break", StringComparison.Ordinal));
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate, env = horn ? Math.Min(1, i / 800.0) * Math.Min(1, (n - i) / 2000.0) : Math.Exp(-6.0 * i / n) * Math.Min(1, i / 60.0);
            double s = Math.Sin(2 * Math.PI * f * t) + (horn ? 0.5 * Math.Sin(2 * Math.PI * f * 1.5 * t) : 0);
            if (noisy) { seed = seed * 1664525 + 1013904223; s = 0.4 * s + 0.6 * (((seed >> 16) & 0x7FFF) / 16384.0 - 1.0); }
            d[i] = (short)(s * env * 0.18 * short.MaxValue);
        }
        return d;
    }

    /// <summary>A loop of <paramref name="ms"/> (rounded to whole half-seconds): two low sines on whole cycles.</summary>
    public static short[] Loop(string id, int ms = 2000)
    {
        uint h = Fnv(id);
        int halves = Math.Max(1, ms / 500);
        int n = Rate / 2 * halves;
        double a = 2 * (55 + h % 120) / 2.0, b = 2 * (170 + (h >> 8) % 200) / 2.0; // multiples of 1 Hz: whole cycles in 1 s
        a = Math.Round(a); b = Math.Round(b);
        var d = new short[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate;
            d[i] = (short)((0.6 * Math.Sin(2 * Math.PI * a * t) + 0.4 * Math.Sin(2 * Math.PI * b * t)) * 0.10 * short.MaxValue);
        }
        return d;
    }
}
