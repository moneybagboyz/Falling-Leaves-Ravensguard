using Ravensguard.Sim.Core;
using Ravensguard.Sim.WorldGen.History;

namespace Ravensguard.Sim.WorldGen.Region;

/// <summary>
/// P8-TW-1 (town walls 4): the generated circuits of a region, made at the end of <see cref="RegionBuilder.Build"/> (it reads the world's history) and only when <see cref="RegionSettings.TownWalls"/> is 1; a world made before it keeps
/// no circuit and its bytes. Integer arithmetic only. Nothing here enters <see cref="Region.ComputeHash"/>; the placed list has its own hash.
/// </summary>
public static class TownWallPlacer
{
    /// <summary>The margin between the built-up area and the wall line, in metres: 20 to 40, in 4 m steps.</summary>
    public const int MarginMin = 20, MarginMax = 40, MarginStep = 4, MinSide = 60;

    public static IReadOnlyList<PlacedTownWall> Place(Region region, WorldHistory history)
    {
        var list = new List<PlacedTownWall>();
        if (region.TownWallVersion < 1) { region.TownWalls = list; return list; }
        // the last sack of each history settlement (the chronicle's own entry), for the walls' history
        var sacks = new Dictionary<ulong, (ulong Event, int Year)>();
        foreach (var e in history.Chronicle.All)
            if (e.TypeId == "settlement_sacked" && e.Subjects.Count > 2) sacks[e.Subjects[2].Value] = (e.Id.Value, e.When.Year);
        var byId = new Dictionary<ulong, (Settlement S, int Index)>();
        for (int i = 0; i < history.Settlements.Count; i++) byId[history.Settlements[i].Id.Value] = (history.Settlements[i], i);
        for (int si = 0; si < region.Settlements.Count; si++)
        {
            var st = region.Settlements[si];
            if (st.Class != SettlementClass.Town) continue;
            var w = One(region, history, si, byId, sacks, list.Count);
            if (w != null) list.Add(w);
        }
        region.TownWalls = list;
        return list;
    }

    private static PlacedTownWall? One(Region r, WorldHistory h, int si, Dictionary<ulong, (Settlement S, int Index)> byId, Dictionary<ulong, (ulong Event, int Year)> sacks, int index)
    {
        var st = r.Settlements[si];
        // the built-up area: every lot and the square
        int minX = st.CenterX - 40, maxX = st.CenterX + 40, minY = st.CenterY - 40, maxY = st.CenterY + 40;
        foreach (var lot in st.Plan.Lots) { minX = Math.Min(minX, lot.Rect.X); minY = Math.Min(minY, lot.Rect.Y); maxX = Math.Max(maxX, lot.Rect.Right); maxY = Math.Max(maxY, lot.Rect.Bottom); }
        var sq = st.Plan.Square; if (sq.W > 0) { minX = Math.Min(minX, sq.X); minY = Math.Min(minY, sq.Y); maxX = Math.Max(maxX, sq.Right); maxY = Math.Max(maxY, sq.Bottom); }
        if (maxX - minX < MinSide) { int c = (minX + maxX) / 2; minX = c - MinSide / 2; maxX = c + MinSide / 2; }
        if (maxY - minY < MinSide) { int c = (minY + maxY) / 2; minY = c - MinSide / 2; maxY = c + MinSide / 2; }
        // each side's margin: the candidate with the highest ground (ridges kept), badly drained ground and water penalised, ties to the smallest
        int mN = Margin(r, minX, maxX, minY, true, true), mS = Margin(r, minX, maxX, maxY, true, false), mW = Margin(r, minY, maxY, minX, false, true), mE = Margin(r, minY, maxY, maxX, false, false);
        const int Edge = 18;
        int x0 = Math.Max(Edge, minX - mW), x1 = Math.Min(Region.Meters - 1 - Edge, maxX + mE - 1), y0 = Math.Max(Edge, minY - mN), y1 = Math.Min(Region.Meters - 1 - Edge, maxY + mS - 1);
        if (x1 - x0 < MinSide || y1 - y0 < MinSide) return null;

        // the history
        int ticksPerYear = 4, years = h.Years;
        int age = 0, blowAgo = 0; ulong blow = 0; bool capital = false;
        if (st.HistoryId.Value != 0 && byId.TryGetValue(st.HistoryId.Value, out var hs))
        {
            age = Math.Max(0, years - hs.S.FoundedTick / ticksPerYear);
            if (hs.S.Realm >= 0 && hs.S.Realm < h.Realms.Count && h.Realms[hs.S.Realm] is { Alive: true } rl && rl.Capital == hs.Index) capital = true;
            if (sacks.TryGetValue(st.HistoryId.Value, out var sk)) { blow = sk.Event; blowAgo = Math.Max(0, years - sk.Year); }
        }
        else age = 60;
        int pop = st.TargetPop;
        int tier = pop < 800 ? 1 : pop < 1500 ? 2 : pop < 3000 ? 3 : 4;
        if (capital) tier++;
        if (age < 40) tier = 1;
        tier = Math.Clamp(tier, 1, 4);
        bool inner = tier >= 3 && age >= 100;

        var gates = Gates(r, st, si, x0, y0, x1, y1);
        var suburbs = Suburbs(r, st, gates, x0, y0, x1, y1);
        return new PlacedTownWall(index, si, x0, y0, x1, y1, tier, inner, age, blow, blowAgo, gates, suburbs);
    }

