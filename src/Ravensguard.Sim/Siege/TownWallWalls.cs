using System.Runtime.CompilerServices;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.WorldGen.Chunks;
using Ravensguard.Sim.WorldGen.Region;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Siege;

/// <summary>
/// P8-TW-1 (town walls 5): the level of a circuit read from what stands. A unit stands when 60 per cent or more of its defensive cells (the ground-level wall, gate and palisade cells of its grid) hold the piece the grid names; a ring stands when 60 per cent
/// of its units do. Tier 4 is the barbicans and the stone ring, 3 the stone ring, 2 the timber towers and gatehouses on the palisade, 1 the palisade; 0 nothing. Pure of the reader: <paramref name="pieceAt"/> says what stands at a metre cell (the chunk
/// store and the construction book in the game, a generated map for a place nobody has visited).
/// </summary>
public static class TownWallTiers
{
    public const int StandPct = 60;

    private sealed class Key
    {
        public readonly List<(int Index, int Ring, List<(int X, int Y, string Piece)> Cells)> Units = [];
    }
    private static readonly ConditionalWeakTable<PlacedTownWall, Key> Keys = new();

    private static readonly HashSet<string> Defensive = new(StringComparer.Ordinal) { "palisade", "gate_wood", "gate_iron", "wall_stone", "wall_timber" };

    /// <summary>The defensive ground cells of every unit but the ditch, by unit (cached on the record).</summary>
    private static Key KeyOf(PlacedTownWall tw) => Keys.GetValue(tw, w =>
    {
        var k = new Key();
        foreach (var u in TownWallUnits.All(w))
        {
            if (u.Kind == UnitKind.Ditch || TownWallGrids.Grid(w, u, 4) is not { } g || g.Level(0) is not { } lv) continue;
            var (bx, by, bw, _) = TownWallUnits.BoxOf(w, u);
            var cells = new List<(int, int, string)>();
            for (int i = 0; i < lv.Structure.Length; i++) if (lv.Structure[i] is { } p && Defensive.Contains(p)) cells.Add((bx + i % bw, by + i / bw, p));
            k.Units.Add((u.Index, u.Ring, cells));
        }
        return k;
    });

    /// <summary>The tier standing (0 to 4). The gate pieces count as the piece of the ring whatever their wood or iron.</summary>
    public static int Recognise(PlacedTownWall tw, Func<int, int, string?> pieceAt)
    {
        var total = new int[4]; var stand = new int[4];
        foreach (var (_, ring, cells) in KeyOf(tw).Units)
        {
            total[ring]++;
            if (cells.Count == 0) continue;
            int ok = 0;
            foreach (var (x, y, piece) in cells)
            {
                var at = pieceAt(x, y);
                if (at == piece || (piece is "gate_wood" or "gate_iron" && at is "gate_wood" or "gate_iron")) ok++;
            }
            if (ok * 100 >= cells.Count * StandPct) stand[ring]++;
        }
        bool Ring(int r) => total[r] > 0 && stand[r] * 100 >= total[r] * StandPct;
        return Ring(3) && Ring(2) ? 4 : Ring(2) ? 3 : Ring(1) && Ring(0) ? 2 : Ring(0) ? 1 : 0;
    }

    /// <summary>The unit indices (of <see cref="TownWallUnits.All"/>, the ditch apart) that stand: 60 per cent or more of their defensive cells hold the piece named.</summary>
    public static HashSet<int> UnitsStanding(PlacedTownWall tw, Func<int, int, string?> pieceAt)
    {
        var set = new HashSet<int>();
        foreach (var (index, _, cells) in KeyOf(tw).Units)
        {
            if (cells.Count == 0) continue;
            int ok = 0;
            foreach (var (x, y, piece) in cells) { var at = pieceAt(x, y); if (at == piece || (piece is "gate_wood" or "gate_iron" && at is "gate_wood" or "gate_iron")) ok++; }
            if (ok * 100 >= cells.Count * StandPct) set.Add(index);
        }
        return set;
    }

    /// <summary>The cells a circuit is generated with, as (x, y) to the ground-level piece (ruin as rubble): what stands at a place nobody has visited.</summary>
    public static Dictionary<long, string> GeneratedMap(PlacedTownWall tw, ulong seed)
    {
        var map = new Dictionary<long, string>();
        foreach (var u in TownWallUnits.Generated(tw))
        {
            if (u.Kind == UnitKind.Ditch || TownWallGrids.Grid(tw, u, tw.Tier, TownWallUnits.StateOf(tw, seed, u)) is not { } g || g.Level(0) is not { } lv) continue;
            var (bx, by, bw, _) = TownWallUnits.BoxOf(tw, u);
            for (int i = 0; i < lv.Structure.Length; i++) if (lv.Structure[i] is { } p) map[Pack(bx + i % bw, by + i / bw)] = p;
        }
        return map;
    }

