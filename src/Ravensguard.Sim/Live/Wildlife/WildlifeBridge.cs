using Ravensguard.Content;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Travel;
using Ravensguard.Sim.WorldGen;

namespace Ravensguard.Sim.Live;

/// <summary>The component cache of one live animal (P8-LV-1). The record is the book it comes from (the cell's game stock, farming's livestock row, the household count); this only holds where the animal stands and what it does. Owned by the main thread.</summary>
public sealed class LiveBeast
{
    public ulong Id, Herd;
    public int Member;
    public BeastKind Kind;
    public HerdSource Source;
    public string Species = "";
    public long HomeXMm, HomeYMm, X, Y, PrevX, PrevY;
    public int RangeM, HeadX = 1024, HeadY, Cell = -1, Tile = -1, RegionId;
    public long OriginXM, OriginYM;
    public BeastMode Mode;
    public long OutsideSince = -1, FleeUntil = long.MinValue, KilledAtSec = long.MinValue, LastKillSec = -(1L << 40);
    /// <summary>The fight kit a fighting animal uses (the existing <c>wolf</c> and <c>bear</c> rows; a boar bites like a wolf) and the body plan of the kit; empty for the animals that only run.</summary>
    public string Kit = "";
    public string Plan = "quadruped";
    /// <summary>Who a wolf is tracking: the prey animal's id, or the person it stalks (0 none).</summary>
    public ulong Target;
    public bool StalkingPerson;
    public bool StockBacked => Source == HerdSource.Game;
}

/// <summary>What the street view draws of one animal this tick.</summary>
public readonly record struct LiveAnimal(ulong Id, BeastKind Kind, string Species, long XMm, long YMm, long PrevXMm, long PrevYMm, int HeadX, int HeadY, BeastMode Mode, HerdSource Source);

/// <summary>A wolf close in on a person it has stalked through a hard winter: the street view may open the road fight (the fight kit is <see cref="Kit"/>).</summary>
public readonly record struct StalkThreat(ulong Wolf, EntityId Person, long XMm, long YMm, string Kit);

/// <summary>A kill the wolves made in the bubble: the cell and the micro-animals to take off its game stock (<see cref="WildlifeBridge.ApplyPredation"/>).</summary>
public readonly record struct PredationKill(int RegionId, int Cell, long Micro, ulong Pack, long Sec);

/// <summary>Why a hunter's shot at a stalked animal came to nothing.</summary>
public enum TakeResult : byte { Taken, Missed, TooFar, Fled, NotGame, NoStock }

/// <summary>
/// The LODBridge for wildlife (plan 2.3, P8-LV-1): the animals of the bubbles are promoted from the books, never kept as a second record. A herd of deer or boar is the game stock of a
/// cell; a flock of sheep or a herd of cattle is farming's livestock row; wolves follow the prey; the yard (pigs, hens, dogs, cats, birds) follows the household count. A live animal's
/// position is its herd's wandering (a pure function of the herd and the game second, <see cref="Base"/>) with the live reactions on top (flight, the hunt, the stalk), stepped in whole
/// game seconds so a run at 1x and at 8x walks the same animals the same way. Killing one takes the carcass's mass off the tile's stock through <see cref="TravelState.Kill"/>; a wolf's kill
/// takes the same off the cell's stock (<see cref="ApplyPredation"/>), so the stock stays one book and a herd's head count is always read from it.
/// </summary>
public sealed class WildlifeBridge
{
    public const int WaypointBlockSec = 600, WalkMmps = 1200, FleeMmps = 7000, HuntMmps = 8000, StalkMmps = 1800, FlyMmps = 3000;
    public const int AlertM = 30, FleeSec = 25, WolfSightM = 140, WolfKillM = 6, StalkMinM = 25, StalkMaxM = 45, TakeBowM = 18, TakeMeleeM = 3, PredationCooldownSec = 6 * 3600;

