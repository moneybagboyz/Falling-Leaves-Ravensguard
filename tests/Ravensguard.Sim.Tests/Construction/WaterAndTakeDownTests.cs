using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Tests.Economy;

namespace Ravensguard.Sim.Tests.Construction;

/// <summary>P8-MD-2 (modding 3.4, 3.5): MD-9 the general water check of the plan fitter, MD-10 taking down a generated building.</summary>
public class WaterAndTakeDownTests
{
    private const long T0 = ConstructionRig.Day10;

    private static ConstructionRig WorldWithRiverAt(int riverY)
    {
        var r = ConstructionRig.Make();
        r.W.LotAt = (x, y) => new FitLot(500, 300, 22, 18, 0);
        // a river along a line of metres: squared distance to it within the reach asked for
        r.W.WaterNear = (x, y, reach) => { long dy = Math.Abs(y - riverY), d = dy * dy; return d <= (long)reach * reach ? d : long.MaxValue; };
        return r;
    }

    [Fact]
    public void MD9_ATanneryPlot200MFromWater_IsRefusedWithTheReason_AndAt20MIsAccepted()
    {
        var g = PlanLibrary.For(EconFixture.Content).Grid("tannery")!;
        Assert.Equal(100, PlanLibrary.For(EconFixture.Content).Get("tannery")!.Entry.Def.WaterM);        // the plan's own water_m
        var far = WorldWithRiverAt(300 + 200);
        var (no, _) = far.W.FitPlan(g, 510, 308, -1, 0, "tannery");
        Assert.False(no.Ok);
        Assert.Equal("cn_fit_water", no.Key);
        Assert.Equal(100, no.Args[0]); Assert.InRange((int)no.Args[1], 180, 220);
        // placing it by hand there is refused the same way
        var tg = g.Transform(0, false);
        var placed = far.W.PlacePlanGrid(far.Hero, PurseKind.Person, -1, tg, "tannery", 505, 303, T0);
        Assert.False(placed.Ok); Assert.Equal("cn_fit_water", placed.Key);
        Assert.Empty(far.W.Book.Ghosts);

        var near = WorldWithRiverAt(300 + 20);
        var (yes, _) = near.W.FitPlan(g, 510, 308, -1, 0, "tannery");
        Assert.True(yes.Ok, yes.Key);
        var okPlaced = near.W.PlacePlanGrid(near.Hero, PurseKind.Person, -1, tg, "tannery", 505, 303, T0);
        Assert.DoesNotContain(okPlaced.Key, new[] { "cn_fit_water", "cn_fit_no_water" });                // the water is near enough: whatever the placement says, it is not the water (the loft's wattle walls may not carry it)

        // no water known at all (a plan placed where no river is within reach): the reason says none is near
        var none = ConstructionRig.Make();
        none.W.LotAt = (x, y) => new FitLot(500, 300, 22, 18, 0);
        none.W.WaterNear = (x, y, reach) => long.MaxValue;
        Assert.Equal("cn_fit_no_water", none.W.FitPlan(g, 510, 308, -1, 0, "tannery").Fit.Key);
        // a plan that needs none is never asked, and a world that knows no water does not ask either
        var cottage = PlanLibrary.For(EconFixture.Content).Grid("peasant_cottage")!;
        Assert.True(far.W.FitPlan(cottage, 510, 308, -1, 0, "peasant_cottage").Fit.Ok);
        Assert.True(ConstructionRig.Make().W.PlanWaterOf(100) == null);
    }

    [Fact]
    public void MD9_AWell_NeedsWaterToo_FromTheRulesNotThePlan_AndTheIntegerRootIsExact()
    {
        var lib = PlanLibrary.For(EconFixture.Content);
        var well = lib.Grid("well_house")!;
        var far = WorldWithRiverAt(300 + 1000);
        Assert.Null(lib.Get("well_house")!.Entry.Def.WaterM);
        Assert.Equal(200, far.W.WaterNeedM(well, "well_house"));
        Assert.Equal("cn_fit_no_water", far.W.FitPlan(well, 510, 308, -1, 0, "well_house").Fit.Key);        // a river 1000 m off is beyond the reach asked for (4 x 200 m)
        Assert.Equal("cn_fit_water", WorldWithRiverAt(300 + 500).W.FitPlan(well, 510, 308, -1, 0, "well_house").Fit.Key);
        Assert.True(WorldWithRiverAt(300 + 120).W.FitPlan(well, 510, 308, -1, 0, "well_house").Fit.Ok);
        for (long v = 0; v < 5000; v += 7) { int r = PlanFitter.ISqrt(v); Assert.True((long)r * r <= v && (long)(r + 1) * (r + 1) > v, v.ToString()); }
        Assert.Equal(46_340, PlanFitter.ISqrt(2_147_395_600L)); Assert.Equal(1_000_000, PlanFitter.ISqrt(1_000_000_000_000L));
    }

