using System.Text;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.World;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>The player commands the live sim takes. Never key codes: only what the sim was asked to do.</summary>
/// <para>Appended in the Phase 3 cleanup: <see cref="TravelPlace"/> (auto-travel and the autopilot's long walk put the hero on the route), <see cref="LoadSpeed"/> (the carried load's speed factor),
/// <see cref="Hero"/> (a command the hero asked of the world records: trade, crafting, talk, hire; A = kind | seq &lt;&lt; 8, B = the game second, C = a digest of the command) and
/// <see cref="Action"/> (a hero action outside the desk: camp, autopilot directives, a talk choice, a journey begun or cancelled; A = <see cref="HeroAction"/>, B and C its arguments).
/// The last two act on the world's records, not on the live sim: a replay hands them to <see cref="ReplayOptions.OnRecordCommand"/>.</para>
public enum ReplayKind : byte { Input = 1, Speed = 2, Torch = 3, MoveTo = 4, UsePortal = 5, ClearPath = 6, Ride = 7, TravelPlace = 8, LoadSpeed = 9, Hero = 10, Action = 11, WantedSpeed = 12,
    /// <summary>P4-C: a combat input of the hero (A = input kind, B = first argument, C = second and third packed), and the start and end of a fight (A = fight id, B = the hero's fighter).</summary>
    Fight = 13, FightStart = 14, FightEnd = 15,
    /// <summary>P4-H: a crawl input (A = <c>CrawlInputKind</c>, B and C its arguments), and the hero going down into a site (A = site id) and coming up.</summary>
    Site = 16, SiteStart = 17, SiteEnd = 18,
    /// <summary>The field dressing when a fight ended (the Phase 4 auto-dress stop-gap, gone at P6-B1: an old trace's command is read and skipped; A = bandages held, plus 1 &lt;&lt; 32 when the pack has rope; B = the dresser's skill; C = the dresser's person id, 0 the hero).</summary>
    Dress = 19,
    /// <summary>P5-I review (finding 4): the floor under the hero fell and he landed a level down (A = the level); the construction world's fall is the tick worker's, so the replay is told.</summary>
    DropLevel = 20 }

/// <summary>Hero actions recorded with <see cref="ReplayKind.Action"/> (append only).</summary>
public enum HeroAction : byte { None = 0, TravelBegin = 1, TravelCancel = 2, TravelResume = 3, CampMake = 4, CampJob = 5, CampBreak = 6, Directive = 7, DirectiveStop = 8, TalkChoice = 9, TakeControl = 10,
    /// <summary>A choice on the road (B = <c>EncounterChoice</c>), a hunt, a snare set or taken up (B, C = the hero's region millimetres), a party member's directive (B = person id, C = verb code).</summary>
    EncounterChoice = 11, Hunt = 12, SnareSet = 13, SnareCollect = 14, PartyDirective = 15,
    /// <summary>P8-LV-2: an hour's fishing begun (B = the gear, C = the tile) or a trap or the weir emptied (B = the gear, C = the cell key).</summary>
    Fish = 16 }

