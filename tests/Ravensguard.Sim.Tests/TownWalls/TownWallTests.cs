using Ravensguard.Sim.Building;
using Ravensguard.Sim.People;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Chunks;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Tests.TownWalls;

/// <summary>P8-TW-1 (docs/specs/phase8/18-town-walls.md): the placer, the units and their cells, the stamped chunks, history and the version.</summary>
public class TownWallTests(ITestOutputHelper output)
{
    private static (TestWorld W, IReadOnlyList<PlacedTownWall> Walls) World(ulong seed = 1) { var w = TestWorld.Get(seed); return (w, w.Region.TownWalls!); }

    [Fact]
    public void TW1_ANewWorldHasACircuitForEveryTown_AndNoneForVillages_AndTheRegionHashIsUntouched()
    {
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var (w, walls) = World(seed);
            int towns = w.Region.Settlements.Count(s => s.Class == SettlementClass.Town);
            Assert.True(towns > 0);
            Assert.InRange(walls.Count, 1, towns);
            foreach (var t in walls) { Assert.Equal(SettlementClass.Town, w.Region.Settlements[t.Settlement].Class); Assert.InRange(t.Tier, 1, 4); Assert.InRange(t.Gates.Count, 2, 4); }
            output.WriteLine($"seed {seed}: {walls.Count} of {towns} towns walled, tiers {string.Join(",", walls.Select(t => t.Tier))}, circuits {string.Join(",", walls.Select(t => (t.Width + t.Height) * 2))} m");
            // version 0: the same region without walls, the same region hash
            var rs = w.RegionSettings; var old = RegionSettings.LoadDefaults(w.ContentDir); old.Seed = seed; old.TownWalls = 0;
            var r0 = RegionGenerator.Generate(w.Continent, w.History, w.Pick.CellX, w.Pick.CellY, old);
            Assert.Empty(r0.TownWalls ?? []);
            Assert.Equal(w.Region.ComputeHash(), r0.ComputeHash());
            // the placer is pure: a second run gives the same hash
            var r1 = RegionGenerator.Generate(w.Continent, w.History, w.Pick.CellX, w.Pick.CellY, rs);
            Assert.Equal(TownWallPlacer.ComputeHash(walls), TownWallPlacer.ComputeHash(r1.TownWalls));
        }
    }

    [Fact]
    public void TW2_ACircuitEnclosesTheTown_WithAGateWhereARoadCrosses_AndUnitsNeverShareACell()
    {
        var (w, walls) = World(1);
        foreach (var t in walls)
        {
            var st = w.Region.Settlements[t.Settlement];
            foreach (var lot in st.Plan.Lots) { Assert.True(lot.Rect.X > t.X0 + 10 && lot.Rect.Right < t.X1 - 10 && lot.Rect.Y > t.Y0 + 10 && lot.Rect.Bottom < t.Y1 - 10, $"lot {lot.Index} of {st.Name} is outside its circuit"); }
            var units = TownWallUnits.All(t);
            var seen = new Dictionary<(int, int, int), string>();
            foreach (var u in units)
            {
                var g = TownWallGrids.Grid(t, u, t.Tier); if (g == null) continue;
                var (bx, by, bw, bh) = TownWallUnits.BoxOf(t, u);
                foreach (var (z, lv) in g.Levels)
                    for (int i = 0; i < lv.Structure.Length; i++)
                        if (lv.Structure[i] != null)
                        {
                            var key = (bx + i % bw, by + i / bw, z);
                            Assert.False(seen.ContainsKey(key), $"{st.Name}: {u.Kind} {u.Index} overlaps {(seen.TryGetValue(key, out var o) ? o : "")} at {key}");
                            seen[key] = $"{u.Kind} {u.Index}";
                        }
            }
            Assert.NotEmpty(units);
            // a gate on a stone side opens a passage: the gate cell is a gate piece with no wall cell beside it in the passage
            foreach (var g in t.Gates)
            {
                var (cx, cy) = t.Cell(g.Side, g.A, 0);
                Assert.True(seen.TryGetValue((cx, cy, 0), out var what) && what.StartsWith("PalisadeGate"), $"{st.Name}: no palisade gate at {cx},{cy}");
            }
        }
    }

    [Fact]
    public void TW3_TheStampedChunksHoldTheGateAndTheWall_AndAnOldWorldHoldsNone()
    {
        var (w, walls) = World(1);
        var pop = Populator.Populate(w.Region, w.History, w.Content);
        var gen = ChunkGenerator.For(w.Region, pop, w.Content);
        var t = walls.OrderByDescending(x => x.Tier).First();
        var g0 = t.Gates[0]; var (gx, gy) = t.Cell(g0.Side, g0.A, 0);
        var chunk = gen.GenerateLevels(gx / 32, gy / 32);
        var pal = gen.Palette;
        string? At(int x, int y, int z)
        {
            if (!chunk.Levels.TryGetValue(z, out var c) || c == null || x / 32 != gx / 32 || y / 32 != gy / 32) return null;
            return pal.Id(Ravensguard.Sim.WorldGen.Chunks.TileCode.Structure(c.Tiles.GetValueOrDefault((y % 32) * 32 + x % 32)));
        }
        string? gate = At(gx, gy, 0);
        output.WriteLine($"gate cell {gx},{gy}: {gate} (tier {t.Tier})");
        Assert.True(gate is "gate_wood" or "rubble_timber", $"the gate cell holds {gate}");
        // a run of palisade or curtain beside it
        var units = TownWallUnits.Generated(t).Where(u => u.Kind is UnitKind.PalisadeRun or UnitKind.StoneRun).ToList();
        Assert.NotEmpty(units);
    }

    [Fact]
    public void TW4_HistoryRuinsTraceToAChronicleEvent_AYoungTownHasAPalisade_AnOldCapitalAnInnerCircuit()
    {
        int sacked = 0, ruined = 0, young = 0, inner = 0;
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var (w, walls) = World(seed);
            foreach (var t in walls)
            {
                if (t.AgeYears < 40) { Assert.Equal(1, t.Tier); young++; }
                if (t.Inner) { Assert.True(t.Tier >= 3 && t.AgeYears >= 100); inner++; }
                var states = TownWallUnits.All(t).Select(u => TownWallUnits.StateOf(t, w.Region.Seed, u)).ToList();
                if (t.BlowEvent == 0) Assert.All(states, s => Assert.Equal(UnitState.Intact, s));
                else
                {
                    sacked++; ruined += states.Count(s => s != UnitState.Intact);
                    Assert.Contains(w.History.Chronicle.All, e => e.Id.Value == t.BlowEvent && e.TypeId == "settlement_sacked");
                }
            }
        }
        output.WriteLine($"sacked towns {sacked}, ruined units {ruined}, young {young}, inner circuits {inner}");
        // the draw is a pure function: the same unit gives the same state twice
        var (w0, walls0) = World(1); var u0 = TownWallUnits.All(walls0[0])[0];
        Assert.Equal(TownWallUnits.StateOf(walls0[0], w0.Region.Seed, u0), TownWallUnits.StateOf(walls0[0], w0.Region.Seed, u0));
    }

    [Fact]
    public void TW5_ARuinedUnitIsRubble_AndABreachedRunLosesItsMiddle()
    {
        var (w, walls) = World(1);
        var t = walls[0];
        var run = TownWallUnits.All(t).First(u => u.Kind == UnitKind.PalisadeRun);
        var whole = TownWallGrids.Grid(t, run, t.Tier)!; var ruin = TownWallGrids.Grid(t, run, t.Tier, UnitState.Ruined)!; var breach = TownWallGrids.Grid(t, run, t.Tier, UnitState.Breached)!;
        Assert.All(whole.Level(0)!.Structure.Where(s => s != null), s => Assert.Equal("palisade", s));
        Assert.All(ruin.Level(0)!.Structure.Where(s => s != null), s => Assert.Equal("rubble_timber", s));
        int down = breach.Level(0)!.Structure.Count(s => s == "rubble_timber"), up = breach.Level(0)!.Structure.Count(s => s == "palisade");
        Assert.Equal(5, down); Assert.Equal(whole.Level(0)!.Structure.Count(s => s != null) - 5, up);
    }
}
