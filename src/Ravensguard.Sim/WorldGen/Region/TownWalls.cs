using Ravensguard.Sim.Building;
using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.WorldGen.Region;

/// <summary>The side of a wall circuit (the order the harbour placer uses).</summary>
public enum WallSide : byte { N, E, S, W }

/// <summary>A gate: the side and the position along it (x for a north or south side, y for an east or west one), in region metres.</summary>
public readonly record struct TownGate(WallSide Side, int A);

/// <summary>A suburb house plot outside the circuit (a 6 x 5 m hut, its door to the road): the top-left and the side of the road it faces (0 north, 1 east, 2 south, 3 west).</summary>
public readonly record struct SuburbPlot(int X, int Y, int Facing);

/// <summary>
/// P8-TW-1 (town walls 3): one town's generated circuit. The base line is the rectangle (X0, Y0) to (X1, Y1), inclusive, in region metres; everything else (the units, their cells and their state) is a pure function of this record
/// and the region seed (<see cref="TownWallUnits"/>). <see cref="Tier"/> is the tier it is generated at (1 to 4); <see cref="Inner"/> keeps the old palisade circuit under a newer stone one; <see cref="BlowEvent"/> is the chronicle id (0 none) of the
/// sack that damaged it, <see cref="BlowYearsAgo"/> how long ago.
/// </summary>
public sealed record PlacedTownWall(int Index, int Settlement, int X0, int Y0, int X1, int Y1, int Tier, bool Inner, int AgeYears, ulong BlowEvent, int BlowYearsAgo, IReadOnlyList<TownGate> Gates, IReadOnlyList<SuburbPlot> Suburbs)
{
    public int Width => X1 - X0 + 1;
    public int Height => Y1 - Y0 + 1;

    /// <summary>The metre cell of a side's position <paramref name="a"/> at distance <paramref name="d"/> outward of the base line (d below 0 is inboard).</summary>
    public (int X, int Y) Cell(WallSide s, int a, int d) => s switch { WallSide.N => (a, Y0 - d), WallSide.S => (a, Y1 + d), WallSide.W => (X0 - d, a), _ => (X1 + d, a) };

    /// <summary>The side's own span along the base line (x for N and S, y for E and W).</summary>
    public (int Lo, int Hi) Span(WallSide s) => s is WallSide.N or WallSide.S ? (X0, X1) : (Y0, Y1);

    /// <summary>The ring's outer box in region metres (ditch and barbicans included).</summary>
    public (int X0, int Y0, int X1, int Y1) Box => (X0 - 17, Y0 - 17, X1 + 17, Y1 + 17);
}

public enum UnitKind : byte { Ditch, PalisadeRun, PalisadeGate, TimberTower, Gatehouse, StoneRun, StoneTower, StoneGate, Barbican }

/// <summary>
/// One piece of a circuit, in the side's own frame: positions <c>A0..A1</c> along the side and distances <c>D0..D1</c> outward of the base line. <see cref="Ring"/> is the tier layer it belongs to (0 ditch and palisade, 1 timber towers and
/// gatehouses, 2 stone curtain, towers and gates, 3 barbicans), so a unit is placed when its tier is built. <see cref="Index"/> is the unit's place in <see cref="TownWallUnits.All"/>.
/// </summary>
public sealed record WallUnit(int Index, UnitKind Kind, int Ring, WallSide Side, int A0, int A1, int D0, int D1, bool Corner = false)
{
    /// <summary>The unit's centre along the side (a gate's position).</summary>
    public int Mid => (A0 + A1) / 2;
}

/// <summary>The state of a generated unit: standing, breached (the middle five cells down) or ruined (rubble).</summary>
public enum UnitState : byte { Intact, Breached, Ruined }

public static class TownWallUnits
{
    public const int RunMax = 20, GateHalf = 4, TowerHalf = 3, StoneSpacing = 45, TimberSpacing = 40, GateClear = 14;

