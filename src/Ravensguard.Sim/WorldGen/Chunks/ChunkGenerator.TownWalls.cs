using Ravensguard.Sim.Building;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.WorldGen.Chunks;

public sealed partial class ChunkGenerator
{
    /// <summary>One generated wall unit as the chunk stamps it: a rectangle of palette numbers per level at a world corner.</summary>
    private sealed record WallCells(int X0, int Y0, int W, int H, SortedDictionary<int, (int[] Structure, int[] Fixture)> Levels);

    private List<WallCells>? _wallCells;
    private readonly object _wallLock = new();

    /// <summary>
    /// P8-TW-1 (town walls 4): the cells of every generated circuit (<see cref="TownWallPlacer"/>): each unit the circuit has at its generated tier, in the state its town's history gave it (rubble where a sack ruined it), and the suburb huts.
    /// Empty in a world with town walls 0 (old chunks are untouched). Built once from the same grids the lords' contracts place.
    /// </summary>
    private List<WallCells> WallStamps()
    {
        if (_wallCells != null) return _wallCells;
        lock (_wallLock)
        {
            if (_wallCells != null) return _wallCells;
            var list = new List<WallCells>();
            if (Region.TownWallVersion >= 1 && Region.TownWalls is { } walls)
                foreach (var w in walls)
                {
                    foreach (var u in TownWallUnits.Generated(w))
                    {
                        var g = TownWallGrids.Grid(w, u, w.Tier, TownWallUnits.StateOf(w, Region.Seed, u));
                        var box = TownWallUnits.BoxOf(w, u);
                        if (g != null) list.Add(WallCellsOf(g, box.X, box.Y));
                    }
                    foreach (var p in w.Suburbs) list.Add(WallCellsOf(HutGrid(p.Facing), p.X, p.Y));
                }
            return _wallCells = list;
        }
    }

    private static BuildingGrid HutGrid(int facing)
    {
        var lv = new BuildingLevel(0, 6, 5);
        for (int y = 0; y < 5; y++)
            for (int x = 0; x < 6; x++)
            {
                bool ring = x == 0 || y == 0 || x == 5 || y == 4;
                lv.Structure[lv.Idx(x, y)] = ring ? "wall_wattle" : "floor_packed_earth";
            }
        var (dx, dy) = facing switch { 0 => (2, 0), 1 => (5, 2), 2 => (2, 4), _ => (0, 2) };
        lv.Structure[lv.Idx(dx, dy)] = "door_wood";
        return new BuildingGrid("tw_hut", 6, 5, new Dictionary<char, string>(), [lv]);
    }

    private WallCells WallCellsOf(BuildingGrid g, int x0, int y0)
    {
        var levels = new SortedDictionary<int, (int[] Structure, int[] Fixture)>();
        foreach (var (z, lv) in g.Levels)
        {
            var sa = new int[g.Width * g.Height]; var fa = new int[g.Width * g.Height];
            for (int i = 0; i < sa.Length; i++) { sa[i] = Palette.Of(lv.Structure[i]); fa[i] = Palette.Of(lv.Fixture[i]); }
            levels[z] = (sa, fa);
        }
        return new WallCells(x0, y0, g.Width, g.Height, levels);
    }

    /// <summary>Stamps the wall units that fall in this chunk's buffer. A wall does not stand in water (the water is the barrier there) or on a building; a gate and a road keep the road's ground.</summary>
    private void PlaceTownWalls(Buf b)
    {
        if (Region.TownWallVersion < 1) return;
        StampWallCells(b, WallStamps());
    }

    /// <summary>Stamps wall cells (town circuits, castle curtains and bailey buildings) that fall in this chunk's buffer.</summary>
    private void StampWallCells(Buf b, List<WallCells> cells)
    {
        foreach (var c in cells)
        {
            if (c.X0 >= b.X0 + B || c.X0 + c.W <= b.X0 || c.Y0 >= b.Y0 + B || c.Y0 + c.H <= b.Y0) continue;
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    int wx = c.X0 + x, wy = c.Y0 + y, i = y * c.W + x;
                    if (!b.In(wx, wy)) continue;
                    int idx = b.I(wx, wy);
                    if ((b.Flags[idx] & (Buf.Water | Buf.Deep)) != 0 || ((b.Flags[idx] & Buf.Build) != 0 && b.Structure[idx] != 0)) continue;
                    foreach (var (z, (sa, fa)) in c.Levels)
                    {
                        if (sa[i] == 0 && fa[i] == 0) continue;
                        if (z == 0)
                        {
                            b.Structure[idx] = sa[i]; b.Fixture[idx] = fa[i];
                            b.Flags[idx] |= Buf.Build | Buf.Yard;
                        }
                        else
                        {
                            if (!b.InChunk(wx, wy)) continue;
                            if (!b.Upper.TryGetValue(z, out var u)) b.Upper[z] = u = (new int[Size * Size], new int[Size * Size]);
                            int li = (wy - b.Y0 - Pad) * Size + (wx - b.X0 - Pad);
                            u.Structure[li] = sa[i]; u.Fixture[li] = fa[i];
                        }
                    }
                }
        }
    }
}