    public static long Pack(int x, int y) => ((long)x << 32) | (uint)y;
}

/// <summary>
/// P8-TW-1 (town walls 7): the walls of a place from the generated circuit, so an AI host invests a real town. A place nobody has visited is read as it was generated (its history's ruins included) and its chunks are put in the store when a siege is
/// laid (<see cref="Prepare(int)"/>, as <see cref="SiegeTimber"/> does for the felled woods), so engines and the storm damage real cells through <see cref="WallWorld"/> and the chunk deltas. The camp stands 60 m off the north face and aims at its longest run.
/// </summary>
public sealed class TownWallWalls(WallWorld walls, RegionData region, ChunkGenerator gen)
{
    private int _version = -1, _built = -1;
    private readonly Dictionary<int, SiegeWalls?> _cache = [];
    private readonly Dictionary<int, Dictionary<long, string>> _generated = [];

    public PlacedTownWall? Circuit(int place) => region.TownWalls?.FirstOrDefault(t => t.Settlement == place);

    /// <summary>P8-LV-4: the curtain of the castle at a place (a seat's castle is a <see cref="PlacedTownWall"/> too: the units, the grids, the tiers and the battery read it as they read a town's).</summary>
    public PlacedTownWall? CastleCurtain(int place) => region.Castles?.FirstOrDefault(c => c.Settlement == place)?.Curtain;

    /// <summary>
    /// The circuit a siege of a place meets: the town's own while any tier of it stands (the town wall is the first line); once it is down, or where the place is a castle seat with no town wall, the castle's curtain; else the town's (ruined) circuit.
    /// </summary>
    public PlacedTownWall? Defence(int place)
    {
        var town = Circuit(place);
        if (town != null && TierOf(town) > 0) return town;
        return CastleCurtain(place) ?? town;
    }

    /// <summary>What stands at a ground cell of a circuit: the chunk store and the construction book where the place was visited, the generated map where nobody has been.</summary>
    public string? PieceAt(PlacedTownWall tw, int x, int y)
    {
        if (walls.Visited(x, y)) return walls.Construction?.BuiltAt(x, y, 0)?.Piece ?? walls.StructureAt(x, y, 0);
        var gm = _generated.TryGetValue(tw.Index, out var m) ? m : _generated[tw.Index] = TownWallTiers.GeneratedMap(tw, region.Seed);
        return gm.GetValueOrDefault(TownWallTiers.Pack(x, y));
    }

    /// <summary>The tier standing at a place (0 when it has no circuit or none stands).</summary>
    public int TierOf(int place) => Circuit(place) is { } tw ? TierOf(tw) : 0;

    /// <summary>The tier standing of a circuit (a town's or a castle's curtain).</summary>
    public int TierOf(PlacedTownWall tw) => TownWallTiers.Recognise(tw, (x, y) => PieceAt(tw, x, y));

    /// <summary>The units of a place's circuit that stand now (see <see cref="TownWallTiers.UnitsStanding"/>).</summary>
    public HashSet<int> Standing(PlacedTownWall tw) => TownWallTiers.UnitsStanding(tw, (x, y) => PieceAt(tw, x, y));

    /// <summary>The label a lord's wall site carries (so the planner and the murage find a town's open works).</summary>
    public static string SiteLabel(PlacedTownWall tw, WallUnit u) => $"town_wall_{tw.Index}_{u.Index}";

    private int _murageKey = -1; private readonly Dictionary<int, int> _murage = [];

    /// <summary>
    /// The murage a town may take (permille of a merchant's sale into its market): <see cref="MuragePm"/> while its wall stands below the tier it was generated at (a breach or a ruin to mend) or a lord's works on it are open, else 0. A pure function of the chunk store and
    /// the construction book (cached on their version), so a loaded world resumes it exactly.
    /// </summary>
    public int MurageOf(int place, ConstructionWorld? cw)
    {
        int key = unchecked(walls.Version * 31 + (cw?.Book.Built.Count ?? 0) * 17 + (cw?.Book.Sites.Count ?? 0));
        if (key != _murageKey) { _murage.Clear(); _murageKey = key; }
        if (_murage.TryGetValue(place, out var hit)) return hit;
        var tw = Circuit(place); int pm = 0;
        if (tw != null)
        {
            bool works = cw != null && cw.Book.Sites.Values.Any(s => s.Open && s.Blueprint.StartsWith($"town_wall_{tw.Index}_", StringComparison.Ordinal));
            if (works || TierOf(place) < tw.Tier) pm = MuragePm;
        }
        return _murage[place] = pm;
    }