    private readonly ContentDatabase _db;
    private readonly SortedDictionary<ulong, LiveBeast> _live = [];
    private readonly Dictionary<ulong, ulong> _herdSeed = [];
    private long _lastStep = long.MinValue;
    private readonly List<PredationKill> _kills = [];
    private readonly List<StalkThreat> _threats = [];
    private ulong _seed;
    private int _roadSerial;
    public int Promotions { get; private set; }
    public int Demotions { get; private set; }
    public int Count => _live.Count;
    public IReadOnlyCollection<LiveBeast> All => _live.Values;
    public LiveBeast? Get(ulong id) => _live.GetValueOrDefault(id);

    public WildlifeBridge(ContentDatabase db) { _db = db; }

    // ------------------------------------------------------------------ the records side: who is live

    /// <summary>
    /// Brings the live set into line with the books: derives the herds the bubbles hold (<see cref="WildlifeRecordsDerive.Derive"/>), promotes each missing animal at the place its herd's day
    /// puts it, brings a herd's members into line with the head count the book now reads (the highest member goes first, a new one is born at the herd), and demotes an animal that has
    /// stayed beyond 200 m for 100 game seconds. Road animals (<see cref="SpawnRoad"/>) are not in any book and are left to <see cref="Release"/>.
    /// </summary>
    public void Refresh(IReadOnlyList<WildlifeRecords> regions, (long X, long Y)[] centres, long nowSec, Season season, int year)
    {
        if (regions.Count > 0) _seed = regions[0].Seed;
        var herds = WildlifeRecordsDerive.Derive(regions, _db, centres, season, year);
        var want = new HashSet<ulong>();
        foreach (var h in herds)
        {
            _herdSeed[h.Id] = h.Id;
            for (int m = 0; m < h.Heads; m++) want.Add(WildlifeRecordsDerive.AnimalId(h.Id, m));
            // members now in the herd, ascending member; new members promoted, surplus ones (the stock fell) given back
            for (int m = 0; m < h.Heads; m++)
            {
                ulong id = WildlifeRecordsDerive.AnimalId(h.Id, m);
                if (_live.ContainsKey(id)) continue;
                if (_taken.Contains(id)) continue;
                var b = Make(h, m, regions[0].Seed, nowSec);
                var (bx, by) = Base(b, nowSec, out _); b.X = b.PrevX = bx; b.Y = b.PrevY = by;
                if (!Bubble.InsidePromote(NearestD2(centres, b.X, b.Y))) continue;
                _live[id] = b; Promotions++;
            }
        }
        foreach (var b in _live.Values.ToList())
        {
            if (b.Source == HerdSource.Road) { if (Demote(b, centres, nowSec)) { _live.Remove(b.Id); Demotions++; } continue; }
            if (!want.Contains(b.Id)) { if (herds.Any(h => h.Id == b.Herd)) { _live.Remove(b.Id); Demotions++; _taken.Remove(b.Id); } else if (Demote(b, centres, nowSec)) { _live.Remove(b.Id); Demotions++; } continue; }
            if (Demote(b, centres, nowSec)) { _live.Remove(b.Id); Demotions++; }
        }
        _taken.RemoveWhere(id => !want.Contains(id));
        _dirty = true;
    }
    private readonly HashSet<ulong> _taken = [];
    private bool _dirty = true;

    private static long NearestD2((long X, long Y)[] centres, long x, long y) => Bubble.Nearest(centres, x, y).D2;
    private static bool Demote(LiveBeast b, (long X, long Y)[] centres, long nowSec)
    {
        long since = b.OutsideSince; bool d = Bubble.ShouldDemote(NearestD2(centres, b.X, b.Y), nowSec, ref since); b.OutsideSince = since; return d;
    }

    private LiveBeast Make(HerdRecord h, int member, ulong seed, long nowSec)
    {
        var b = new LiveBeast { Id = WildlifeRecordsDerive.AnimalId(h.Id, member), Herd = h.Id, Member = member, Kind = h.Kind, Source = h.Source, Species = h.Species, HomeXMm = h.HomeXMm, HomeYMm = h.HomeYMm, RangeM = h.RangeM, Cell = h.Cell, Tile = h.Tile, RegionId = h.RegionId, OriginXM = h.OriginXM, OriginYM = h.OriginYM };
        FitFor(b);
        _ = seed; _ = nowSec;
        return b;
    }

