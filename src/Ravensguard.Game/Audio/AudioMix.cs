using Godot;

namespace Ravensguard.Game.Audio;

/// <summary>The five buses of the audio spec and their profile volumes (0 to 100). The audio engine (P8-AU-1) asks <see cref="Gain"/> for the linear gain of a bus; until it exists only Godot's own master bus is driven here.</summary>
public enum MixBus { Master, Music, Ambience, Effects, Interface }

public static class AudioMix
{
    /// <summary>The volume 0 to 100 a bus is set to.</summary>
    public static int Volume(MixBus b)
    {
        var s = Settings.Data;
        return b switch { MixBus.Music => s.VolMusic, MixBus.Ambience => s.VolAmbience, MixBus.Effects => s.VolEffects, MixBus.Interface => s.VolInterface, _ => s.VolMaster };
    }

    public static bool Muted(MixBus b)
    {
        var s = Settings.Data;
        return b switch { MixBus.Music => s.MuteMusic, MixBus.Ambience => s.MuteAmbience, MixBus.Effects => s.MuteEffects, MixBus.Interface => s.MuteInterface, _ => s.MuteMaster };
    }

    public static void SetMuted(MixBus b, bool m)
    {
        var s = Settings.Data;
        switch (b) { case MixBus.Music: s.MuteMusic = m; break; case MixBus.Ambience: s.MuteAmbience = m; break; case MixBus.Effects: s.MuteEffects = m; break; case MixBus.Interface: s.MuteInterface = m; break; default: s.MuteMaster = m; break; }
    }

    public static void SetVolume(MixBus b, int v)
    {
        v = Mathf.Clamp(v, 0, 100);
        var s = Settings.Data;
        switch (b) { case MixBus.Music: s.VolMusic = v; break; case MixBus.Ambience: s.VolAmbience = v; break; case MixBus.Effects: s.VolEffects = v; break; case MixBus.Interface: s.VolInterface = v; break; default: s.VolMaster = v; break; }
    }

    /// <summary>Linear gain of a bus: its own volume times the master's, as a fraction.</summary>
    public static float Gain(MixBus b) => (b == MixBus.Master ? 1f : Muted(MixBus.Master) ? 0f : Volume(MixBus.Master) / 100f) * (Muted(b) ? 0f : Volume(b) / 100f);

    /// <summary>Mono output: the engine sums both channels (read by the audio engine).</summary>
    public static bool Mono => Settings.Data.Mono;

    /// <summary>Pushes the profile's volumes and mutes to the engine's buses (the audio host applies the master itself); with no host only Godot's master bus is driven.</summary>
    public static void Apply()
    {
        if (AudioHost.Instance is { } host) { host.LoadSettings(); return; }
        if (AudioServer.BusCount > 0) AudioServer.SetBusVolumeDb(0, Volume(MixBus.Master) <= 0 || Muted(MixBus.Master) ? -80f : Mathf.LinearToDb(Volume(MixBus.Master) / 100f));
    }
}
