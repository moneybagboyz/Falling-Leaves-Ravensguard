using Ravensguard.Sim.Core;
using Ravensguard.Sim.WorldGen.History;

namespace Ravensguard.Sim.WorldGen.Region;

/// <summary>
/// P8-LV-4 (castles 4): the castles of a region, made at the end of <see cref="RegionBuilder.Build"/> after the town walls and only when <see cref="RegionSettings.Castles"/> is 1; a world made before keeps none and its bytes. Integer arithmetic only,
/// fiefs in index order, draws on streams 0x8B2 (the bailey's length and a tied gate side). Nothing here enters <see cref="Region.ComputeHash"/>; the placed list has its own hash (<see cref="ComputeHash"/>).
/// <para>A seat is great when its fief holds <see cref="GreatFiefPop"/> people or more or the seat is a realm's capital (at most <see cref="MaxPerRegion"/> a region, the larger fiefs first); a castle is tier 4 (a barbican) from <see cref="GreatestFiefPop"/> or
/// a capital, else tier 3. The site is open ground near the seat on a 4 x 4 tile window: see <see cref="Site"/>.</para>
/// </summary>
public static class CastlePlacer
{
    public const int GreatFiefPop = 600, GreatestFiefPop = 1200, MaxPerRegion = 2;
    public const int Depth = 64, LengthMin = 80, LengthStep = 8, LengthSteps = 3, Edge = 20, Reach = 400, Step = 48, Border = 17;

    public static IReadOnlyList<PlacedCastle> Place(Region region, WorldHistory history)
    {
        var list = new List<PlacedCastle>();
        if (region.CastleVersion < 1) { region.Castles = list; return list; }
        var sacks = new Dictionary<ulong, (ulong Event, int Year)>();
        foreach (var e in history.Chronicle.All)
            if (e.TypeId == "settlement_sacked" && e.Subjects.Count > 2) sacks[e.Subjects[2].Value] = (e.Id.Value, e.When.Year);
        var byId = new Dictionary<ulong, (Settlement S, int Index)>();
        for (int i = 0; i < history.Settlements.Count; i++) byId[history.Settlements[i].Id.Value] = (history.Settlements[i], i);

        // the great seats: capitals first, then the larger fiefs (ties by fief index)
        var seats = new List<(int Fief, int Seat, bool Capital, int Pop)>();
        for (int fi = 0; fi < region.Fiefs.Count; fi++)
        {
            var f = region.Fiefs[fi]; if (f.SeatSettlement < 0 || f.SeatSettlement >= region.Settlements.Count) continue;
            var st = region.Settlements[f.SeatSettlement];
            bool capital = st.HistoryId.Value != 0 && byId.TryGetValue(st.HistoryId.Value, out var hs) && hs.S.Realm >= 0 && hs.S.Realm < history.Realms.Count
                           && history.Realms[hs.S.Realm] is { Alive: true } rl && rl.Capital == hs.Index;
            if (capital || f.Pop >= GreatFiefPop) seats.Add((fi, f.SeatSettlement, capital, f.Pop));
        }
        seats.Sort((a, b) => a.Capital != b.Capital ? (a.Capital ? -1 : 1) : a.Pop != b.Pop ? b.Pop.CompareTo(a.Pop) : a.Fief.CompareTo(b.Fief));
        foreach (var (fief, seat, capital, pop) in seats)
        {
            if (list.Count >= MaxPerRegion) break;
            var c = One(region, history, list.Count, fief, seat, capital, pop, byId, sacks, list);
            if (c != null) list.Add(c);
        }
        region.Castles = list;
        return list;
    }

    private static PlacedCastle? One(Region r, WorldHistory h, int index, int fief, int seat, bool capital, int pop, Dictionary<ulong, (Settlement S, int Index)> byId, Dictionary<ulong, (ulong Event, int Year)> sacks, List<PlacedCastle> placed)
    {
        var st = r.Settlements[seat];
        int length = LengthMin + LengthStep * DetRng.Range(r.Seed, seat, (ulong)index, RngStreams.CastleSite, 0, 0, LengthSteps);
        // the footprint: a bailey of (length x Depth) and the 17 m of towers, ditch and barbican round it, either way round
        var site = Site(r, st, seat, length, placed, out bool horizontalGate);
        if (site == null) return null;
        var (bx, by) = site.Value;
        // the gate faces the seat: the larger axis, a tie drawn
        int dx = st.CenterX - (bx + (horizontalGate ? Depth : length) / 2), dy = st.CenterY - (by + (horizontalGate ? length : Depth) / 2);
        WallSide gate;
        if (horizontalGate) gate = dx >= 0 ? WallSide.E : WallSide.W; else gate = dy >= 0 ? WallSide.S : WallSide.N;
        int w = horizontalGate ? Depth : length, hgt = horizontalGate ? length : Depth;
        int x0 = bx, y0 = by, x1 = bx + w - 1, y1 = by + hgt - 1;
        int tier = capital || pop >= GreatestFiefPop ? 4 : 3;
        int gateA = gate is WallSide.N or WallSide.S ? (x0 + x1) / 2 : (y0 + y1) / 2;
        int age = 0, blowAgo = 0; ulong blow = 0;
        if (st.HistoryId.Value != 0 && byId.TryGetValue(st.HistoryId.Value, out var hs))
        {
            age = Math.Max(0, h.Years - hs.S.FoundedTick / 4);
            if (sacks.TryGetValue(st.HistoryId.Value, out var sk)) { blow = sk.Event; blowAgo = Math.Max(0, h.Years - sk.Year); }
        }
        else age = 60;
        var curtain = new PlacedTownWall(PlacedCastle.IndexBase + index, seat, x0, y0, x1, y1, tier, false, age, blow, blowAgo, [new TownGate(gate, gateA)], []);
        return new PlacedCastle(index, seat, fief, tier, gate, length, Depth, curtain);
    }