    private static void FitFor(LiveBeast b)
    {
        switch (b.Kind)
        {
            case BeastKind.Wolf: b.Kit = "wolf"; b.Plan = "quadruped"; break;
            case BeastKind.Bear: b.Kit = "bear"; b.Plan = "cave_beast"; break;
            case BeastKind.Boar: b.Kit = "wolf"; b.Plan = "quadruped"; break;      // a boar bites and gores like the wolf's natural weapon: no row of its own
            default: b.Kit = ""; break;
        }
    }

    /// <summary>
    /// A road encounter's animals (the wolves and the bear of the encounter table) as live animals at the spawn point, closing on the hero. They belong to no book: <see cref="Release"/> them when the
    /// encounter ends. Ids are made from the event's second and a serial, so a replay makes the same ones.
    /// </summary>
    public IReadOnlyList<ulong> SpawnRoad(string archetype, int count, long xMm, long yMm, long nowSec)
    {
        var ids = new List<ulong>();
        var kind = archetype == "bear" ? BeastKind.Bear : BeastKind.Wolf;
        for (int i = 0; i < count; i++)
        {
            ulong id = (0xFUL << 60) | ((ulong)(nowSec & 0xFFFFFFFFFFL) << 12) | (uint)((_roadSerial++ & 0xF) << 8) | (uint)i;
            int dx = DetRng.Range(_seed, nowSec, id, RngStreams.WildMemberOffset, 0, -4000, 4001), dy = DetRng.Range(_seed, nowSec, id, RngStreams.WildMemberOffset, 1, -4000, 4001);
            var b = new LiveBeast { Id = id, Herd = id, Member = i, Kind = kind, Source = HerdSource.Road, Species = archetype, HomeXMm = xMm, HomeYMm = yMm, RangeM = 20, X = xMm + dx, Y = yMm + dy, PrevX = xMm + dx, PrevY = yMm + dy, Mode = BeastMode.Hunt };
            FitFor(b); _live[id] = b; ids.Add(id); Promotions++;
        }
        _dirty = true;
        return ids;
    }

    /// <summary>Gives back the road animals of an encounter that is over.</summary>
    public int Release(IEnumerable<ulong> ids) { int n = 0; foreach (var id in ids) if (_live.TryGetValue(id, out var b) && b.Source == HerdSource.Road && _live.Remove(id)) { n++; Demotions++; } _dirty = true; return n; }

    // ------------------------------------------------------------------ the pure part: where the day puts an animal

    private static long Isqrt(long n) => ProductionSystem.ISqrt(n);

    /// <summary>The hour of the day (0..23).</summary>
    public static int HourOf(long sec) => (int)(sec / TimeConst.SecondsPerHour % 24);

    /// <summary>What the daily rhythm asks of a kind at a game second: deer and boar rest at midday and in the night, the flocks and herds are folded at night and all winter, hens roost, cats lie up by day, dogs and birds go on.</summary>
    public static BeastMode Rhythm(BeastKind k, long sec, Season season)
    {
        int h = HourOf(sec);
        bool night = h >= 21 || h < 5;
        switch (k)
        {
            case BeastKind.Deer or BeastKind.Boar: return night || (h >= 11 && h < 15) ? BeastMode.Rest : BeastMode.Graze;
            case BeastKind.Sheep or BeastKind.Cattle: return night || season == Season.Winter && (h < 8 || h >= 16) ? BeastMode.Fold : BeastMode.Graze;
            case BeastKind.Pig: return night || season == Season.Winter ? BeastMode.Fold : BeastMode.Graze;
            case BeastKind.Poultry: return h >= 19 || h < 6 ? BeastMode.Fold : BeastMode.Graze;
            case BeastKind.Cat: return h >= 10 && h < 16 ? BeastMode.Rest : BeastMode.Graze;
            case BeastKind.Wolf or BeastKind.Bear: return h >= 8 && h < 17 ? BeastMode.Rest : BeastMode.Graze;
            default: return BeastMode.Graze;
        }
    }

    private Season _season = Season.Spring;

