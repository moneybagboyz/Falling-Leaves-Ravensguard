using Ravensguard.Sim.Building;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.WorldGen.Chunks;

public sealed partial class ChunkGenerator
{
    /// <summary>One placed harbour's cells as the chunk stamps them: a rectangle of ground-floor piece ids (palette numbers) at a world corner.</summary>
    private sealed record HarbourCells(int X0, int Y0, int W, int H, int[] Structure, int[] Fixture);

    private List<HarbourCells>? _harbourCells;
    private readonly object _harbourLock = new();

    /// <summary>
    /// P8-LW-5 (harbours 3.7, R5): the quay modules and the warehouse of every generated harbour (<see cref="HarbourPlacer"/>), as cells to stamp. Empty in a world with harbour placer 0 (the old worlds' chunks are untouched), and
    /// for a harbour whose plan is missing from the content. The stone front swaps the timber quay edge for the stone one; the plan is turned the way the placer turned it (the water lies where the plan's south side does).
    /// </summary>
    private List<HarbourCells> HarbourStamps()
    {
        if (_harbourCells != null) return _harbourCells;
        lock (_harbourLock)
        {
            if (_harbourCells != null) return _harbourCells;
            var list = new List<HarbourCells>();
            if (Region.HarbourVersion >= 1)
                foreach (var h in Region.Harbours ?? HarbourPlacer.Place(Region))
                {
                    string style = StyleOf(h.Settlement, 0);
                    for (int m = 0; m < h.Modules; m++)
                    {
                        var (mx, my) = h.ModuleAt(m);
                        Add(list, GridFor(h.PlanOf(m), style, 0), h.Turns, mx, my, h.Stone);
                    }
                    Add(list, GridFor("warehouse_timber", style, 0), h.Turns, h.WarehouseX, h.WarehouseY, false);
                }
            return _harbourCells = list;
        }
    }

    private void Add(List<HarbourCells> into, BuildingGrid? g, int turns, int x0, int y0, bool stone)
    {
        if (g == null || g.Level(0) is not { } lv0) return;
        var t = g.Transform(turns, false); var lv = t.Level(0); if (lv == null) return;
        int w = t.Width, h = t.Height; var sa = new int[w * h]; var fa = new int[w * h];
        for (int i = 0; i < sa.Length; i++)
        {
            string? s = lv.Structure[i], f = lv.Fixture[i];
            if (stone && s == "quay_edge_timber") s = "quay_edge_stone";
            sa[i] = Palette.Of(s); fa[i] = Palette.Of(f);
        }
        into.Add(new HarbourCells(x0, y0, w, h, sa, fa));
    }

    /// <summary>Stamps the harbours that fall in this chunk's buffer onto the ground floor (a quay is built ground: its cells are no longer water).</summary>
    private void PlaceHarbours(Buf b)
    {
        if (Region.HarbourVersion < 1) return;
        foreach (var c in HarbourStamps())
        {
            if (c.X0 >= b.X0 + B || c.X0 + c.W <= b.X0 || c.Y0 >= b.Y0 + B || c.Y0 + c.H <= b.Y0) continue;
            for (int y = 0; y < c.H; y++)
                for (int x = 0; x < c.W; x++)
                {
                    int wx = c.X0 + x, wy = c.Y0 + y, i = y * c.W + x;
                    if (!b.In(wx, wy) || (c.Structure[i] == 0 && c.Fixture[i] == 0)) continue;
                    int idx = b.I(wx, wy);
                    b.Structure[idx] = c.Structure[i]; b.Fixture[idx] = c.Fixture[i];
                    b.Flags[idx] |= Buf.Build | Buf.Yard;
                    b.Flags[idx] &= unchecked((byte)~(Buf.Water | Buf.Deep));
                }
        }
    }
}