    /// <summary>
    /// The site: the top-left corner of the bailey. Candidate centres on a 48 m grid between the seat's plan and <see cref="Reach"/> m beyond it; a candidate is refused when any tile of its footprint is water, road, built on or
    /// outside the region's edge, or when it meets a town circuit's box, a suburb hut or another castle. Among the rest: fewest field tiles, then the lowest cost <c>distance x 40 - mean ground (cm) + slope sum x 20</c>; ties go to the first in scan order.
    /// The longer side of the bailey runs along the axis the seat lies on less, so the gate looks at the seat.
    /// </summary>
    public static (int X, int Y)? Site(Region r, RegionSettlement st, int seat, int length, IReadOnlyList<PlacedCastle> placed, out bool horizontalGate)
    {
        int rMin = Math.Max(st.Plan.RadiusM, 40) + 75, rMax = rMin + Reach;
        (int Parcels, long Cost, int X, int Y, bool Horiz)? best = null;
        for (int oy = -rMax; oy <= rMax; oy += Step)
            for (int ox = -rMax; ox <= rMax; ox += Step)
            {
                long d2 = (long)ox * ox + (long)oy * oy;
                if (d2 < (long)rMin * rMin || d2 > (long)rMax * rMax) continue;
                // the gate looks at the seat along the axis it lies on more: a gate on an east or west side makes the bailey (Depth wide, length tall)
                bool horiz = Math.Abs(ox) > Math.Abs(oy);
                int w = horiz ? Depth : length, h = horiz ? length : Depth;
                int x0 = st.CenterX + ox - w / 2, y0 = st.CenterY + oy - h / 2;
                if (!Fits(r, x0, y0, w, h, placed, out int parcels, out long ground, out long slope)) continue;
                long dist = Region.Isqrt(d2);
                long cost = dist * 40 - ground + slope * 20;
                if (best is not { } b || parcels < b.Parcels || (parcels == b.Parcels && cost < b.Cost)) best = (parcels, cost, x0, y0, horiz);
            }
        horizontalGate = best?.Horiz ?? false;
        return best is { } v ? (v.X, v.Y) : null;
    }

    private static bool Fits(Region r, int x0, int y0, int w, int h, IReadOnlyList<PlacedCastle> placed, out int parcels, out long ground, out long slope)
    {
        parcels = 0; ground = 0; slope = 0;
        int bx0 = x0 - Border, by0 = y0 - Border, bx1 = x0 + w - 1 + Border, by1 = y0 + h - 1 + Border;
        if (bx0 < Edge || by0 < Edge || bx1 >= Region.Meters - Edge || by1 >= Region.Meters - Edge) return false;
        foreach (var tw in r.TownWalls ?? [])
        {
            var b = tw.Box; if (bx0 <= b.X1 + 4 && b.X0 - 4 <= bx1 && by0 <= b.Y1 + 4 && b.Y0 - 4 <= by1) return false;
            foreach (var p in tw.Suburbs) if (bx0 <= p.X + 10 && p.X - 4 <= bx1 && by0 <= p.Y + 9 && p.Y - 4 <= by1) return false;
        }
        foreach (var o in placed) { var b = o.Curtain.Box; if (bx0 <= b.X1 + 8 && b.X0 - 8 <= bx1 && by0 <= b.Y1 + 8 && b.Y0 - 8 <= by1) return false; }
        int n = 0;
        for (int ty = by0 / Region.TileM; ty <= by1 / Region.TileM; ty++)
            for (int tx = bx0 / Region.TileM; tx <= bx1 / Region.TileM; tx++)
            {
                int t = ty * Region.Size + tx;
                if (r.Water[t] != 0 || r.Road[t] != 0 || r.Built[t] != 0) return false;
                if (r.ParcelMap[t] != 0) parcels++;
                ground += r.HeightCm[t]; slope += r.SlopePermille[t]; n++;
            }
        ground /= Math.Max(1, n);
        return true;
    }

    /// <summary>SHA-256 over the placed castles (null counts as none): the <c>castles</c> golden line.</summary>
    public static string ComputeHash(IReadOnlyList<PlacedCastle>? list)
    {
        using var hh = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var b8 = new byte[8];
        void L(long v) { System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(b8, v); hh.AppendData(b8); }
        L(list?.Count ?? 0);
        foreach (var c in list ?? [])
        {
            var p = c.Curtain;
            L(c.Index); L(c.Settlement); L(c.Fief); L(c.Tier); L((long)c.Gate); L(c.Length); L(c.Depth);
            L(p.X0); L(p.Y0); L(p.X1); L(p.Y1); L(p.AgeYears); L((long)p.BlowEvent); L(p.BlowYearsAgo);
            foreach (var g in p.Gates) { L((long)g.Side); L(g.A); }
        }
        return Convert.ToHexString(hh.GetHashAndReset());
    }
}