    /// <summary>Every unit of the circuit, all four rings, in (ring, side, position) order. Pure of the record.</summary>
    public static IReadOnlyList<WallUnit> All(PlacedTownWall w)
    {
        var list = new List<WallUnit>();
        void Add(UnitKind k, int ring, WallSide s, int a0, int a1, int d0, int d1, bool corner = false) => list.Add(new WallUnit(list.Count, k, ring, s, a0, a1, d0, d1, corner));
        var sides = new[] { WallSide.N, WallSide.E, WallSide.S, WallSide.W };
        var gates = w.Gates;
        List<int> GatesOf(WallSide s) => gates.Where(g => g.Side == s).Select(g => g.A).OrderBy(a => a).ToList();

        // ring 0: the palisade (corners are the north and south sides'), its gates, and the ditch with a causeway at each gate
        foreach (var s in sides)
        {
            var (lo, hi) = w.Span(s); if (s is WallSide.E or WallSide.W) { lo++; hi--; }
            var gs = GatesOf(s);
            var holes = gs.Select(a => (a - 1, a + 1)).ToList();
            foreach (var (a0, a1) in Complement(lo, hi, holes)) foreach (var (c0, c1) in Chunk(a0, a1)) Add(UnitKind.PalisadeRun, 0, s, c0, c1, 0, 0);
            foreach (int a in gs) Add(UnitKind.PalisadeGate, 0, s, a - 1, a + 1, 0, 0);
        }
        foreach (var s in sides)
        {
            var (lo, hi) = w.Span(s); int ext = s is WallSide.N or WallSide.S ? 11 : 9;                 // the north and south ditches own the corners
            var holes = GatesOf(s).Select(a => (a - 6, a + 6)).ToList();
            foreach (var (a0, a1) in Complement(lo - ext, hi + ext, holes)) Add(UnitKind.Ditch, 0, s, a0, a1, 10, 11);
        }
        // ring 1: timber towers inboard (the corners on the north and south sides) and the stone gatehouses
        foreach (var s in sides)
        {
            var (lo, hi) = w.Span(s);
            var gs = GatesOf(s);
            var spots = new List<int>();
            if (s is WallSide.N or WallSide.S) { spots.Add(lo + 3); spots.Add(hi - 3); }
            int from = lo + 12, to = hi - 12, n = Math.Max(0, (to - from) / TimberSpacing);
            for (int i = 1; i <= n; i++) spots.Add(from + (to - from) * i / (n + 1));
            foreach (int t in spots.OrderBy(t => t))
                if (!gs.Any(a => Math.Abs(a - t) < 10)) Add(UnitKind.TimberTower, 1, s, t - 2, t + 2, -6, -2, corner: t == lo + 3 || t == hi - 3);
            foreach (int a in gs) Add(UnitKind.Gatehouse, 1, s, a - GateHalf, a + GateHalf, -4, -1);
        }
        // ring 2: the stone curtain between four corner towers, intermediate towers and the gates
        foreach (var s in sides)
        {
            var (lo, hi) = w.Span(s);
            var gs = GatesOf(s);
            if (s is WallSide.N or WallSide.S) { Add(UnitKind.StoneTower, 2, s, lo - 7, lo - 1, 1, 7, corner: true); Add(UnitKind.StoneTower, 2, s, hi + 1, hi + 7, 1, 7, corner: true); }
            int k = (hi - lo) / StoneSpacing; var towers = new List<int>();
            for (int i = 1; i <= k; i++) { int t = lo + (hi - lo) * i / (k + 1); if (!gs.Any(a => Math.Abs(a - t) < 9)) towers.Add(t); }
            foreach (int t in towers) Add(UnitKind.StoneTower, 2, s, t - TowerHalf, t + TowerHalf, 1, 7);
            foreach (int a in gs) Add(UnitKind.StoneGate, 2, s, a - GateHalf, a + GateHalf, 1, 6);
            var holes = towers.Select(t => (t - TowerHalf, t + TowerHalf)).Concat(gs.Select(a => (a - GateHalf, a + GateHalf))).ToList();
            foreach (var (a0, a1) in Complement(lo, hi, holes)) foreach (var (c0, c1) in Chunk(a0, a1)) Add(UnitKind.StoneRun, 2, s, c0, c1, 1, 4);
        }
        // ring 3: a barbican before each gate
        foreach (var s in sides) foreach (int a in GatesOf(s)) Add(UnitKind.Barbican, 3, s, a - 5, a + 5, 8, 16);
        return list;
    }

