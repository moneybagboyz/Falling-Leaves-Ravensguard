using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.WorldGen.Region;

/// <summary>
/// A generated harbour (harbours 3.7): the quay's first module top-left in region metres, the turns (0 to 3 clockwise quarter turns of the plan, whose water lies south: 0 south, 1 west, 2 north, 3 east), the
/// number of 24 m modules laid along the shore, whether the front is stone, and the top-left of the warehouse (12 x 9 turned the same way, its door to the quay).
/// </summary>
public sealed record PlacedHarbour(int Index, int Settlement, int X, int Y, int Turns, int Modules, bool Stone, int WarehouseX, int WarehouseY)
{
    /// <summary>The module with the treadwheel crane: one in three, the middle one first (at most four modules: the one).</summary>
    public bool IsCrane(int module) => module == Modules / 2;

    /// <summary>The plan the module at <paramref name="module"/> is.</summary>
    public string PlanOf(int module) => IsCrane(module) ? "harbour_quay_crane" : "harbour_quay";

    /// <summary>The module's top-left in region metres (modules follow each other along the shore, +x for a south or north quay, +y for a west or east one).</summary>
    public (int X, int Y) ModuleAt(int module) => Turns is 1 or 3 ? (X, Y + 24 * module) : (X + 24 * module, Y);

    /// <summary>The metre cell 4 m off the middle of a module's front, in the water: the mooring point (harbours 3.1).</summary>
    public (int X, int Y) MooringPoint(int module)
    {
        var (mx, my) = ModuleAt(module);
        return Turns switch { 0 => (mx + 12, my + 6 + 4), 2 => (mx + 12, my - 1 - 4), 1 => (mx - 1 - 4, my + 12), _ => (mx + 6 + 4, my + 12) };
    }
}

/// <summary>
/// P8-LW-5 (harbours 3.7): the generated harbours of a region, a pass after the landmark placer, pure of the region (its seed and tiles). Versioned like <c>LandmarkPlacer</c>: <see cref="RegionSettings.HarbourPlacer"/> 0 places
/// none (worlds made before LW-5 keep Phase 7's seeded harbours and their bytes), 1 places a harbour in every town with shore within 500 m. Nothing here enters <see cref="Region.ComputeHash"/>; the placed list has its own hash.
/// </summary>
public static class HarbourPlacer
{
    public const int ShoreRadiusM = 500, ModuleM = 24, DepthM = 6;
    /// <summary>The permille of a generated quay front that is stone (the rest is timber).</summary>
    public const int StonePm = 300;

    private static bool Sea(Region r, int tx, int ty) => (uint)tx < Region.Size && (uint)ty < Region.Size && (r.Water[ty * Region.Size + tx] & WaterFlags.Sea) != 0;
    private static readonly (int Dx, int Dy, int Turns)[] Sides = [(0, -1, 2), (1, 0, 3), (0, 1, 0), (-1, 0, 1)];     // n, e, s, w in the spec's order, and the plan's turns for each