    /// <summary>
    /// Where the animal's rhythm puts it at a game second, and the mode: the herd's waypoint of the ten-minute block (stream 0x8C2, key the herd and the block) walked to over the block, the
    /// member's fixed offset (stream 0x8C3) beside it. Folded animals stand in the byre by the settlement; a yard animal's waypoint lies within its range of the settlement. Pure in its inputs.
    /// </summary>
    public (long X, long Y) Base(LiveBeast b, long sec, out BeastMode mode)
    {
        mode = b.Source == HerdSource.Road ? BeastMode.Hunt : Rhythm(b.Kind, sec, _season);
        long block = sec / WaypointBlockSec; int frac = (int)(sec % WaypointBlockSec);
        (long, long) Wp(long k)
        {
            long r = b.RangeM * 1000L;
            // a farm herd grazes a field out along its own bearing; the yard animals and the wild ones wander about their home
            long cx = b.HomeXMm, cy = b.HomeYMm;
            if (b.Source == HerdSource.Farm)
            {
                int ang = DetRng.Range(_seed, 0, b.Herd, RngStreams.WildWaypoint, 900, 0, 8); long ring = 160_000 + (b.Kind == BeastKind.Cattle ? 40_000 : 0);
                cx += Dir8X[ang] * ring / 1024; cy += Dir8Y[ang] * ring / 1024;
            }
            long ox = DetRng.Range(_seed, k, b.Herd, RngStreams.WildWaypoint, 0, -(int)r, (int)r + 1), oy = DetRng.Range(_seed, k, b.Herd, RngStreams.WildWaypoint, 1, -(int)r, (int)r + 1);
            return (cx + ox, cy + oy);
        }
        int mx = DetRng.Range(_seed, 0, b.Id, RngStreams.WildMemberOffset, 2, -6000, 6001), my = DetRng.Range(_seed, 0, b.Id, RngStreams.WildMemberOffset, 3, -6000, 6001);
        if (mode == BeastMode.Fold)
        {
            // the byre or the coop: a slot of the settlement's yard, a grid of three metres
            int slot = b.Member; long fx = b.HomeXMm + (slot % 6 - 3) * 3000L, fy = b.HomeYMm + 12_000 + (slot / 6) * 3000L + (b.Kind == BeastKind.Poultry ? 6_000 : b.Kind == BeastKind.Pig ? 3_000 : 0);
            return (fx, fy);
        }
        var (ax, ay) = Wp(block - 1); var (bx, by) = Wp(block);
        if (mode == BeastMode.Rest) { return (bx + mx, by + my); }
        long px = ax + (bx - ax) * frac / WaypointBlockSec, py = ay + (by - ay) * frac / WaypointBlockSec;
        return (px + mx, py + my);
    }
    private static readonly int[] Dir8X = [1024, 724, 0, -724, -1024, -724, 0, 724], Dir8Y = [0, 724, 1024, 724, 0, -724, -1024, -724];

    // ------------------------------------------------------------------ the live reactions

    /// <summary>A person the animals react to: the hero first, then others (continent millimetres); <paramref name="Sneaking"/> and <paramref name="Running"/> change how far an animal notices.</summary>
    public readonly record struct Watcher(EntityId Person, long XMm, long YMm, bool Sneaking, bool Running);

    /// <summary>
    /// Steps the live animals to <paramref name="nowSec"/> in whole game seconds (at most 120 per call; a longer gap snaps them to where their day puts them). The order is ascending animal id; the only
    /// random draws are the counter streams. <paramref name="awareM"/> is the distance a game animal notices a person at (<see cref="TravelState.AwarenessM"/>); <paramref name="hardWinter"/> turns the
    /// wolves from the prey to the people. A wolf close on a stalked person adds a <see cref="StalkThreat"/>; a wolf's kill adds a <see cref="PredationKill"/>.
    /// </summary>
    public void Step(long nowSec, Season season, IReadOnlyList<Watcher> watchers, int awareM, bool hardWinter, ulong seed)
    {
        _season = season; _seed = seed;
        if (_lastStep == long.MinValue || nowSec < _lastStep || nowSec - _lastStep > 120)
        {
            foreach (var b in _live.Values) if (b.Source != HerdSource.Road) { var (x, y) = Base(b, nowSec, out b.Mode); b.PrevX = b.X = x; b.PrevY = b.Y = y; }
            _lastStep = nowSec; _dirty = true; return;
        }
        for (long s = _lastStep + 1; s <= nowSec; s++) StepOne(s, watchers, awareM, hardWinter);
        if (nowSec != _lastStep) _dirty = true;
        _lastStep = nowSec;
    }