    [Fact]
    public void MD10_AGeneratedCottageTakenDown_ReturnsItsMaterialsLessSalvage_MassExact_AndTheLotIsFree()
    {
        var r = ConstructionRig.Make();
        // a generated cottage: timber walls round a plank floor, 6 x 5 m, as the chunk store holds it
        var standing = new Dictionary<(int, int), (string? S, string? F)>();
        for (int y = 700; y < 705; y++)
            for (int x = 700; x < 706; x++)
                standing[(x, y)] = (x is 700 or 705 || y is 700 or 704 ? "wall_timber" : "floor_plank", null);
        standing[(702, 702)] = ("floor_plank", "bed");
        r.W.StandingPieces = (x, y, z) => z == 0 && standing.TryGetValue((x, y), out var p) ? p : (null, null);
        r.W.Standing = (x, y, z) => z == 0 && standing.TryGetValue((x, y), out var p) && p.S != null;
        r.W.Tiles = new Sink(standing);
        var costs = r.W.Costs;
        long salvaged = 0, total = 0;
        var wantPile = new SortedDictionary<string, long>(); var wantAll = new SortedDictionary<string, long>();
        foreach (var (_, p) in standing)
            foreach (var piece in new[] { p.S, p.F })
            {
                if (piece == null) continue;
                foreach (var (good, grams) in costs[piece].Materials)
                {
                    long keep = grams * costs[piece].SalvagePm / 1000;
                    wantPile[good] = wantPile.GetValueOrDefault(good) + keep; wantAll[good] = wantAll.GetValueOrDefault(good) + grams; salvaged += keep; total += grams;
                }
            }
        Assert.InRange(salvaged, 1, total - 1);                                                         // some is kept, some is lost

        Assert.False(r.W.GroundTakes(702, 702));                                                       // the generated cottage holds the lot
        var dc = r.W.DeconstructRect(r.Hero, PurseKind.Person, -1, 698, 698, 707, 707, 0, T0);
        Assert.True(dc.Ok, dc.Key);
        var ghosts = r.W.Book.Ghosts.Values.Where(g => g.Work == GhostWork.Deconstruct).ToList();
        Assert.Equal(30, ghosts.Count);                                                                // 29 structure cells and the bed (the floor under it follows once the bed is gone)
        var site = ghosts[0].Site;
        r.W.Site(site)!.Crew.Clear();
        r.Crew(site, 6);
        long clock = T0;
        for (; clock < T0 + 20 * 86400 && r.W.Book.Ghosts.Values.Any(g => g.Live); clock += 300) r.W.AdvanceTo(clock);
        Assert.Single(r.W.Book.Built.Values);                                                          // the floor that was under the bed: the brush takes it now
        Assert.True(r.W.DeconstructRect(r.Hero, PurseKind.Person, -1, 698, 698, 707, 707, 0, clock).Ok);
        var site2 = r.W.Book.Ghosts.Values.Single(g => g.Live).Site;
        r.W.Site(site2)!.Crew.Clear(); r.Crew(site2, 6);
        for (; clock < T0 + 40 * 86400 && r.W.Book.Ghosts.Values.Any(g => g.Live); clock += 300) r.W.AdvanceTo(clock);
        Assert.DoesNotContain(r.W.Book.Ghosts.Values, g => g.Live);
        Assert.Empty(r.W.Book.Built);

        var gotPile = new SortedDictionary<string, long>(); var gotAll = new SortedDictionary<string, long>();
        foreach (var sid in new[] { site, site2 }.Distinct())
        {
            var pile = r.W.PileOf(r.W.Site(sid)!);
            var rubble = r.Econ.OpenStore(StoreKind.Open, r.W.Site(sid)!.Rubble);
            foreach (var (g, q) in pile.Rows()) { string n = r.Econ.Goods.StringId(g); gotPile[n] = gotPile.GetValueOrDefault(n) + q; gotAll[n] = gotAll.GetValueOrDefault(n) + q; }
            foreach (var (g, q) in rubble.Rows()) { string n = r.Econ.Goods.StringId(g); gotAll[n] = gotAll.GetValueOrDefault(n) + q; }
        }
        Assert.Equal(wantPile.Where(kv => kv.Value > 0), gotPile.Where(kv => kv.Value > 0));            // the salvage share, to the pile
        Assert.Equal(wantAll, gotAll);                                                                 // salvage + rubble = every recorded gram
        r.AssertMass();                                                                                // the ledgers balance
        Assert.Empty(standing);                                                                        // the chunk store holds nothing of it
        Assert.True(r.W.GroundTakes(702, 702));                                                        // the lot is free
    }

    private sealed class Sink(Dictionary<(int, int), (string? S, string? F)> standing) : ITileSink
    {
        public void Set(int x, int y, int z, string? structure, string? fixture)
        {
            if (z != 0) return;
            if (structure == null && fixture == null) standing.Remove((x, y)); else standing[(x, y)] = (structure, fixture);
        }
    }
}