    public const int MuragePm = 10;

    public SiegeWalls? Of(int place)
    {
        int built = walls.Construction?.Book.Built.Count ?? 0;
        if (walls.Version != _version || built != _built) { _cache.Clear(); _version = walls.Version; _built = built; }
        if (_cache.TryGetValue(place, out var hit)) return hit;
        return _cache[place] = Make(place);
    }

    private SiegeWalls? Make(int place)
    {
        var tw = Defence(place); if (tw == null) return null;
        int tier = TierOf(tw); if (tier == 0) return null;
        // the longest run of the north side: the camp lays before it and the engines aim at it
        var runs = TownWallUnits.All(tw).Where(u => u.Side == WallSide.N && u.Kind == (tier >= 3 ? UnitKind.StoneRun : UnitKind.PalisadeRun)).OrderByDescending(u => u.A1 - u.A0).ThenBy(u => u.Index).ToList();
        int aimX = runs.Count > 0 ? runs[0].Mid : (tw.X0 + tw.X1) / 2, aimY = tw.Y0 - (tier >= 3 ? 3 : 0);
        return new SiegeWalls
        {
            World = walls, Timber = tier <= 2, X0 = tw.X0 - 17, Y0 = tw.Y0 - 17, X1 = tw.X1 + 17, Y1 = tw.Y0 + 8,
            LayXMm = aimX * 1000L + 500, LayYMm = (aimY - 60) * 1000L, AimXMm = aimX * 1000L + 500, AimYMm = aimY * 1000L + 500,
        };
    }

    /// <summary>Puts the chunks of the north face in the chunk store (a visit nobody made), so damage can be written to them. A no-op for a place with no circuit or chunks already there.</summary>
    public void Prepare(int place) => Prepare(place, false);

    /// <summary>P8-CL-5: puts the chunks of a place's suburb huts in the store (a visit nobody made), so the fire rules can adopt and burn them. A no-op for a place with no suburbs or chunks already there.</summary>
    public void PrepareSuburbs(int place)
    {
        var tw = Circuit(place); if (tw == null || tw.Suburbs.Count == 0) return;
        int size = ChunkContent.Size, per = ChunkGenerator.ChunksPerSide; var store = walls.Store; bool wrote = false;
        var seen = new SortedSet<(int, int)>();
        foreach (var p in tw.Suburbs) for (int cy = Math.Max(0, p.Y / size); cy <= Math.Min(per - 1, (p.Y + 5) / size); cy++) for (int cx = Math.Max(0, p.X / size); cx <= Math.Min(per - 1, (p.X + 6) / size); cx++) seen.Add((cx, cy));
        foreach (var (cx, cy) in seen)
        {
            if (store.GetSnapshot(new ChunkKey(cx, cy, 0)) != null) continue;
            var gc = gen.GenerateLevels(cx, cy);
            foreach (var (z, content) in gc.Levels) store.RecordFirstVisit(new ChunkKey(cx, cy, z), ChunkGenerator.Version, gc.ContentHash, content);
            wrote = true;
        }
        if (wrote) { _cache.Clear(); _version = -1; }
    }

    /// <summary>As <see cref="Prepare(int)"/> for the north face, or for the whole ring (<paramref name="whole"/>): a lord who builds on the ring needs every chunk of it in the store.</summary>
    public void Prepare(int place, bool whole)
    {
        var tw = Defence(place); if (tw == null) return;
        int size = ChunkContent.Size, per = ChunkGenerator.ChunksPerSide;
        int x0 = Math.Max(0, (tw.X0 - 17) / size), x1 = Math.Min(per - 1, (tw.X1 + 17) / size), y0 = Math.Max(0, (tw.Y0 - 17) / size), y1 = Math.Min(per - 1, (whole ? tw.Y1 + 17 : tw.Y0 + 8) / size);
        var store = walls.Store; bool wrote = false;
        for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
            {
                if (store.GetSnapshot(new ChunkKey(cx, cy, 0)) != null || (whole && cx * size >= tw.X0 + 9 && (cx + 1) * size <= tw.X1 - 9 && cy * size >= tw.Y0 + 9 && (cy + 1) * size <= tw.Y1 - 9)) continue;     // the lane and the houses inside the ring are not its cells
                var gc = gen.GenerateLevels(cx, cy);
                foreach (var (z, content) in gc.Levels) store.RecordFirstVisit(new ChunkKey(cx, cy, z), ChunkGenerator.Version, gc.ContentHash, content);
                wrote = true;
            }
        if (wrote) { _cache.Clear(); _version = -1; }
    }
}