    private void StepOne(long sec, IReadOnlyList<Watcher> watchers, int awareM, bool hardWinter)
    {
        var all = _live.Values.ToList();      // ascending id (a sorted dictionary)
        var prey = all.Where(b => b.Source == HerdSource.Game && b.Mode != BeastMode.Flee).ToList();
        foreach (var b in all)
        {
            b.PrevX = b.X; b.PrevY = b.Y;
            var (bx, by) = Base(b, sec, out var rhythm);
            long tx = bx, ty = by; int speed = b.Kind == BeastKind.Bird ? FlyMmps : WalkMmps;
            var mode = rhythm;
            bool fighter = b.Kind is BeastKind.Wolf or BeastKind.Bear;
            if (b.Source == HerdSource.Road)
            {
                // a road animal closes on the hero (the first watcher), and stays at three metres once there: the road fight takes it from there
                if (watchers.Count > 0) { var w = watchers[0]; tx = w.XMm; ty = w.YMm; speed = HuntMmps; }
                mode = BeastMode.Hunt;
            }
            else if (b.Kind == BeastKind.Wolf) { (mode, tx, ty, speed) = WolfPlan(b, sec, rhythm, prey, watchers, hardWinter, tx, ty); }
            else if (b.Kind == BeastKind.Bear) { }
            else if (b.Kind is BeastKind.Deer or BeastKind.Boar)
            {
                // flight: a person within what the animal notices, or a wolf within 40 m, sends the animal away for 25 s; one running sets off those within 40 m of it
                bool scared = b.FleeUntil > sec;
                if (!scared) scared = Alarm(b, watchers, awareM, all);
                if (scared) { if (b.FleeUntil <= sec) b.FleeUntil = sec + FleeSec; mode = BeastMode.Flee; (tx, ty) = FleeTarget(b, watchers, all); speed = FleeMmps; }
            }
            else if (b.Kind is BeastKind.Sheep or BeastKind.Cattle or BeastKind.Pig or BeastKind.Poultry)
            {
                // a wolf in the fields scatters the flock
                if (b.FleeUntil > sec || all.Any(w => w.Kind == BeastKind.Wolf && w.Mode is BeastMode.Hunt or BeastMode.Stalk && Dist(b, w.X, w.Y) < 40_000))
                { if (b.FleeUntil <= sec) b.FleeUntil = sec + FleeSec; mode = BeastMode.Flee; (tx, ty) = FleeTarget(b, watchers, all); speed = FleeMmps; }
            }
            b.Mode = mode;
            _ = fighter;
            MoveToward(b, tx, ty, speed);
        }
        // kills last, so a pack's order of play is the ascending id
        foreach (var w in all.Where(w => w.Kind == BeastKind.Wolf && w.Mode == BeastMode.Hunt && w.Source == HerdSource.Pack)) Predate(w, sec, all);
    }

    private static long Dist(LiveBeast b, long x, long y) { long dx = b.X - x, dy = b.Y - y; return Isqrt(dx * dx + dy * dy); }

    private bool Alarm(LiveBeast b, IReadOnlyList<Watcher> watchers, int awareM, List<LiveBeast> all)
    {
        foreach (var w in watchers)
        {
            long reach = awareM * 1000L * (w.Sneaking ? 500 : w.Running ? 1500 : 1000) / 1000;
            long dx = b.X - w.XMm, dy = b.Y - w.YMm; if (dx * dx + dy * dy <= reach * reach) return true;
        }
        foreach (var o in all)
        {
            if (ReferenceEquals(o, b)) continue;
            long dx = b.X - o.X, dy = b.Y - o.Y;
            if (o.Kind == BeastKind.Wolf && o.Mode == BeastMode.Hunt && dx * dx + dy * dy <= 40_000L * 40_000L) return true;
            if (o.Herd == b.Herd && o.Mode == BeastMode.Flee && dx * dx + dy * dy <= 20_000L * 20_000L) return true;      // the herd goes together
        }
        return false;
    }