    /// <summary>The units a circuit has when generated: ring 0 always (unless a stone circuit replaced it), ring 1 with the palisade from tier 2, rings 2 and 3 by tier.</summary>
    public static IEnumerable<WallUnit> Generated(PlacedTownWall w)
    {
        bool palisade = w.Tier <= 2 || w.Inner;
        foreach (var u in All(w))
        {
            bool has = u.Ring switch
            {
                0 => u.Kind == UnitKind.Ditch || palisade,
                1 => w.Tier >= 2 && palisade,
                2 => w.Tier >= 3,
                _ => w.Tier >= 4,
            };
            if (has) yield return u;
        }
    }

    /// <summary>The units a lord builds to take the circuit up to <paramref name="tier"/> (2 to 4): that tier's ring.</summary>
    public static IEnumerable<WallUnit> RingOf(PlacedTownWall w, int tier) => All(w).Where(u => u.Ring == tier - 1);

    /// <summary>The state of a generated unit. A town never sacked has intact walls; otherwise the unit draws from the chronicle's blow: ruined with chance <c>max(10, 70 - yearsSince)</c> per cent, a third of the runs among those only breached.</summary>
    public static UnitState StateOf(PlacedTownWall w, ulong seed, WallUnit u)
    {
        if (w.BlowEvent == 0 || u.Kind == UnitKind.Ditch) return UnitState.Intact;
        int chance = Math.Max(10, 70 - w.BlowYearsAgo);
        uint stream = w.Index >= PlacedCastle.IndexBase ? RngStreams.CastleState : RngStreams.TownWallState;      // a castle's curtain draws on its own stream (P8-LV-4)
        int roll = DetRng.Range(seed, w.Settlement, (ulong)u.Index, stream, 0, 0, 100);
        if (roll >= chance) return UnitState.Intact;
        bool run = u.Kind is UnitKind.PalisadeRun or UnitKind.StoneRun;
        return run && DetRng.Range(seed, w.Settlement, (ulong)u.Index, stream, 1, 0, 3) == 0 ? UnitState.Breached : UnitState.Ruined;
    }

    private static IEnumerable<(int, int)> Chunk(int a0, int a1)
    {
        int len = a1 - a0 + 1; if (len <= 0) yield break;
        int n = (len + RunMax - 1) / RunMax;
        for (int i = 0; i < n; i++) yield return (a0 + len * i / n, a0 + len * (i + 1) / n - 1);
    }

    /// <summary>The stretches of [lo, hi] outside the holes.</summary>
    private static IEnumerable<(int, int)> Complement(int lo, int hi, List<(int, int)> holes)
    {
        int at = lo;
        foreach (var (h0, h1) in holes.OrderBy(h => h.Item1))
        {
            if (h0 > at) yield return (at, Math.Min(hi, h0 - 1));
            at = Math.Max(at, h1 + 1);
        }
        if (at <= hi) yield return (at, hi);
    }

    /// <summary>The metre bounding box of a unit: (x, y, width, height).</summary>
    public static (int X, int Y, int W, int H) BoxOf(PlacedTownWall w, WallUnit u)
    {
        var (xa, ya) = w.Cell(u.Side, u.A0, u.D0); var (xb, yb) = w.Cell(u.Side, u.A1, u.D1);
        int x = Math.Min(xa, xb), y = Math.Min(ya, yb);
        return (x, y, Math.Abs(xb - xa) + 1, Math.Abs(yb - ya) + 1);
    }

    /// <summary>Whether the cell is a stone curtain cell of the circuit (its run along a side, between the corner towers): the towers leave their walk open toward it.</summary>
    public static bool IsCurtainCell(PlacedTownWall w, int x, int y)
        => (x >= w.X0 && x <= w.X1 && ((y >= w.Y0 - 4 && y <= w.Y0 - 2) || (y >= w.Y1 + 2 && y <= w.Y1 + 4)))
        || (y >= w.Y0 && y <= w.Y1 && ((x >= w.X0 - 4 && x <= w.X0 - 2) || (x >= w.X1 + 2 && x <= w.X1 + 4)));
}
