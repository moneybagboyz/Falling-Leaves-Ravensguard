using Ravensguard.Sim.Building;
using Ravensguard.Sim.Live;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.WorldGen.Chunks;

public sealed partial class ChunkGenerator
{
    private List<WallCells>? _castleCells;
    private readonly object _castleLock = new();

    /// <summary>
    /// P8-LV-4 (castles 5): the cells of every generated castle (<see cref="CastlePlacer"/>): each unit of its curtain at the castle's tier, in the state its seat's history gave it (the same grids the town circuits stamp, <see cref="TownWallGrids"/>),
    /// then the bailey's buildings (<see cref="CastleLayout"/>) as their blueprints' own grids, turned so a door looks at the bailey. Empty in a world with castles 0 (its chunks are untouched).
    /// </summary>
    private List<WallCells> CastleStamps()
    {
        if (_castleCells != null) return _castleCells;
        lock (_castleLock)
        {
            if (_castleCells != null) return _castleCells;
            var list = new List<WallCells>();
            if (Region.CastleVersion >= 1 && Region.Castles is { } castles)
                foreach (var c in castles)
                {
                    foreach (var u in TownWallUnits.Generated(c.Curtain))
                    {
                        var g = TownWallGrids.Grid(c.Curtain, u, c.Tier, TownWallUnits.StateOf(c.Curtain, Region.Seed, u));
                        var box = TownWallUnits.BoxOf(c.Curtain, u);
                        if (g != null) list.Add(WallCellsOf(g, box.X, box.Y));
                    }
                    foreach (var bd in CastleLayout.Of(c))
                        if (CastleGrid(bd, c.Settlement) is { } bg) list.Add(WallCellsOf(bg, bd.X, bd.Y));
                }
            return _castleCells = list;
        }
    }

    /// <summary>A bailey building's grid in the transform that fits its footprint and, when one does, has an exterior door on the side that looks at the bailey.</summary>
    private BuildingGrid? CastleGrid(CastleBuilding bd, int settlement)
    {
        var g = GridFor(bd.Blueprint, StyleOf(settlement, 2), 2);
        if (g == null) return null;
        BuildingGrid? any = null;
        for (int m = 0; m < 2; m++)
            for (int turns = 0; turns < 4; turns++)
            {
                var t = g.Transform(turns, m == 1);
                if (t.Width != bd.W || t.Height != bd.H) continue;
                any ??= t;
                if (FrontDoor(t, bd.Facing, out _)) return t;
            }
        return any;
    }

    /// <summary>The castle plans' cells, for tests: (x, y, w, h, level to piece-id arrays) of each stamp.</summary>
    internal IReadOnlyList<(int X, int Y, int W, int H)> CastleStampBoxes() => [.. CastleStamps().Select(c => (c.X0, c.Y0, c.W, c.H))];

    /// <summary>The bailey ground (packed earth, kept as a yard: no field, tree or prop on it), then the curtain, the towers, the gate and the buildings.</summary>
    private void PlaceCastles(Buf b)
    {
        if (Region.CastleVersion < 1 || Region.Castles is not { Count: > 0 } castles) return;
        foreach (var c in castles)
        {
            var (x0, y0, x1, y1) = c.Bailey;
            for (int wy = Math.Max(y0, b.Y0); wy <= Math.Min(y1, b.Y0 + B - 1); wy++)
                for (int wx = Math.Max(x0, b.X0); wx <= Math.Min(x1, b.X0 + B - 1); wx++)
                {
                    int idx = b.I(wx, wy);
                    if ((b.Flags[idx] & (Buf.Water | Buf.Deep)) != 0) continue;
                    b.Ground[idx] = GroundKind.Dirt; b.Variant[idx] = (byte)((wx + wy) & 3);
                    b.Flags[idx] = (byte)((b.Flags[idx] | Buf.Yard) & ~Buf.Field);
                }
        }
        StampWallCells(b, CastleStamps());
    }
}
