using Ravensguard.Sim.Building;

namespace Ravensguard.Sim.WorldGen.Region;

/// <summary>
/// P8-TW-1 (town walls 4): the cells of a wall unit as a <see cref="BuildingGrid"/>, built in code from existing pieces. The chunk generator stamps these grids and the lords' contracts place the very same ones
/// (<c>ConstructionWorld.PlacePlanGrid</c>), so what is generated and what is built are one thing. Ground level is z 0; the wall-walk, parapets and platforms are z 1.
/// </summary>
public static class TownWallGrids
{
    public const string Palisade = "palisade", GateWood = "gate_wood", GateIron = "gate_iron", WallStone = "wall_stone", Crenel = "wall_crenellated", WallTimber = "wall_timber", Walk = "floor_wall_walk",
        FloorPlank = "floor_plank", FloorFlag = "floor_flagstone", Door = "door_wood", Ladder = "ladder", Trapdoor = "trapdoor", StairsUp = "stairs_up", StairsDown = "stairs_down", Ditch = "ditch_shallow",
        RubbleStone = "rubble_stone", RubbleTimber = "rubble_timber", MountSpringald = "mount_springald", MountCrossbow = "mount_great_crossbow", MountTraction = "mount_traction_trebuchet";

    /// <summary>Whether a piece is one a ruin turns to rubble, and which rubble.</summary>
    public static string? RubbleOf(string? piece) => piece switch
    {
        Palisade or GateWood or GateIron or WallTimber => RubbleTimber,
        WallStone or Crenel => RubbleStone,
        _ => null,
    };

    /// <summary>The grid of a unit at a state, for a circuit of <paramref name="tier"/> (the gates are iron from tier 4); null when the unit has no cells.</summary>
    public static BuildingGrid? Grid(PlacedTownWall w, WallUnit u, int tier, UnitState state = UnitState.Intact)
    {
        var (bx, by, bw, bh) = TownWallUnits.BoxOf(w, u);
        var levels = new SortedDictionary<int, BuildingLevel>();
        BuildingLevel L(int z) { if (!levels.TryGetValue(z, out var l)) levels[z] = l = new BuildingLevel(z, bw, bh); return l; }
        void Put(int z, int a, int d, string? s, string? f = null)
        {
            var (x, y) = w.Cell(u.Side, a, d); x -= bx; y -= by;
            if ((uint)x >= (uint)bw || (uint)y >= (uint)bh) return;
            var l = L(z); int i = l.Idx(x, y);
            if (s != null) l.Structure[i] = s;
            if (f != null) l.Fixture[i] = f;
        }
        int mid = u.Mid;
        switch (u.Kind)
        {
            case UnitKind.Ditch:
                for (int a = u.A0; a <= u.A1; a++) for (int d = u.D0; d <= u.D1; d++) Put(0, a, d, Ditch);
                break;
            case UnitKind.PalisadeRun:
                for (int a = u.A0; a <= u.A1; a++) Put(0, a, 0, Palisade);
                break;
            case UnitKind.PalisadeGate:
                for (int a = u.A0; a <= u.A1; a++) Put(0, a, 0, GateWood);
                break;
            case UnitKind.TimberTower:
                for (int a = u.A0; a <= u.A1; a++)
                    for (int d = u.D0; d <= u.D1; d++)
                    {
                        bool ring = a == u.A0 || a == u.A1 || d == u.D0 || d == u.D1;
                        Put(0, a, d, ring ? WallTimber : FloorPlank);
                        Put(1, a, d, d == u.D1 ? Palisade : Walk);
                    }
                Put(0, mid, u.D0, Door); Put(0, mid, u.D0 + 2, Ladder); Put(1, mid, u.D0 + 2, Trapdoor);
                break;
            case UnitKind.Gatehouse:
                for (int a = u.A0; a <= u.A1; a++)
                {
                    if (a > u.A0 + 2 && a < u.A1 - 2) continue;                                  // the passage
                    for (int d = u.D0; d <= u.D1; d++) { Put(0, a, d, WallStone); Put(1, a, d, Walk); }
                }
                break;
            case UnitKind.StoneRun:
                for (int a = u.A0; a <= u.A1; a++)
                {
                    for (int d = 2; d <= 4; d++) Put(0, a, d, WallStone);
                    Put(1, a, 2, Walk); Put(1, a, 3, Walk); Put(1, a, 4, Crenel);
                }
                if (u.A1 - u.A0 >= 11) { Put(0, mid, 1, StairsUp); Put(1, mid, 1, StairsDown); }      // the stair to the wall-walk, as the wall segment blueprint has it
                break;
            case UnitKind.StoneTower:
            {
                for (int a = u.A0; a <= u.A1; a++)
                    for (int d = u.D0; d <= u.D1; d++)
                    {
                        bool ring = a == u.A0 || a == u.A1 || d == u.D0 || d == u.D1;
                        Put(0, a, d, ring ? WallStone : FloorFlag);
                        string walk = Walk;
                        if (ring && Parapet(w, u, a, d)) walk = Crenel;
                        Put(1, a, d, walk);
                    }
                Put(1, mid, (u.D0 + u.D1) / 2, null, u.Corner ? MountTraction : MountSpringald);
                break;
            }
            case UnitKind.StoneGate:
                for (int a = u.A0; a <= u.A1; a++)
                {
                    bool flank = a <= u.A0 + 2 || a >= u.A1 - 2;
                    for (int d = u.D0; d <= u.D1; d++)
                    {
                        if (flank) { Put(0, a, d, WallStone); Put(1, a, d, d == u.D1 ? Crenel : Walk); }
                        else if (d == 3) Put(0, a, d, tier >= 4 ? GateIron : GateWood);
                    }
                }
                Put(1, u.A0 + 1, 3, null, MountCrossbow);
                break;
            case UnitKind.Barbican:
                for (int a = u.A0; a <= u.A1; a++)
                {
                    bool lateral = a <= u.A0 + 2 || a >= u.A1 - 2, gate = a >= mid - 1 && a <= mid + 1;
                    for (int d = u.D0; d <= u.D1; d++)
                    {
                        bool front = d == u.D0 || d == u.D1;
                        if (lateral || (front && !gate)) { Put(0, a, d, WallStone); Put(1, a, d, front || a == u.A0 || a == u.A1 ? Crenel : Walk); }
                        else if (front && gate) Put(0, a, d, GateIron);
                    }
                }
                break;
        }
        if (state != UnitState.Intact) Ruin(levels, u, state, w, bw);
        return levels.Count == 0 ? null : new BuildingGrid($"tw{w.Index}_{u.Index}", bw, bh, new Dictionary<char, string>(), levels.Values) { OpenAir = true };
    }