    private (long X, long Y) FleeTarget(LiveBeast b, IReadOnlyList<Watcher> watchers, List<LiveBeast> all)
    {
        long ax = 0, ay = 0;
        foreach (var w in watchers) { long dx = b.X - w.XMm, dy = b.Y - w.YMm; long d = Math.Max(1, Isqrt(dx * dx + dy * dy)); if (d < 90_000) { ax += dx * 1024 / d; ay += dy * 1024 / d; } }
        foreach (var o in all) if (o.Kind == BeastKind.Wolf && o.Mode == BeastMode.Hunt) { long dx = b.X - o.X, dy = b.Y - o.Y; long d = Math.Max(1, Isqrt(dx * dx + dy * dy)); if (d < 90_000) { ax += dx * 1024 / d; ay += dy * 1024 / d; } }
        if (ax == 0 && ay == 0) { ax = b.HeadX; ay = b.HeadY; }
        long n = Math.Max(1, Isqrt(ax * ax + ay * ay));
        return (b.X + ax * 40_000 / n, b.Y + ay * 40_000 / n);
    }

    private (BeastMode Mode, long X, long Y, int Speed) WolfPlan(LiveBeast w, long sec, BeastMode rhythm, List<LiveBeast> prey, IReadOnlyList<Watcher> watchers, bool hardWinter, long bx, long by)
    {
        // a hard winter: the pack leaves the deer for the nearest person within sight and keeps 25 to 45 m off, circling
        if (hardWinter && watchers.Count > 0)
        {
            Watcher? best = null; long bd = long.MaxValue;
            foreach (var p in watchers) { long dx = p.XMm - w.X, dy = p.YMm - w.Y, d = dx * dx + dy * dy; if (d < bd) { bd = d; best = p; } }
            if (best is { } v && bd <= (long)WolfSightM * 1000 * WolfSightM * 1000)
            {
                w.StalkingPerson = true; w.Target = v.Person.Value;
                long dx = w.X - v.XMm, dy = w.Y - v.YMm, d = Math.Max(1, Isqrt(dx * dx + dy * dy));
                long want = (StalkMinM + (w.Member * 7 % (StalkMaxM - StalkMinM + 1))) * 1000L;      // each wolf of the pack keeps its own distance
                // tangent: the circle's direction is the member's parity; closing in until the wanted distance, then round
                long tx = -dy * 1024 / d, ty = dx * 1024 / d; if ((w.Member & 1) == 1) { tx = -tx; ty = -ty; }
                long radial = d > want ? -1 : 1;
                long px = v.XMm + dx * want / d + tx * 8000 / 1024 * 1 + 0 * radial, py = v.YMm + dy * want / d + ty * 8000 / 1024;
                if (d <= want + 6000 && !_threatMade.Contains(w.Id) && ChaseBlock(w, sec)) { _threats.Add(new StalkThreat(w.Id, v.Person, v.XMm, v.YMm, w.Kit)); _threatMade.Add(w.Id); }
                return (BeastMode.Stalk, px, py, StalkMmps);
            }
        }
        w.StalkingPerson = false; _threatMade.Remove(w.Id);
        if (rhythm == BeastMode.Rest && w.Mode != BeastMode.Hunt) return (BeastMode.Rest, bx, by, WalkMmps);
        // the nearest prey animal within sight: a hunt, at the dawn, the dusk and the night (the pack lies up through the day)
        if (rhythm == BeastMode.Graze && sec - w.LastKillSec > PredationCooldownSec)
        {
            if (w.Target != 0 && !w.StalkingPerson && _live.TryGetValue(w.Target, out var chased) && chased.StockBacked) return (BeastMode.Hunt, chased.X, chased.Y, HuntMmps);      // the chase holds on the one animal, running or not
            LiveBeast? tgt = null; long bd = long.MaxValue;
            foreach (var p in prey) { long dx = p.X - w.X, dy = p.Y - w.Y, d = dx * dx + dy * dy; if (d < bd) { bd = d; tgt = p; } }
            if (tgt != null && bd <= (long)WolfSightM * 1000 * WolfSightM * 1000) { w.Target = tgt.Id; return (BeastMode.Hunt, tgt.X, tgt.Y, HuntMmps); }
        }
        w.Target = 0; return (BeastMode.Graze, bx, by, WalkMmps);
    }
    private readonly HashSet<ulong> _threatMade = [];
    private static bool ChaseBlock(LiveBeast w, long sec) => sec - w.LastKillSec > 60;

