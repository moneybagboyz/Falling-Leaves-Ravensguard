using System;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>The five buses of the audio spec (3.1).</summary>
public enum Bus { Master, Music, Ambience, Effects, Interface }

/// <summary>Where the listener stands, by zoom band (audio spec 3.2): the camera centre at Close and Street, the hero at Field and Command.</summary>
public enum ZoomBand { Close, Street, Field, Command }

/// <summary>The gain rules of the audio spec in dB and metres. Floats are fine here: audio is Game-side and never read by the sim.</summary>
public static class AudioMath
{
    public const float RangeM = 40f;
    public const int MaxOcclusionWalls = 3;
    public const float WallDb = -6f, LevelDb = -12f;

    /// <summary><c>1 / (1 + d / 4)</c> out to 40 m, silent beyond (1, 1/2, 1/11 and 0 at 0, 4, 40 and 41 m).</summary>
    public static float Falloff(float distM) => distM > RangeM ? 0f : 1f / (1f + Math.Max(0f, distM) / 4f);

    /// <summary>-6 dB for each wall cell between (up to 3), -12 dB for each level between.</summary>
    public static float OcclusionDb(int walls, int levels) => WallDb * Math.Clamp(walls, 0, MaxOcclusionWalls) + LevelDb * Math.Max(0, levels);

    public static float DbToGain(float db) => MathF.Pow(10f, db / 20f);

    /// <summary>Pan -1 (left) to 1 (right) from the screen x of the sound against the screen width.</summary>
    public static float Pan(float screenX, float screenWidth) => screenWidth <= 0f ? 0f : Math.Clamp((screenX - screenWidth / 2f) / (screenWidth / 2f), -1f, 1f);

    /// <summary>The world gain of a sound: fall-off times occlusion times the blow's intensity (0 to 1000, 30% to 100%).</summary>
    public static float WorldGain(float distM, int walls, int levels, int intensity = 1000)
        => Falloff(distM) * DbToGain(OcclusionDb(walls, levels)) * (0.3f + 0.7f * Math.Clamp(intensity, 0, 1000) / 1000f);

    public static float Metres(long mm) => mm / 1000f;
}

/// <summary>The listener: the camera centre at Close and Street, the hero at Field and Command (audio spec 3.2). Positions in mm; <see cref="Level"/> is the storey.</summary>
public readonly record struct Listener(long XMm, long YMm, int Level)
{
    public static Listener Pick(ZoomBand band, Listener camera, Listener hero) => band is ZoomBand.Close or ZoomBand.Street ? camera : hero;
}

/// <summary>Volume 0 to 100 and mute, per bus, as kept in <c>user://settings.cfg</c>.</summary>
public sealed class BusSettings
{
    readonly int[] _vol = [100, 100, 100, 100, 100];
    readonly bool[] _mute = new bool[5];
    public int Volume(Bus b) => _vol[(int)b];
    public bool Muted(Bus b) => _mute[(int)b];
    public void Set(Bus b, int volume, bool mute) { _vol[(int)b] = Math.Clamp(volume, 0, 100); _mute[(int)b] = mute; }
    /// <summary>The linear gain of one bus on its own (0 when muted).</summary>
    public float Linear(Bus b) => _mute[(int)b] ? 0f : _vol[(int)b] / 100f;
    /// <summary>The gain a sound on <paramref name="b"/> really gets: its bus times the master.</summary>
    public float Effective(Bus b) => b == Bus.Master ? Linear(Bus.Master) : Linear(b) * Linear(Bus.Master);
}
