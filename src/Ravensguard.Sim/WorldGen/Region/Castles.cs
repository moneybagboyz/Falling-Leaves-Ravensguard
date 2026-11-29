namespace Ravensguard.Sim.WorldGen.Region;

/// <summary>One building of a castle's bailey: its blueprint, its rectangle in region metres and the side of the building (0 north, 1 east, 2 south, 3 west) its door should face (toward the bailey's centre).</summary>
public readonly record struct CastleBuilding(string Blueprint, int X, int Y, int W, int H, int Facing);

/// <summary>
/// P8-LV-4 (castles 4): one great lord's castle. The <see cref="Curtain"/> is a <see cref="PlacedTownWall"/> of tier 3 (a stone curtain, corner and intermediate towers, one stone gate) or 4 (with a barbican), index <see cref="IndexBase"/> plus
/// the castle's own, so the unit grids, the chunk stamp, the tier recognition, the tower battery and the siege walls of the town circuits read it unchanged. The bailey is the curtain's base rectangle; <see cref="Gate"/> is the side the gate
/// stands in, <see cref="Length"/> the bailey's extent along that side and <see cref="Depth"/> its depth inboard of it. Everything else (the bailey buildings) is a pure function of this record (<see cref="CastleLayout"/>).
/// </summary>
public sealed record PlacedCastle(int Index, int Settlement, int Fief, int Tier, WallSide Gate, int Length, int Depth, PlacedTownWall Curtain)
{
    /// <summary>A castle's curtain carries the index <c>IndexBase + castle index</c>, so it never meets a town circuit's (and picks the castle's own ruin stream).</summary>
    public const int IndexBase = 1000;

    /// <summary>The curtain's base rectangle, inclusive: the bailey.</summary>
    public (int X0, int Y0, int X1, int Y1) Bailey => (Curtain.X0, Curtain.Y0, Curtain.X1, Curtain.Y1);
}

/// <summary>
/// The bailey's buildings in a castle's own frame (a along the gate side, b inboard from the gate line), mapped to the world by the gate side. The keep (<c>keep</c>, 15 x 15 m) stands at the back centre, the great hall (22 x 10) back left, the chapel (9 x 9)
/// at the right, the stables (20 x 7) right and near the gate and the well house (5 x 5) toward the middle; the lane from the gate to the keep is kept clear. Sizes are the blueprints' own (a test holds them equal).
/// </summary>
public static class CastleLayout
{
    public static readonly IReadOnlyDictionary<string, (int W, int H)> Sizes = new Dictionary<string, (int, int)>
    {
        ["keep"] = (15, 15), ["castle_hall"] = (22, 10), ["chapel"] = (9, 9), ["castle_stables"] = (20, 7), ["well_house"] = (5, 5),
    };

    /// <summary>The buildings in the order keep, hall, chapel, stables, well (a fixed order, for the stamp and the hash).</summary>
    public static IReadOnlyList<CastleBuilding> Of(PlacedCastle c)
    {
        int L = c.Length, D = c.Depth;
        var local = new (string Bp, int A, int B)[]
        {
            ("keep", L / 2 - 7, D - 4 - 15),
            ("castle_hall", 6, D / 2 - 2),
            ("chapel", L - 6 - 9, D / 2 - 4),
            ("castle_stables", L - 6 - 20, 8),
            ("well_house", L / 2 - 12, 24),
        };
        var list = new List<CastleBuilding>();
        int cx = (c.Curtain.X0 + c.Curtain.X1) / 2, cy = (c.Curtain.Y0 + c.Curtain.Y1) / 2;
        foreach (var (bp, a, b) in local)
        {
            var (w, h) = Sizes[bp];
            // the local rectangle a..a+w-1 along the gate side, b..b+h-1 inboard of it, in the world
            int x, y, ww, hh;
            switch (c.Gate)
            {
                case WallSide.S: x = c.Curtain.X0 + a; y = c.Curtain.Y1 - (b + h - 1); ww = w; hh = h; break;
                case WallSide.N: x = c.Curtain.X0 + a; y = c.Curtain.Y0 + b; ww = w; hh = h; break;
                case WallSide.E: x = c.Curtain.X1 - (b + h - 1); y = c.Curtain.Y0 + a; ww = h; hh = w; break;
                default: x = c.Curtain.X0 + b; y = c.Curtain.Y0 + a; ww = h; hh = w; break;
            }
            // the door faces the bailey's centre along the axis the building is farther from it
            int dx = cx - (x + ww / 2), dy = cy - (y + hh / 2);
            int facing = Math.Abs(dx) >= Math.Abs(dy) ? (dx >= 0 ? 1 : 3) : (dy >= 0 ? 2 : 0);
            list.Add(new CastleBuilding(bp, x, y, ww, hh, facing));
        }
        return list;
    }

    /// <summary>The lane the gate opens on: a rectangle (x, y, w, h) in region metres, 5 m wide from the gate line to the keep's front, that nothing stands in.</summary>
    public static (int X, int Y, int W, int H) Lane(PlacedCastle c)
    {
        var cu = c.Curtain; int len = c.Depth - 4 - 15;
        return c.Gate switch
        {
            WallSide.S => ((cu.X0 + cu.X1) / 2 - 2, cu.Y1 - len + 1, 5, len),
            WallSide.N => ((cu.X0 + cu.X1) / 2 - 2, cu.Y0, 5, len),
            WallSide.E => (cu.X1 - len + 1, (cu.Y0 + cu.Y1) / 2 - 2, len, 5),
            _ => (cu.X0, (cu.Y0 + cu.Y1) / 2 - 2, len, 5),
        };
    }
}