    private void Predate(LiveBeast w, long sec, List<LiveBeast> all)
    {
        if (w.Target == 0 || !_live.TryGetValue(w.Target, out var p) || !p.StockBacked) return;
        long dx = p.X - w.X, dy = p.Y - w.Y; if (dx * dx + dy * dy > (long)WolfKillM * 1000 * WolfKillM * 1000) return;
        // a close wolf takes the beast down on a draw of one in five a second (the six-hour cooldown keeps the pack to one kill)
        if (DetRng.Range(_seed, sec / 6, w.Herd, RngStreams.WildPredation, (uint)(w.Member + 1), 0, 5) != 0) return;
        var sp = _db.All<GameSpeciesDef>().FirstOrDefault(d => d.Id == p.Species); if (sp == null) return;
        _kills.Add(new PredationKill(p.RegionId, p.Cell, sp.MassKg * WildlifeRecordsDerive.MicroPerKg, w.Herd, sec));
        foreach (var o in all.Where(o => o.Herd == w.Herd)) o.LastKillSec = sec;
        RemoveAndClose(p); w.Target = 0;
    }

    /// <summary>An animal leaves the herd (shot or taken by wolves): the highest member takes its slot, so the herd's members stay 0..heads-1 as the book will read them, and the vacated top id is not re-promoted until the book has counted the head off.</summary>
    private void RemoveAndClose(LiveBeast b)
    {
        _live.Remove(b.Id); Demotions++;
        var top = _live.Values.Where(o => o.Herd == b.Herd).OrderByDescending(o => o.Member).FirstOrDefault();
        ulong vacated = WildlifeRecordsDerive.AnimalId(b.Herd, top != null && top.Member > b.Member ? top.Member : b.Member);
        if (top != null && top.Member > b.Member) { _live.Remove(top.Id); top.Member = b.Member; top.Id = b.Id; _live[top.Id] = top; }
        _taken.Add(vacated); _dirty = true;
    }

    private static void MoveToward(LiveBeast b, long tx, long ty, int mmps)
    {
        long dx = tx - b.X, dy = ty - b.Y; long d = Isqrt(dx * dx + dy * dy);
        if (d <= 0) return;
        long step = Math.Min(d, mmps);
        if (b.Source == HerdSource.Road && d <= 3000) return;                       // three metres off the hero: the fight takes over
        b.X += dx * step / d; b.Y += dy * step / d;
        if (step >= 100) { b.HeadX = (int)(dx * 1024 / d); b.HeadY = (int)(dy * 1024 / d); }
    }

    // ------------------------------------------------------------------ the books take the news

    /// <summary>The wolves' kills since the last call (cleared).</summary>
    public IReadOnlyList<PredationKill> TakeKills() { var r = _kills.ToArray(); _kills.Clear(); return r; }
    /// <summary>The persons a wolf has closed on since the last call (cleared; one per wolf until it loses the scent).</summary>
    public IReadOnlyList<StalkThreat> TakeThreats() { var r = _threats.ToArray(); _threats.Clear(); return r; }

    /// <summary>Takes a wolf kill's mass off the game stock of its cell; the herd then reads one head fewer. Returns the micro-animals taken.</summary>
    public static long ApplyPredation(ResourceLayer layer, PredationKill k, int day) => k.Cell < 0 ? 0 : WildlifeRecordsDerive.TakeFromCell(layer, k.Cell % WildlifeRecordsDerive.CellsPerRow, k.Cell / WildlifeRecordsDerive.CellsPerRow, k.Micro, day);

