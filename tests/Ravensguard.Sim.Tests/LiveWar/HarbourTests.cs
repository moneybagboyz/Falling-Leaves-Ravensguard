using Ravensguard.Content;
using Ravensguard.Sim.Building;
using Ravensguard.Sim.Tests.Economy;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5 (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH1 to LH10, the harbour.</summary>
public class HarbourTests
{
    private static ContentDatabase Db => EconFixture.Content;
    private static readonly Lazy<BuildingLibrary> LibLazy = new(() => BuildingLibrary.FromDatabase(Db));
    private static BuildingLibrary Lib => LibLazy.Value;

    private static BuildingGrid Dry(BuildingGrid g) => new(g.Id, g.Width, g.Height, g.Rooms, g.Levels.Values.Select(l => l.Clone()));

    /// <summary>A quay plan loaded at (ox, oy) with water on every cell south of its last row (when <paramref name="water"/>).</summary>
    private static RoomWorld Quays(bool water, params (string Plan, int Ox, int Oy)[] at)
    {
        var w = Lib.NewWorld();
        int bottom = at.Max(a => a.Oy + Lib.Grid(a.Plan).Height);
        if (water) w.WaterAt = (x, y) => y >= bottom;                          // (a plan's own water side also puts water beyond it)
        foreach (var (plan, ox, oy) in at) w.LoadBlueprint(water ? Lib.Grid(plan) : Dry(Lib.Grid(plan)), ox, oy, roofed: false);
        return w;
    }

    // ---------------------------------------------------------------- LH1

    [Fact]
    public void LH1_AQuay_IsAHarbour_ByBothDetectors_OnlyWithWaterBeyondItsSouthSide()
    {
        foreach (var plan in new[] { "harbour_quay", "harbour_quay_crane" })
        {
            var wet = Quays(true, (plan, 0, 0));
            var h = Assert.Single(wet.Rooms, r => r.Primary?.Id == "harbour");
            Assert.Equal(144, h.Area); Assert.Equal(24, h.Shape.WaterEdge);
            Assert.Equal(plan == "harbour_quay_crane", h.Tags.GetValueOrDefault("crane") == 1);
            // the plan detector (v1): the cells beyond the plan's water side are water
            Assert.Contains(Lib.Detector.Detect(Lib.Grid(plan)), r => r.Primary?.Id == "harbour");
            // no water: it is a quay and nothing more
            Assert.DoesNotContain(Quays(false, (plan, 0, 0)).Rooms, r => r.Primary?.Id == "harbour");
        }
        // a plan with no water side is not a harbour to the plan detector either
        var g0 = Lib.Grid("harbour_quay"); var dry = new BuildingGrid(g0.Id, g0.Width, g0.Height, g0.Rooms, g0.Levels.Values.Select(l => l.Clone()));
        Assert.Null(dry.WaterSide); Assert.DoesNotContain(Lib.Detector.Detect(dry), r => r.Primary?.Id == "harbour");
        // the water side turns with the plan
        Assert.Equal("w", Lib.Grid("harbour_quay").Rotate90().WaterSide); Assert.Equal("s", Lib.Grid("harbour_quay").MirrorX().WaterSide);
        Assert.Contains(Lib.Detector.Detect(Lib.Grid("harbour_quay").Rotate90()), r => r.Primary?.Id == "harbour");
    }

    [Fact]
    public void LH1_TwoModulesSideBySide_AreOneRoom_WithTwoMoorings()
    {
        var w = Quays(true, ("harbour_quay", 0, 0), ("harbour_quay", 24, 0));
        var h = Assert.Single(w.Rooms, r => r.Primary?.Id == "harbour");
        Assert.Equal(288, h.Area); Assert.Equal(48, h.Shape.WaterEdge); Assert.Equal(4, h.Tags["mooring_post"]);
        Assert.Equal(2, Ravensguard.Sim.Naval.HarbourBook.MooringCount(h));
        Assert.Equal(1, Ravensguard.Sim.Naval.HarbourBook.MooringCount(Quays(true, ("harbour_quay", 0, 0)).Rooms.Single(r => r.Primary?.Id == "harbour")));
    }

    [Fact]
    public void TheWarehousePlan_ReadsAsAWarehouse_AndTheLibraryListsTheHarbourGroup()
    {
        var w = Lib.NewWorld(); w.LoadBlueprint(Lib.Grid("warehouse_timber"), 0, 0, roofed: true);
        var wh = Assert.Single(w.Rooms, r => r.Primary?.Id == "warehouse");
        Assert.Equal(68, wh.Area);                                                               // the interior of 70 less the two posts that carry the roof (P8-LW-5b)
        var lib = Ravensguard.Sim.Construction.PlanLibrary.For(Db);
        var ids = lib.All.Where(p => p.Kinds.Contains(Ravensguard.Sim.Construction.PlanPurpose.Harbour)).Select(p => p.Id).ToList();
        Assert.Equal(["harbour_quay", "harbour_quay_crane", "warehouse_timber"], ids);
        Assert.All(ids, id => Assert.True(lib.All.Single(p => p.Id == id).ForCulture("any")));
        var issues = new List<BlueprintIssue>();
        foreach (var id in ids) { Assert.NotNull(Lib.Parse(Lib.Entry(id), issues)); }
        Assert.Empty(issues);
    }
}
