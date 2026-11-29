using System;
using System.Collections.Generic;

namespace Ravensguard.Game.Presentation;

/// <summary>
/// Blood on the ground that stays (P8-PP-2, presentation polish 2.2, PP-7). Game-side only and never saved: the decals of a site are made from the wound events of the fights seen there and live
/// in memory for this session (a loaded game starts clean, and a fight in view rebuilds its own from the log). A decal is red and fresh, darkens after 2 game hours, fades over its third day and is gone at
/// 3 game days; rain washes outdoor ones at once (and none is made outdoors while it rains). Ages are whole game minutes read from the snapshot clock, never real time, so a paused or fast-forwarded game ages them right.
/// Plain C# with no Godot types, so the tests compile it as it is.
/// </summary>
public sealed class BloodDecals
{
    public const int DarkenAfterMin = 2 * 60, FadeStartMin = 2 * 24 * 60, GoneAfterMin = 3 * 24 * 60, MaxPerSite = 400, MaxSites = 24;
    /// <summary>The opacity of a decal that has not begun to fade, in permille.</summary>
    public const int FullAlphaPm = 600;

    public readonly record struct Decal(int XMm, int YMm, int Size, int Shade, long BornMin, bool Outdoor);

    public enum Tone : byte { Fresh, Dark }

    readonly Dictionary<string, List<Decal>> _sites = new(StringComparer.Ordinal);
    readonly List<string> _order = [];

    public int Count { get { int n = 0; foreach (var l in _sites.Values) n += l.Count; return n; } }

    /// <summary>Is the decal gone at <paramref name="nowMin"/>: 3 days old, or outdoors in rain.</summary>
    public static bool Gone(in Decal d, long nowMin, bool raining) => Math.Max(0, nowMin - d.BornMin) >= GoneAfterMin || (raining && d.Outdoor);

    public static Tone ToneOf(in Decal d, long nowMin) => Math.Max(0, nowMin - d.BornMin) >= DarkenAfterMin ? Tone.Dark : Tone.Fresh;

    /// <summary>Opacity in permille: full until the third day, then falling to nothing at 3 days.</summary>
    public static int AlphaPm(in Decal d, long nowMin)
    {
        long age = Math.Max(0, nowMin - d.BornMin);
        if (age >= GoneAfterMin) return 0;
        if (age <= FadeStartMin) return FullAlphaPm;
        return (int)(FullAlphaPm * (GoneAfterMin - age) / (GoneAfterMin - FadeStartMin));
    }

    /// <summary>Adds a decal at a site; none outdoors while it rains (the rain would have taken it), none when it is already gone.</summary>
    public bool Add(string site, in Decal d, long nowMin, bool raining)
    {
        if (Gone(d, nowMin, raining)) return false;
        if (!_sites.TryGetValue(site, out var l))
        {
            if (_order.Count >= MaxSites) { _sites.Remove(_order[0]); _order.RemoveAt(0); }
            _sites[site] = l = []; _order.Add(site);
        }
        l.Add(d);
        if (l.Count > MaxPerSite) l.RemoveAt(0);
        return true;
    }

    /// <summary>Drops what is gone (aged out, or washed) from every site; an empty site is forgotten.</summary>
    public void Prune(long nowMin, bool raining)
    {
        for (int i = _order.Count - 1; i >= 0; i--)
        {
            var l = _sites[_order[i]];
            l.RemoveAll(d => Gone(d, nowMin, raining));
            if (l.Count == 0) { _sites.Remove(_order[i]); _order.RemoveAt(i); }
        }
    }

    /// <summary>The decals of a site that are still there (every site is pruned first).</summary>
    public IReadOnlyList<Decal> At(string site, long nowMin, bool raining)
    {
        Prune(nowMin, raining);
        return _sites.TryGetValue(site, out var l) ? l : [];
    }

    public void Clear() { _sites.Clear(); _order.Clear(); }

    /// <summary>The colour of a decal as r, g, b bytes (a fresh red, then a dark brown).</summary>
    public static (byte R, byte G, byte B) Colour(in Decal d, long nowMin) => ToneOf(d, nowMin) == Tone.Fresh ? ((byte)140, (byte)13, (byte)13) : ((byte)58, (byte)24, (byte)14);
}
