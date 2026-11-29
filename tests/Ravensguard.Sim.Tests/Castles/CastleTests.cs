using Ravensguard.Sim.Building;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Tests.Landmarks;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Chunks;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Tests.Castles;

/// <summary>P8-LV-4 (docs/specs/phase8/23-scale-audit-and-castles.md): the placer, the layout, the stamped chunks, the barns and the version.</summary>
public class CastleTests(ITestOutputHelper output)
{
    private static (TestWorld W, IReadOnlyList<PlacedCastle> Castles) World(ulong seed = 1) { var w = TestWorld.Get(seed); return (w, w.Region.Castles!); }

    /// <summary>A private copy of a test world's region at other settings (the shared worlds are hash-guarded and never mutated).</summary>
    private static RegionData Copy(TestWorld w, Action<RegionSettings> set)
    {
        var rs = RegionSettings.LoadDefaults(w.ContentDir); rs.Seed = w.Seed; set(rs);
        return RegionGenerator.Generate(w.Continent, w.History, w.Pick.CellX, w.Pick.CellY, rs);
    }

    [Fact]
    public void LV4_1_ANewWorldHasCastlesAtGreatSeats_AndAVersionZeroWorldHasNone_WithTheRegionHashUntouched()
    {
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var (w, castles) = World(seed);
            Assert.InRange(castles.Count, 1, CastlePlacer.MaxPerRegion);
            foreach (var c in castles)
            {
                var seat = w.Region.Settlements[c.Settlement];
                var fief = w.Region.Fiefs[c.Fief];
                Assert.Equal(c.Settlement, fief.SeatSettlement);
                Assert.True(fief.Pop >= CastlePlacer.GreatFiefPop || c.Tier == 4, $"{seat.Name}'s fief holds {fief.Pop}");
                Assert.InRange(c.Tier, 3, 4);
                Assert.Equal(PlacedCastle.IndexBase + c.Index, c.Curtain.Index);
                Assert.Single(c.Curtain.Gates);
                var b = c.Curtain.Box; Assert.True(b.X0 >= 18 && b.Y0 >= 18 && b.X1 < RegionData.Meters - 18 && b.Y1 < RegionData.Meters - 18);
                output.WriteLine($"seed {seed}: castle {c.Index} at {seat.Name} ({seat.Class}, fief pop {fief.Pop}) tier {c.Tier}, gate {c.Gate}, bailey {c.Length} x {c.Depth} m at {c.Curtain.X0},{c.Curtain.Y0}, {Math.Sqrt(Math.Pow(seat.CenterX - (c.Curtain.X0 + c.Curtain.X1) / 2.0, 2) + Math.Pow(seat.CenterY - (c.Curtain.Y0 + c.Curtain.Y1) / 2.0, 2)):F0} m from the seat, sacked {c.Curtain.BlowEvent != 0}");
            }
            // no two castles share ground and none meets a town circuit
            for (int i = 0; i < castles.Count; i++)
            {
                foreach (var t in w.Region.TownWalls!) Assert.False(Overlap(castles[i].Curtain.Box, t.Box), $"castle {i} meets the circuit of town {t.Settlement}");
                for (int j = i + 1; j < castles.Count; j++) Assert.False(Overlap(castles[i].Curtain.Box, castles[j].Curtain.Box));
            }
            // version 0: the same region without castles, the same region hash; the placer is pure
            var r0 = Copy(w, rs => rs.Castles = 0);
            Assert.Empty(r0.Castles ?? []);
            Assert.Equal(w.Region.ComputeHash(), r0.ComputeHash());
            Assert.Equal(TownWallPlacer.ComputeHash(w.Region.TownWalls), TownWallPlacer.ComputeHash(r0.TownWalls));
            var r1 = Copy(w, _ => { });
            Assert.Equal(CastlePlacer.ComputeHash(castles), CastlePlacer.ComputeHash(r1.Castles));
            Assert.NotEqual(CastlePlacer.ComputeHash(castles), CastlePlacer.ComputeHash(r0.Castles));
        }
    }

    private static bool Overlap((int X0, int Y0, int X1, int Y1) a, (int X0, int Y0, int X1, int Y1) b) => a.X0 <= b.X1 && b.X0 <= a.X1 && a.Y0 <= b.Y1 && b.Y0 <= a.Y1;

    [Fact]
    public void LV4_2_TheBaileyHoldsKeepHallChapelStablesAndWell_InsideTheCurtain_ClearOfEachOtherAndTheLane()
    {
        var lib = BuildingLibrary.FromDatabase(TestWorld.Get(1).Content);
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var (w, castles) = World(seed);
            foreach (var c in castles)
            {
                var bs = CastleLayout.Of(c); var (x0, y0, x1, y1) = c.Bailey;
                Assert.Equal(["keep", "castle_hall", "chapel", "castle_stables", "well_house"], bs.Select(b => b.Blueprint));
                var lane = CastleLayout.Lane(c);
                for (int i = 0; i < bs.Count; i++)
                {
                    var b = bs[i];
                    Assert.True(b.X >= x0 + 3 && b.Y >= y0 + 3 && b.X + b.W - 1 <= x1 - 3 && b.Y + b.H - 1 <= y1 - 3, $"{b.Blueprint} is not inside the bailey of castle {c.Index} ({c.Gate})");
                    Assert.False(b.X <= lane.X + lane.W - 1 && lane.X <= b.X + b.W - 1 && b.Y <= lane.Y + lane.H - 1 && lane.Y <= b.Y + b.H - 1, $"{b.Blueprint} stands in the gate lane");
                    for (int j = i + 1; j < bs.Count; j++) Assert.False(b.X < bs[j].X + bs[j].W + 1 && bs[j].X < b.X + b.W + 1 && b.Y < bs[j].Y + bs[j].H + 1 && bs[j].Y < b.Y + b.H + 1, $"{b.Blueprint} meets {bs[j].Blueprint}");
                    var bp = lib.Blueprints.First(e => e.Def.Id == b.Blueprint);
                    int pw = bp.Def.Rows.Max(r => r.Length), ph = bp.Def.Rows.Count;
                    Assert.True((b.W, b.H) == (pw, ph) || (b.W, b.H) == (ph, pw), $"{b.Blueprint}: layout {b.W}x{b.H}, plan {pw}x{ph}");
                    Assert.Equal(CastleLayout.Sizes[b.Blueprint], (pw, ph));
                }
            }
        }
    }

    [Fact]
    public void LV4_3_TheStampedChunksHoldTheGateTheKeepAndTheBailey_AndAnOldWorldHoldsNone()
    {
        var (w, castles) = World(1);
        var pop = Populator.Populate(w.Region, w.History, w.Content);
        var gen = ChunkGenerator.For(w.Region, pop, w.Content);
        var pal = gen.Palette;
        var old = Copy(w, rs => rs.Castles = 0); var oldGen = ChunkGenerator.For(old, Populator.Populate(old, w.History, w.Content), w.Content);
        foreach (var c in castles)
        {
            // the gate cell: a gate piece (or rubble where a sack ruined it)
            var g = c.Curtain.Gates[0]; var (gx, gy) = c.Curtain.Cell(g.Side, g.A, 3);
            string? Piece(ChunkGenerator gg, int x, int y, int z = 0)
            {
                var ch = gg.GenerateLevels(x / 32, y / 32);
                return ch.Levels.TryGetValue(z, out var cc) && cc != null ? gg.Palette.Id(TileCode.Structure(cc.Tiles.GetValueOrDefault((y % 32) * 32 + x % 32))) : null;
            }
            var gate = Piece(gen, gx, gy);
            output.WriteLine($"castle {c.Index} gate cell {gx},{gy}: {gate}; old world: {Piece(oldGen, gx, gy)}");
            Assert.True(gate is "gate_wood" or "gate_iron" or "rubble_timber" or "rubble_stone", $"the gate cell holds {gate}");
            Assert.NotEqual(gate, Piece(oldGen, gx, gy));
            // the keep's wall: the keep's corner cell is stone (a ruin of the whole building is not drawn: only the curtain ruins)
            var keep = CastleLayout.Of(c)[0];
            Assert.True(Piece(gen, keep.X + 1, keep.Y + keep.H / 2) is { } ks && (ks.StartsWith("wall") || ks.StartsWith("door") || ks.StartsWith("window") || ks.Contains("floor")), $"the keep's cell holds {Piece(gen, keep.X + 1, keep.Y + keep.H / 2)}");
            // the upper storeys of the keep are there too
            var kch = gen.GenerateLevels((keep.X + 4) / 32, (keep.Y + 4) / 32);
            Assert.True(kch.Levels.Keys.Any(z => z > 0), "the keep has upper storeys");
        }
    }

    [Fact]
    public void LV4_4_TheCurtainsUnitsNeverShareACell_AndTheRuinComesFromTheSeatsHistory()
    {
        foreach (ulong seed in new ulong[] { 1, 1234 })
        {
            var (w, castles) = World(seed);
            foreach (var c in castles)
            {
                var seen = new HashSet<(int, int, int)>();
                foreach (var u in TownWallUnits.All(c.Curtain))
                {
                    var g = TownWallGrids.Grid(c.Curtain, u, c.Tier); if (g == null) continue;
                    var (bx, by, bw, _) = TownWallUnits.BoxOf(c.Curtain, u);
                    foreach (var (z, lv) in g.Levels)
                        for (int i = 0; i < lv.Structure.Length; i++)
                            if (lv.Structure[i] != null) Assert.True(seen.Add((bx + i % bw, by + i / bw, z)), $"castle {c.Index} unit {u.Kind} overlaps at {bx + i % bw},{by + i / bw}");
                }
                var states = TownWallUnits.All(c.Curtain).Select(u => TownWallUnits.StateOf(c.Curtain, w.Region.Seed, u)).ToList();
                if (c.Curtain.BlowEvent == 0) Assert.All(states, s => Assert.Equal(UnitState.Intact, s));
                else Assert.Contains(w.History.Chronicle.All, e => e.Id.Value == c.Curtain.BlowEvent && e.TypeId == "settlement_sacked");
                // the curtain is a stone ring: tier 3 or 4 reads back from what is generated
                var map = TownWallTiers.GeneratedMap(c.Curtain, w.Region.Seed);
                if (c.Curtain.BlowEvent == 0) Assert.Equal(c.Tier, TownWallTiers.Recognise(c.Curtain, (x, y) => map.GetValueOrDefault(TownWallTiers.Pack(x, y))));
            }
        }
    }

    [Theory, InlineData(1UL), InlineData(1234UL)]
    public void LV4_5_TheBarnAtBarnScaleOneIsOneOfTheLargerPlans_AndAtZeroTheOldBarn(ulong seed)
    {
        var w = TestWorld.Get(seed);
        var pop = Populator.Populate(w.Region, w.History, w.Content);
        var gen = ChunkGenerator.For(w.Region, pop, w.Content);
        var old = Copy(w, rs => rs.BarnScale = 0); var oldGen = ChunkGenerator.For(old, Populator.Populate(old, w.History, w.Content), w.Content);
        Assert.Equal(w.Region.ComputeHash(), old.ComputeHash());
        int seen = 0;
        for (int s = 0; s < w.Region.Settlements.Count; s++)
            foreach (var lot in w.Region.Settlements[s].Plan.Lots.Where(l => l.Use == LotUse.Barn))
            {
                var st = gen.StampOf(s, lot.Index); var os = oldGen.StampOf(s, lot.Index);
                Assert.NotNull(st); Assert.NotNull(os);
                Assert.Equal("barn", os!.Blueprint);
                Assert.Equal(gen.BarnPlan(s), st!.Blueprint);
                Assert.True(Math.Max(st.W, st.H) >= 15 && Math.Max(st.W, st.H) <= 40, $"{st.Blueprint} is {st.W} x {st.H}");
                Assert.True(Math.Max(st.W, st.H) > Math.Max(os.W, os.H));
                Assert.True(st.Fits, $"{st.Blueprint} does not fit its lot at {w.Region.Settlements[s].Name}");
                output.WriteLine($"{w.Region.Settlements[s].Name} ({w.Region.Settlements[s].Class}, pop {w.Region.Settlements[s].TargetPop}): {st.Blueprint} {st.W} x {st.H} fits {st.Fits}, was {os.W} x {os.H}");
                seen++;
            }
        Assert.True(seen > 0, "the embark region has barn lots");
    }

    [Fact]
    public void LV4_8_TheSiegeWorldSeesACastleAsATownWall_AndTheTownsOwnWallComesFirst()
    {
        var w = TestWorld.Get(1234);
        // a private region with the castles and no town circuits: the castle seat's walls are the castle's
        var bare = Copy(w, rs => rs.TownWalls = 0);
        Assert.NotEmpty(bare.Castles!);
        var pop = Populator.Populate(bare, w.History, w.Content);
        var gen = ChunkGenerator.For(bare, pop, w.Content);
        var store = new Ravensguard.Sim.Save.ChunkStore();
        var walls = new WallWorld(store, w.Content, w.Seed);
        var tww = new TownWallWalls(walls, bare, gen);
        var c = bare.Castles![0];
        Assert.Null(tww.Circuit(c.Settlement));
        Assert.Same(c.Curtain, tww.Defence(c.Settlement));
        Assert.Equal(c.Tier, tww.TierOf(c.Curtain));                                         // what stands is what was generated
        var sw = tww.Of(c.Settlement); Assert.NotNull(sw);
        Assert.False(sw!.Timber);
        Assert.InRange(sw.LayYMm / 1000, c.Curtain.Y0 - 90, c.Curtain.Y0 - 30);               // the camp lies before the north face
        // nobody has been there: preparing puts the north face's chunks in the store, and a blow damages a real cell
        int ax = (int)(sw.AimXMm / 1000), ay = (int)(sw.AimYMm / 1000);
        Assert.False(sw.World.Visited(ax, ay));
        tww.Prepare(c.Settlement);
        Assert.True(sw.World.Visited(ax, ay));
        var cell = sw.World.HpAt(ax, ay, 0); Assert.NotNull(cell);
        output.WriteLine($"castle at {bare.Settlements[c.Settlement].Name}: aim {ax},{ay} {cell!.Value.Piece} {cell.Value.Hp}/{cell.Value.Max}");
        Assert.Equal(WallBlowKind.Damaged, sw.World.Strike(ax, ay, 0, 2_500, 100, default, "ch_note_sg_stone").Kind);
        // a place with no castle and no circuit has no walls
        Assert.Null(tww.Of(bare.Settlements.Select((s, i) => (s, i)).First(t => t.s.Class == SettlementClass.Farmstead).i));
        // with a town circuit as well, the town's wall is the first line while any tier of it stands
        var both = w.Region; var tw0 = both.TownWalls!.FirstOrDefault(t => both.Castles!.Any(cc => cc.Settlement == t.Settlement));
        Assert.NotNull(tw0);
        var gen2 = ChunkGenerator.For(both, Populator.Populate(both, w.History, w.Content), w.Content);
        var tww2 = new TownWallWalls(new WallWorld(new Ravensguard.Sim.Save.ChunkStore(), w.Content, w.Seed), both, gen2);
        Assert.Same(tw0, tww2.Defence(tw0!.Settlement));
        Assert.NotNull(tww2.CastleCurtain(tw0.Settlement));
    }
}