    /// <summary>A parapet cell of a tower's top: one whose neighbour outside the tower is neither inside the circuit nor the curtain's walk.</summary>
    private static bool Parapet(PlacedTownWall w, WallUnit u, int a, int d)
    {
        bool Out(int na, int nd)
        {
            if (na >= u.A0 && na <= u.A1 && nd >= u.D0 && nd <= u.D1) return false;                // still in the tower
            var (x, y) = w.Cell(u.Side, na, nd);
            if (x >= w.X0 && x <= w.X1 && y >= w.Y0 && y <= w.Y1) return false;                      // inside the circuit
            return !TownWallUnits.IsCurtainCell(w, x, y);
        }
        return Out(a - 1, d) || Out(a + 1, d) || Out(a, d - 1) || Out(a, d + 1);
    }

    /// <summary>Ruin: every wall cell of a ruined unit is rubble and everything above it is gone; a breached run loses the five cells at its middle.</summary>
    private static void Ruin(SortedDictionary<int, BuildingLevel> levels, WallUnit u, UnitState state, PlacedTownWall w, int bw)
    {
        var g0 = levels.GetValueOrDefault(0); if (g0 == null) return;
        var (bx, by, _, _) = TownWallUnits.BoxOf(w, u);
        for (int i = 0; i < g0.Structure.Length; i++)
        {
            bool hit = state == UnitState.Ruined;
            if (!hit)
            {
                int x = bx + i % bw, y = by + i / bw;
                for (int a = u.Mid - 2; a <= u.Mid + 2 && !hit; a++) for (int d = u.D0; d <= u.D1 && !hit; d++) { var (cx, cy) = w.Cell(u.Side, a, d); hit = cx == x && cy == y; }
            }
            if (!hit) continue;
            g0.Structure[i] = RubbleOf(g0.Structure[i]);
            g0.Fixture[i] = null;
            foreach (var z in levels.Keys.Where(z => z > 0).ToList()) { levels[z].Structure[i] = null; levels[z].Fixture[i] = null; }
        }
        foreach (var z in levels.Keys.Where(z => levels[z].Structure.All(s => s == null) && levels[z].Fixture.All(s => s == null)).ToList()) levels.Remove(z);
    }
}