/// <summary>One command and the live tick it was issued at (it takes effect at the next step).</summary>
public readonly record struct ReplayCommand(long Tick, ReplayKind Kind, long A = 0, long B = 0, long C = 0)
{
    public static ReplayCommand Input(long tick, MoveInput i) => new(tick, ReplayKind.Input, i.Dx, i.Dy, (i.Sprint ? 1 : 0) | (i.Walk ? 2 : 0));
    public static ReplayCommand Speed(long tick, SimSpeed s) => new(tick, ReplayKind.Speed, (int)s);
    public static ReplayCommand Torch(long tick, bool on) => new(tick, ReplayKind.Torch, on ? 1 : 0);
    public static ReplayCommand MoveTo(long tick, Cell3 c) => new(tick, ReplayKind.MoveTo, c.X, c.Y, c.Z);
    public static ReplayCommand UsePortal(long tick) => new(tick, ReplayKind.UsePortal);
    public static ReplayCommand ClearPath(long tick) => new(tick, ReplayKind.ClearPath);
    public static ReplayCommand Ride(long tick, int code) => new(tick, ReplayKind.Ride, code);
    public static ReplayCommand TravelPlace(long tick, long xMm, long yMm, Facing f) => new(tick, ReplayKind.TravelPlace, xMm, yMm, (int)f);
    public static ReplayCommand LoadSpeed(long tick, int pm) => new(tick, ReplayKind.LoadSpeed, pm);
    public static ReplayCommand WantedSpeed(long tick, SimSpeed s) => new(tick, ReplayKind.WantedSpeed, (int)s);
    public static ReplayCommand Hero(long tick, int kind, long seq, long issuedSec, long digest) => new(tick, ReplayKind.Hero, (long)(byte)kind + (seq << 8), issuedSec, digest);
    public static ReplayCommand Action(long tick, HeroAction a, long b = 0, long c = 0) => new(tick, ReplayKind.Action, (int)a, b, c);
    public static ReplayCommand Fight(long tick, Ravensguard.Sim.Combat.Melee2.FightInput i) => new(tick, ReplayKind.Fight, (int)i.Kind, i.A, ((long)i.B << 32) | (uint)i.C);
    public static ReplayCommand FightStart(long tick, long fightId, int hero) => new(tick, ReplayKind.FightStart, fightId, hero);
    public static ReplayCommand FightEnd(long tick) => new(tick, ReplayKind.FightEnd);
    public static ReplayCommand Site(long tick, Ravensguard.Sim.Sites.CrawlInput i) => new(tick, ReplayKind.Site, (int)i.Kind, i.A, i.B);
    public static ReplayCommand SiteStart(long tick, ulong site) => new(tick, ReplayKind.SiteStart, (long)site);
    public static ReplayCommand SiteEnd(long tick) => new(tick, ReplayKind.SiteEnd);
    public static ReplayCommand DropLevel(long tick, int z) => new(tick, ReplayKind.DropLevel, z);
    public Ravensguard.Sim.Combat.Melee2.FightInput AsFightInput => new((Ravensguard.Sim.Combat.Melee2.FightInputKind)(int)A, (int)B, (int)(C >> 32), (int)(uint)C);
    /// <summary>True for the kinds that act on the world's records rather than on the live sim.</summary>
    public bool IsRecordCommand => Kind is ReplayKind.Hero or ReplayKind.Action;

    /// <summary>One readable line for crash reports ("tick 4021 move_to 12,40,0").</summary>
    public override string ToString() => Kind switch
    {
        ReplayKind.Input => $"tick {Tick} input dx={A} dy={B} sprint={(C & 1) != 0} walk={(C & 2) != 0}",
        ReplayKind.Speed => $"tick {Tick} speed {A}",
        ReplayKind.Torch => $"tick {Tick} torch {(A != 0 ? "on" : "off")}",
        ReplayKind.MoveTo => $"tick {Tick} move_to {A},{B},{C}",
        ReplayKind.UsePortal => $"tick {Tick} use_portal",
        ReplayKind.Ride => $"tick {Tick} ride {A}",
        ReplayKind.TravelPlace => $"tick {Tick} travel_place {A},{B} facing {(Facing)(int)C}",
        ReplayKind.LoadSpeed => $"tick {Tick} load_speed {A}",
        ReplayKind.WantedSpeed => $"tick {Tick} wanted_speed {A}",
        ReplayKind.Hero => $"tick {Tick} hero {A & 0xFF} seq {A >> 8} at {B}s digest {C:X}",
        ReplayKind.Action => $"tick {Tick} action {(HeroAction)(int)A} {B} {C}",
        ReplayKind.Fight => $"tick {Tick} fight {AsFightInput}",
        ReplayKind.FightStart => $"tick {Tick} fight_start {A} hero {B}",
        ReplayKind.FightEnd => $"tick {Tick} fight_end",
        ReplayKind.Site => $"tick {Tick} site {(Ravensguard.Sim.Sites.CrawlInputKind)(int)A} {B} {C}",
        ReplayKind.SiteStart => $"tick {Tick} site_start {A}",
        ReplayKind.SiteEnd => $"tick {Tick} site_end",
        ReplayKind.Dress => $"tick {Tick} dress bandages {A & 0xFFFF_FFFF} rope {(A >> 32) != 0} skill {B} by {(ulong)C}",
        ReplayKind.DropLevel => $"tick {Tick} drop_level {A}",
        _ => $"tick {Tick} clear_path",
    };

    /// <summary>Applies this command to a live world the way the game did.</summary>
    public void Apply(LiveWorld w)
    {
        switch (Kind)
        {
            case ReplayKind.Input: w.SetInput(new MoveInput((int)A, (int)B, (C & 1) != 0, (C & 2) != 0)); break;
            case ReplayKind.Speed: w.SetSpeed((SimSpeed)(int)A); break;
            case ReplayKind.Torch: w.SetTorch(A != 0); break;
            case ReplayKind.MoveTo: w.CommandMoveTo(new Cell3((int)A, (int)B, (int)C)); break;
            case ReplayKind.UsePortal: w.UsePortal(); break;
            case ReplayKind.ClearPath: w.ClearPath(); break;
            case ReplayKind.Ride: w.RideCommand((int)A); break;
            case ReplayKind.TravelPlace: w.TravelPlace(A, B, (Facing)(int)C); break;
            case ReplayKind.LoadSpeed: w.LoadSpeedPm = (int)A; break;
            case ReplayKind.WantedSpeed: w.SetWantedSpeed((SimSpeed)(int)A); break;
            case ReplayKind.Fight: w.FightInput(AsFightInput); break;
            case ReplayKind.FightStart: w.StartFightById(A, (int)B); break;
            case ReplayKind.FightEnd: w.EndFight(); break;
            case ReplayKind.Site: w.SiteInput(new Ravensguard.Sim.Sites.CrawlInput((Ravensguard.Sim.Sites.CrawlInputKind)(int)A, (int)B, (int)C)); break;   // P4-H
            case ReplayKind.SiteStart: w.EnterSiteById((ulong)A); break;
            case ReplayKind.SiteEnd: w.DetachSite(); break;
            case ReplayKind.Dress: break;                                   // P6-B1: the auto-dress is gone; the treatment screen's commands are hero commands (ReplayKind.Hero)
            case ReplayKind.DropLevel: w.DropToLevel((int)A); break;
            // Hero and Action change the world's records (the desk, the camp, the autopilot book): nothing in the live sim
        }
    }
}