    /// <summary>The harbours of a region at the given placer version (the region's own unless named); none at version 0.</summary>
    public static IReadOnlyList<PlacedHarbour> Place(Region region, int? version = null, int only = -1, bool anyClass = false)
    {
        var list = new List<PlacedHarbour>();
        if (only < 0 && (version ?? region.HarbourVersion) < 1) { region.Harbours = list; return list; }
        int S = Region.Size, T = Region.TileM;
        for (int si = only >= 0 ? only : 0; si < (only >= 0 ? Math.Min(only + 1, region.Settlements.Count) : region.Settlements.Count); si++)
        {
            var st = region.Settlements[si];
            if (!anyClass && st.Class != SettlementClass.Town) continue;
            // the shore tile nearest the centre within 500 m (a land tile beside the sea, not built, outside every landmark's radius), ties by tile
            long best = long.MaxValue; int bt = -1, bside = -1;
            int rt = ShoreRadiusM / T + 2, cx = st.CenterX / T, cy = st.CenterY / T;
            for (int ty = Math.Max(0, cy - rt); ty <= Math.Min(S - 1, cy + rt); ty++)
                for (int tx = Math.Max(0, cx - rt); tx <= Math.Min(S - 1, cx + rt); tx++)
                {
                    int t = ty * S + tx;
                    if (Sea(region, tx, ty) || region.Built[t] != 0) continue;
                    int side = -1;
                    for (int k = 0; k < 4 && side < 0; k++) if (Sea(region, tx + Sides[k].Dx, ty + Sides[k].Dy)) side = k;
                    if (side < 0) continue;
                    long dx = tx * T + T / 2 - st.CenterX, dy = ty * T + T / 2 - st.CenterY, d = dx * dx + dy * dy;
                    if (d > (long)ShoreRadiusM * ShoreRadiusM) continue;
                    if (NearLandmark(region, tx * T + T / 2, ty * T + T / 2)) continue;
                    if (d < best || (d == best && t < bt)) { best = d; bt = t; bside = side; }
                }
            if (bt < 0) continue;
            int btx = bt % S, bty = bt / S;
            // the modules: clamp(population / 1,000, 2, 4), laid along the shore while the next tile has the same water side (and is land, unbuilt)
            int want = Math.Clamp(st.TargetPop / 1000, 2, 4);
            var (sdx, sdy, turns) = Sides[bside];
            bool alongX = sdx == 0;                                                        // a north or south shore runs along x
            int fitTiles = 1;
            while (fitTiles * T < want * ModuleM + 4 && fitTiles < 3)
            {
                int nx = btx + (alongX ? fitTiles : 0), ny = bty + (alongX ? 0 : fitTiles);
                if ((uint)nx >= S || (uint)ny >= S || Sea(region, nx, ny) || region.Built[ny * S + nx] != 0 || !Sea(region, nx + sdx, ny + sdy)) break;
                fitTiles++;
            }
            int modules = Math.Max(1, Math.Min(want, (fitTiles * T - 8) / ModuleM));
            // the quay's first module top-left: against the shore edge of the tile, 4 m in along the shore
            int x0 = btx * T, y0 = bty * T, qx, qy;
            switch (bside)
            {
                case 2: qx = x0 + 4; qy = y0 + T - DepthM; break;                          // sea south: the quay's front on the tile's south edge
                case 0: qx = x0 + 4; qy = y0; break;                                       // sea north
                case 1: qx = x0 + T - DepthM; qy = y0 + 4; break;                          // sea east
                default: qx = x0; qy = y0 + 4; break;                                      // sea west
            }
            bool stone = DetRng.Range(region.Seed, 0, st.Id.Value, RngStreams.HarbourPlacement, 0, 0, 1000) < StonePm;
            // the warehouse (12 x 9 turned the same way) 4 m inland of the quay's middle, centred on it, its door to the quay
            int mid = 12 * modules, wx, wy;
            bool vertical = !alongX;
            int ww = vertical ? 9 : 12, wh = vertical ? 12 : 9;
            switch (bside)
            {
                case 2: wx = qx + mid - ww / 2; wy = qy - 4 - wh; break;
                case 0: wx = qx + mid - ww / 2; wy = qy + DepthM + 4; break;
                case 1: wx = qx - 4 - ww; wy = qy + mid - wh / 2; break;
                default: wx = qx + DepthM + 4; wy = qy + mid - wh / 2; break;
            }
            list.Add(new PlacedHarbour(list.Count, si, qx, qy, turns, modules, stone, wx, wy));
        }
        if (only < 0) region.Harbours = list;
        return list;
    }

    /// <summary>The harbour one settlement of any class would get (harbours 3.6: the lords' planner builds where the generator would have placed one): the same pure placement, no region state touched; null when no shore fits.</summary>
    public static PlacedHarbour? PlaceOne(Region region, int settlement) => Place(region, 1, settlement, true).FirstOrDefault();

    private static bool NearLandmark(Region r, int x, int y)
    {
        if (r.Landmarks == null) return false;
        foreach (var lm in r.Landmarks)
        {
            long dx = x - lm.X, dy = y - lm.Y; long rad = lm.Radius + 40;
            if (dx * dx + dy * dy <= rad * rad) return true;
        }
        return false;
    }

    /// <summary>SHA-256 over the placed harbours (null counts as none): the <c>harbours</c> golden line and the save check.</summary>
    public static string ComputeHash(IReadOnlyList<PlacedHarbour>? list)
    {
        using var h = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var b8 = new byte[8];
        void L(long v) { System.Buffers.Binary.BinaryPrimitives.WriteInt64LittleEndian(b8, v); h.AppendData(b8); }
        L(list?.Count ?? 0);
        foreach (var p in list ?? []) { L(p.Index); L(p.Settlement); L(p.X); L(p.Y); L(p.Turns); L(p.Modules); L(p.Stone ? 1 : 0); L(p.WarehouseX); L(p.WarehouseY); }
        return Convert.ToHexString(h.GetHashAndReset());
    }
}