    // ------------------------------------------------------------------ the hero hunts

    /// <summary>A stalkable animal's track: how far and which way (a unit vector x1024), nearest first, within <paramref name="withinM"/>. Only the animals of the game stock are game.</summary>
    public IReadOnlyList<(ulong Id, string Species, int DistM, int DirX, int DirY, BeastMode Mode)> Tracks(long xMm, long yMm, int withinM)
    {
        var res = new List<(ulong, string, int, int, int, BeastMode)>();
        foreach (var b in _live.Values)
        {
            if (!b.StockBacked) continue;
            long dx = b.X - xMm, dy = b.Y - yMm; long d = Isqrt(dx * dx + dy * dy); if (d > withinM * 1000L) continue;
            res.Add((b.Id, b.Species, (int)(d / 1000), (int)(dx * 1024 / Math.Max(1, d)), (int)(dy * 1024 / Math.Max(1, d)), b.Mode));
        }
        return [.. res.OrderBy(r => r.Item3).ThenBy(r => r.Item1)];
    }

    /// <summary>
    /// The hunter's shot at a stalked animal. It must be game (the stock's), within 18 m with a bow or spear in hand (3 m bare) and not already running; then one draw (stream 0x8C4, key the
    /// animal and the game minute) against the same chance the day-to-day hunt has (<c>HuntBasePm + HuntPerSkillPm x skill</c>, plus the armed bonus, at most <c>HuntMaxPm</c>); a hit is
    /// <see cref="TravelState.Kill"/>, which takes the carcass's mass off the tile stock (the book stays one), and the animal leaves the bubble; a miss sends the herd off.
    /// </summary>
    public (TakeResult Result, Carcass? Carcass) Take(ulong id, TravelState t, ResourceLayer layer, long heroXMm, long heroYMm, int skill, bool armed, long nowSec)
    {
        if (!_live.TryGetValue(id, out var b) || !b.StockBacked) return (TakeResult.NotGame, null);
        if (b.Mode == BeastMode.Flee) return (TakeResult.Fled, null);
        long dx = b.X - heroXMm, dy = b.Y - heroYMm; long d = Isqrt(dx * dx + dy * dy);
        if (d > (armed ? TakeBowM : TakeMeleeM) * 1000L) return (TakeResult.TooFar, null);
        var cfg = t.Cfg; int p = Math.Min(cfg.HuntMaxPm, cfg.HuntBasePm + cfg.HuntPerSkillPm * skill + (armed ? cfg.HuntArmedPm : 0));
        if (DetRng.Range(t.Seed, nowSec / 60, b.Id, RngStreams.WildShot, 0, 0, 1000) >= p)
        {
            foreach (var o in _live.Values.Where(o => o.Herd == b.Herd)) o.FleeUntil = nowSec + FleeSec;      // the herd goes
            return (TakeResult.Missed, null);
        }
        var sp = t.Species(b.Species); if (sp == null) return (TakeResult.NotGame, null);
        var car = t.Kill(layer, b.Tile, sp, nowSec, b.X, b.Y);
        if (car == null) return (TakeResult.NoStock, null);
        // the killed slot goes to the highest member, so the herd's remaining members are 0..heads-1 as the book will now read them
        RemoveAndClose(b);
        return (TakeResult.Taken, car);
    }

    // ------------------------------------------------------------------ the view

    private LiveAnimal[] _snapshot = [];
    /// <summary>What to draw, ascending id; rebuilt when something moved.</summary>
    public IReadOnlyList<LiveAnimal> Animals
    {
        get
        {
            if (_dirty) { _snapshot = [.. _live.Values.Select(b => new LiveAnimal(b.Id, b.Kind, b.Species, b.X, b.Y, b.PrevX, b.PrevY, b.HeadX, b.HeadY, b.Mode, b.Source))]; _dirty = false; }
            return _snapshot;
        }
    }
}
