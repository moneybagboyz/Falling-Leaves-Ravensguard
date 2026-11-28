using System;
using System.Collections.Generic;
using System.Linq;
using Ravensguard.Content;

namespace Ravensguard.Game.Audio.Engine;

/// <summary>What plays the sound: Godot in the game, a recorder in the tests. The engine never asks it anything back.</summary>
public interface IAudioBackend
{
    /// <summary>Start a one-shot (<paramref name="file"/> empty: a generated tone).</summary>
    void PlayVoice(Voice voice, string file);
    void StopVoice(int handle);
    /// <summary>Set the level of a looping channel (beds, ambience, music stems); 0 lets it go.</summary>
    void SetLoop(string channel, string id, string file, float gain, Bus bus);
}

/// <summary>Walls and levels between two points, read from the world snapshot (never written).</summary>
public interface IOcclusionProbe
{
    (int Walls, int Levels) Between(long ax, long ay, int alevel, long bx, long by, int blevel);
}

/// <summary>What the engine reads each frame, all from sim snapshots (audio spec 3).</summary>
public sealed class AudioFrame
{
    public Listener Listener;
    public IReadOnlyList<Combatant> Fighters = [];
    public bool HostileNear, Warning, Contact;
    public string Place = "road", Weather = "clear", HourBand = "day";
    public float ScreenWidth = 960f, PxPerM = 24f;
}

/// <summary>
/// The audio engine (P8-AU-1): buses, 48 voices, positional play with occlusion, the battle bed, ambience and music. It reads events and snapshots; it holds no game state, draws no sim
/// randomness (its variants come from a Game-side source) and has no reference to the sim.
/// </summary>
public sealed class AudioEngine
{
    public sealed record Row(string Id, int Priority, bool Silent, bool BedExempt, Bus Bus, IReadOnlyList<string> Files);

    readonly IAudioBackend _backend;
    readonly Dictionary<string, Row> _rows = new(StringComparer.Ordinal);
    readonly Func<int, int, int> _rand;
    readonly Dictionary<string, float> _sent = new(StringComparer.Ordinal);
    readonly Dictionary<string, (string Id, string File, Bus Bus)> _channels = new(StringComparer.Ordinal);
    public VoiceBank Voices { get; } = new();
    public BattleBed Bed { get; } = new();
    public AmbienceMixer Ambience { get; }
    public MusicDirector Music { get; }
    public BusSettings Buses { get; } = new();
    public IOcclusionProbe? Occlusion { get; set; }
    public Listener Listener { get; private set; }
    public long NowMs { get; private set; }
    public float ScreenWidth { get; private set; } = 960f;
    public float PxPerM { get; private set; } = 24f;
    public int Played { get; private set; }
    public int Culled { get; private set; }

    public AudioEngine(IAudioBackend backend, IEnumerable<AudioEventDef> events, IEnumerable<AmbienceDef> ambience, IEnumerable<MusicDef> music, Func<int, int, int>? rand = null)
    {
        _backend = backend;
        _rand = rand ?? new Random().Next;
        foreach (var e in events) _rows[e.Id] = new Row(e.Id, e.Priority, e.Silent, e.BedExempt, e.Bus == "interface" ? Bus.Interface : Bus.Effects, e.Files);
        Ambience = new AmbienceMixer(ambience);
        Music = new MusicDirector(music, _rand);
    }

    public Row? RowOf(string name) => _rows.GetValueOrDefault(name);

    /// <summary>How long a one-shot holds its voice: the weightier the sound, the longer it rings.</summary>
    public static int DurationMs(int priority) => Math.Clamp(200 + 30 * priority, 200, 1200);

    /// <summary>Ask for a world sound by name at a place in mm. Returns the voice it got, or null (silent row, too far, held back by the bed, or out-ranked).</summary>
    public Voice? Play(string name, long xMm, long yMm, int intensity, bool hero = false, int level = 0)
    {
        if (!_rows.TryGetValue(name, out var row) || row.Silent) return null;
        if (Bed.Blocks(row.Priority, row.BedExempt, hero)) return null;
        float dx = AudioMath.Metres(xMm - Listener.XMm), dy = AudioMath.Metres(yMm - Listener.YMm);
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist > AudioMath.RangeM) { Culled++; return null; }
        var (walls, levels) = Occlusion?.Between(xMm, yMm, level, Listener.XMm, Listener.YMm, Listener.Level) ?? (0, Math.Abs(level - Listener.Level));
        float gain = AudioMath.WorldGain(dist, walls, levels, intensity) * Buses.Effective(row.Bus);
        if (gain < 0.001f) { Culled++; return null; }
        float pan = AudioMath.Pan(ScreenWidth / 2f + dx * PxPerM, ScreenWidth);
        int nvar = Math.Clamp(row.Files.Count, 1, 6);
        int variant = nvar > 1 ? _rand(0, nvar) : _rand(0, 3);
        var v = Voices.Request(name, row.Priority, row.Bus, NowMs, DurationMs(row.Priority), gain, pan, variant, out int stolen);
        if (stolen != 0) _backend.StopVoice(stolen);
        if (v == null) return null;
        Played++;
        _backend.PlayVoice(v, variant < row.Files.Count ? row.Files[variant] : "");
        return v;
    }

    /// <summary>Step the engine by a frame: voices that ended, the bed, ambience, music, and the loop levels pushed to the backend.</summary>
    public void Update(int dtMs, AudioFrame f)
    {
        NowMs += dtMs;
        Listener = f.Listener; ScreenWidth = f.ScreenWidth; PxPerM = f.PxPerM;
        foreach (var h in Voices.Expire(NowMs)) _backend.StopVoice(h);
        Bed.Update(NowMs, f.Listener, f.Fighters);
        Ambience.Update(dtMs, f.Place, f.Weather, f.HourBand);
        Music.Update(dtMs, f.HostileNear, f.Warning, f.Contact);

        var live = new Dictionary<string, (string Id, string File, float Gain, Bus Bus)>(StringComparer.Ordinal);
        foreach (var id in new[] { BattleBed.Clash, BattleBed.Shouts, BattleBed.Horses }) live["bed:" + id] = (id, "", Bed.Level(id), Bus.Effects);
        foreach (var (id, lv) in Ambience.Levels) live["amb:" + id] = (id, Ambience.FileOf(id), lv, Bus.Ambience);
        foreach (var (id, lv) in Music.Levels) live["mus:" + id] = (id, Music.FileOf(id), lv, Bus.Music);
        foreach (var (ch, c) in live)
        {
            float g = c.Gain * Buses.Effective(c.Bus);
            if (_sent.TryGetValue(ch, out var last) && MathF.Abs(last - g) < 0.002f) continue;
            if (g <= 0f && !_sent.ContainsKey(ch)) continue;
            _sent[ch] = g;
            _channels[ch] = (c.Id, c.File, c.Bus);
            _backend.SetLoop(ch, c.Id, c.File, g, c.Bus);
        }
        foreach (var ch in _sent.Keys.Where(k => !live.ContainsKey(k) && _sent[k] > 0f).ToList())
        {
            _sent[ch] = 0f;
            var c = _channels[ch];
            _backend.SetLoop(ch, c.Id, c.File, 0f, c.Bus);
        }
    }
}