    /// <summary>The margin of one side: the base line at <paramref name="line"/> minus (north, west) or plus (south, east) the margin; scores the ground along the span.</summary>
    private static int Margin(Region r, int lo, int hi, int line, bool alongX, bool before)
    {
        int best = MarginMin; long bestScore = long.MinValue;
        for (int m = MarginMin; m <= MarginMax; m += MarginStep)
        {
            int at = before ? line - m : line + m; long score = 0;
            for (int a = lo; a <= hi; a += 8)
            {
                int tx = (alongX ? a : at) / Region.TileM, ty = (alongX ? at : a) / Region.TileM;
                if ((uint)tx >= Region.Size || (uint)ty >= Region.Size) { score -= 1_000_000; continue; }
                int t = ty * Region.Size + tx;
                score += r.HeightCm[t];
                if (r.Drainage[t] < 30) score -= 500;
                if ((r.Water[t] & (WaterFlags.Sea | WaterFlags.Lake)) != 0) score -= 100_000;
            }
            if (score > bestScore) { bestScore = score; best = m; }
        }
        return best;
    }

    private static List<TownGate> Gates(Region r, RegionSettlement st, int si, int x0, int y0, int x1, int y1)
    {
        var found = new List<(int Class, int Edge, TownGate G)>();
        foreach (var e in r.RoadEdges)
        {
            bool a = e.A >= 0 && e.A < r.RoadNodes.Count && r.RoadNodes[e.A].Settlement == si, b = e.B >= 0 && e.B < r.RoadNodes.Count && r.RoadNodes[e.B].Settlement == si;
            if (!a && !b) continue;
            var pts = e.Points; if (pts.Length < 2) continue;
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                int ia = a ? i : pts.Length - 1 - i, ib = a ? i + 1 : pts.Length - 2 - i;
                var p = pts[ia]; var q = pts[ib];
                bool pin = p.X >= x0 && p.X <= x1 && p.Y >= y0 && p.Y <= y1, qin = q.X >= x0 && q.X <= x1 && q.Y >= y0 && q.Y <= y1;
                if (!pin || qin) continue;
                var g = Exit(p, q, x0, y0, x1, y1);
                if (g != null) found.Add(((int)e.Class, e.Id, g.Value));
                break;
            }
        }
        var gates = new List<TownGate>();
        foreach (var (_, _, g) in found.OrderByDescending(f => f.Class).ThenBy(f => f.Edge))
        {
            var (lo, hi) = Span(g.Side, x0, y0, x1, y1);
            int pos = Math.Clamp(g.A, lo + TownWallUnits.GateClear, hi - TownWallUnits.GateClear);
            if (gates.Any(o => o.Side == g.Side && Math.Abs(o.A - pos) < 24)) continue;
            gates.Add(new TownGate(g.Side, pos));
            if (gates.Count == 4) break;
        }
        // at least two: the main street's ends
        int cx = Math.Clamp(st.CenterX, x0 + TownWallUnits.GateClear, x1 - TownWallUnits.GateClear), cy = Math.Clamp(st.CenterY, y0 + TownWallUnits.GateClear, y1 - TownWallUnits.GateClear);
        var extra = st.Plan.Horizontal ? new[] { new TownGate(WallSide.W, cy), new TownGate(WallSide.E, cy) } : new[] { new TownGate(WallSide.N, cx), new TownGate(WallSide.S, cx) };
        foreach (var g in extra) if (gates.Count < 2 && !gates.Any(o => o.Side == g.Side)) gates.Add(g);
        if (gates.Count < 2) foreach (var g in extra) if (!gates.Contains(g) && gates.Count < 2) gates.Add(g);
        return [.. gates.OrderBy(g => g.Side).ThenBy(g => g.A)];
    }

    private static (int Lo, int Hi) Span(WallSide s, int x0, int y0, int x1, int y1) => s is WallSide.N or WallSide.S ? (x0, x1) : (y0, y1);

    /// <summary>Where a segment leaving the rectangle crosses its boundary: the side and the position along it (integer; the first line it reaches, ties north, east, south, west).</summary>
    private static TownGate? Exit(PointM p, PointM q, int x0, int y0, int x1, int y1)
    {
        long bestT = long.MaxValue; TownGate? best = null;
        void Try(WallSide s, long line, long p0, long q0, long p1, long q1, int lo, int hi)
        {
            if (q0 == p0) return;
            bool leaves = s is WallSide.N or WallSide.W ? q0 < line && p0 >= line : q0 > line && p0 <= line;
            if (!leaves) return;
            long t = (line - p0) * 1000 / (q0 - p0); long pos = p1 + (q1 - p1) * (line - p0) / (q0 - p0);
            if (pos < lo || pos > hi || t >= bestT) return;
            bestT = t; best = new TownGate(s, (int)pos);
        }
        Try(WallSide.N, y0, p.Y, q.Y, p.X, q.X, x0, x1); Try(WallSide.E, x1, p.X, q.X, p.Y, q.Y, y0, y1);
        Try(WallSide.S, y1, p.Y, q.Y, p.X, q.X, x0, x1); Try(WallSide.W, x0, p.X, q.X, p.Y, q.Y, y0, y1);
        return best;
    }

    /// <summary>Suburb plots: cottages along the road past each gate, 24 to 80 m out (beyond the barbican), alternating sides of the road, the count by the town's size.</summary>
    private static List<SuburbPlot> Suburbs(Region r, RegionSettlement st, List<TownGate> gates, int x0, int y0, int x1, int y1)
    {
        var plots = new List<SuburbPlot>();
        int per = Math.Clamp(st.TargetPop / 600, 1, 5);
        var w = new PlacedTownWall(0, 0, x0, y0, x1, y1, 1, false, 0, 0, 0, [], []);
        foreach (var g in gates)
            for (int k = 0; k < per * 2; k++)
            {
                int d = 24 + (k / 2) * 14, side = k % 2 == 0 ? -1 : 1;
                int a = g.A + side * 9;
                var (cx, cy) = w.Cell(g.Side, a, d);
                int facing = g.Side switch { WallSide.N or WallSide.S => side < 0 ? 1 : 3, _ => side < 0 ? 2 : 0 };       // the door looks at the road
                int px = cx - 3, py = cy - 2;
                if (px < 4 || py < 4 || px + 6 >= Region.Meters - 4 || py + 5 >= Region.Meters - 4) continue;
                int t = (cy / Region.TileM) * Region.Size + cx / Region.TileM;
                if ((r.Water[t] & (WaterFlags.Sea | WaterFlags.Lake | WaterFlags.River)) != 0 || r.Built[t] != 0) continue;
                plots.Add(new SuburbPlot(px, py, facing));
            }
        return plots;
    }

    /// <summary>SHA-256 over the placed circuits (null counts as none): the <c>townwalls</c> golden line and the save check.</summary>
    public static string ComputeHash(IReadOnlyList<PlacedTownWall>? list)
    {
        using var hh = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var b8 = new byte[8];
        void L(long v) { System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(b8, v); hh.AppendData(b8); }
        L(list?.Count ?? 0);
        foreach (var p in list ?? [])
        {
            L(p.Index); L(p.Settlement); L(p.X0); L(p.Y0); L(p.X1); L(p.Y1); L(p.Tier); L(p.Inner ? 1 : 0); L(p.AgeYears); L((long)p.BlowEvent); L(p.BlowYearsAgo);
            L(p.Gates.Count); foreach (var g in p.Gates) { L((long)g.Side); L(g.A); }
            L(p.Suburbs.Count); foreach (var s in p.Suburbs) { L(s.X); L(s.Y); L(s.Facing); }
        }
        return Convert.ToHexString(hh.GetHashAndReset());
    }
}