/// <summary>
/// The commands since the last autosave (T0 = <see cref="BaseTick"/>) for deterministic replay (testers spec 3.6, 4.5). Thread safe. Saved next to autosaves as
/// <c>replay.trace</c>, compactly: delta-coded ticks and zig-zag varints, so ten minutes of play stays far under 40 KB.
/// </summary>
public sealed class CommandLog
{
    private const uint Magic = 0x4C434752; // "RGCL"
    /// <summary>2: the coordinates of <see cref="ReplayKind.TravelPlace"/> are written as differences from the previous one (a journey places the hero every tick, a metre or so apart). 1 is still read.</summary>
    private const int FormatVersion = 2;
    private readonly List<ReplayCommand> _items = [];
    private readonly object _gate = new();

    /// <summary>The live tick of the autosave this trace starts from.</summary>
    public long BaseTick { get; private set; }
    /// <summary>The newest tick the trace knows (the report moment, or the crash tick).</summary>
    public long EndTick { get; private set; }
    /// <summary>The most commands kept; the oldest go first (a trace is also bounded by the autosave cadence).</summary>
    public int Capacity { get; init; } = 200_000;

    public int Count { get { lock (_gate) return _items.Count; } }
    public IReadOnlyList<ReplayCommand> Items { get { lock (_gate) return _items.ToArray(); } }

    public void Append(ReplayCommand c)
    {
        lock (_gate)
        {
            if (_items.Count >= Capacity) _items.RemoveAt(0);
            _items.Add(c);
            if (c.Tick > EndTick) EndTick = c.Tick;
        }
    }

    public void NoteTick(long tick) { lock (_gate) if (tick > EndTick) EndTick = tick; }

    /// <summary>Starts a new window at an autosave: the log restarts at <paramref name="tick"/> carrying the standing state (input held, speed, torch) so a replay from the save begins right.</summary>
    public void Rebase(long tick, IEnumerable<ReplayCommand> standing)
    {
        lock (_gate) { _items.Clear(); BaseTick = tick; EndTick = tick; foreach (var c in standing) _items.Add(c with { Tick = tick }); }
    }

    /// <summary>The last <paramref name="n"/> commands as text lines (crash.txt).</summary>
    public string Recent(int n = 50)
    {
        lock (_gate) return string.Join('\n', _items.Skip(Math.Max(0, _items.Count - n)).Select(c => c.ToString()));
    }

    public byte[] ToBytes()
    {
        lock (_gate)
        {
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms, Encoding.UTF8, true);
            w.Write(Magic); w.Write((byte)FormatVersion);
            V(w, BaseTick); V(w, EndTick); V(w, _items.Count);
            long prev = BaseTick, px = 0, py = 0;
            foreach (var c in _items)
            {
                V(w, c.Tick - prev); prev = c.Tick; w.Write((byte)c.Kind);
                if (c.Kind == ReplayKind.TravelPlace) { V(w, c.A - px); V(w, c.B - py); V(w, c.C); px = c.A; py = c.B; }
                else { V(w, c.A); V(w, c.B); V(w, c.C); }
            }
            w.Flush();
            return ms.ToArray();
        }
    }

    public static CommandLog FromBytes(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
        if (r.ReadUInt32() != Magic) throw new InvalidDataException("not a replay trace");
        int ver = r.ReadByte();
        if (ver is not (1 or FormatVersion)) throw new InvalidDataException($"replay trace version {ver} is not supported");
        var log = new CommandLog { BaseTick = R(r), EndTick = 0 };
        long end = R(r); int n = (int)R(r);
        long prev = log.BaseTick, px = 0, py = 0;
        for (int i = 0; i < n; i++)
        {
            prev += R(r);
            var kind = (ReplayKind)r.ReadByte();
            long a = R(r), b = R(r), c = R(r);
            if (kind == ReplayKind.TravelPlace && ver >= 2) { a += px; b += py; px = a; py = b; }
            log._items.Add(new ReplayCommand(prev, kind, a, b, c));
        }
        log.EndTick = end;
        return log;
    }

    private static void V(BinaryWriter w, long v)
    {
        ulong z = (ulong)((v << 1) ^ (v >> 63));
        while (z >= 0x80) { w.Write((byte)(z | 0x80)); z >>= 7; }
        w.Write((byte)z);
    }

    private static long R(BinaryReader r)
    {
        ulong z = 0; int shift = 0;
        while (true)
        {
            byte b = r.ReadByte();
            z |= (ulong)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) break;
            shift += 7;
            if (shift > 63) throw new InvalidDataException("bad varint");
        }
        return (long)(z >> 1) ^ -(long)(z & 1);
    }
}
