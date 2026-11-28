using System;
using System.Collections.Generic;

namespace Ravensguard.Game.Audio.Engine;

public sealed record Voice(int Handle, string Sound, int Priority, Bus Bus, long StartMs, long EndMs, float Gain, float Pan, int Variant);

/// <summary>
/// At most 48 voices at once (audio spec 3.1). A new sound takes a free voice, or the lowest-priority one (the oldest of those) if its own priority is higher. With 60 sounds at once
/// the 48 of highest priority play (AU-1). Pure bookkeeping: the backend plays what the bank says.
/// </summary>
public sealed class VoiceBank
{
    public const int Max = 48;
    readonly List<Voice> _v = [];
    int _next = 1;
    public IReadOnlyList<Voice> Active => _v;
    public int Dropped { get; private set; }

    /// <summary>Drop the voices that have ended; returns their handles.</summary>
    public List<int> Expire(long nowMs)
    {
        var gone = new List<int>();
        for (int i = _v.Count - 1; i >= 0; i--) if (_v[i].EndMs <= nowMs) { gone.Add(_v[i].Handle); _v.RemoveAt(i); }
        return gone;
    }

    /// <summary>Ask for a voice; null when the pool is full of sounds at least as important. <paramref name="stolen"/> is the handle cut off to make room (0 if none).</summary>
    public Voice? Request(string sound, int priority, Bus bus, long nowMs, int durationMs, float gain, float pan, int variant, out int stolen)
    {
        stolen = 0;
        if (_v.Count >= Max)
        {
            int low = 0;
            for (int i = 1; i < _v.Count; i++) if (_v[i].Priority < _v[low].Priority || (_v[i].Priority == _v[low].Priority && _v[i].StartMs < _v[low].StartMs)) low = i;
            if (_v[low].Priority >= priority) { Dropped++; return null; }
            stolen = _v[low].Handle;
            _v.RemoveAt(low);
        }
        var voice = new Voice(_next++, sound, priority, bus, nowMs, nowMs + durationMs, gain, pan, variant);
        _v.Add(voice);
        return voice;
    }

    public void Clear() { _v.Clear(); }
}
