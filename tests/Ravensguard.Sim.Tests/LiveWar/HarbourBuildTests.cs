using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Land;
using Ravensguard.Sim.Tests.Construction;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5b (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH2, the harbour built by hand.</summary>
public class HarbourBuildTests(ITestOutputHelper output)
{
    private const long T0 = ConstructionRig.Day10;

    /// <summary>A rig with the sea south of y = 1330 and the hero holding x 1290 to 1400 only.</summary>
    private static ConstructionRig Shore()
    {
        var r = ConstructionRig.Make(crowns: 500);
        r.W.WaterAt = (x, y) => y >= 1330 && x >= 1200 && x < 1500;
        r.W.May = (p, hh, act, x, y) => x >= 1290 && x < 1400 ? new MayResult(true, "", default, "") : new MayResult(false, "a stranger", default, "ld_may_theirs");
        return r;
    }

    [Fact]
    public void LH2_APlanWithAWaterSide_IsRefusedWithoutWaterBeyondIt_AndOnLandTheHeroDoesNotHold()
    {
        var r = Shore(); var cw = r.W;
        // land beyond the plan's south side is not all water: refused before anything is placed
        var dry = cw.PlacePlan(r.Hero, PurseKind.Person, -1, "harbour_quay", 1300, 1318, 0, false, T0);
        Assert.False(dry.Ok); Assert.Equal("cn_needs_water_side", dry.Key); Assert.Equal("south", dry.Args[0]);
        Assert.Empty(cw.Book.Ghosts);
        // water only along part of the side is still refused (the strip beyond must be all water)
        cw.WaterAt = (x, y) => y >= 1330 && x >= 1310;
        Assert.Equal("cn_needs_water_side", cw.PlacePlan(r.Hero, PurseKind.Person, -1, "harbour_quay", 1300, 1324, 0, false, T0).Key);
        cw.WaterAt = (x, y) => y >= 1330;
        // the preview of a fitted plan says the same
        var g = cw.Plans().GridWithCellar("harbour_quay", null, null)!;
        Assert.NotNull(cw.WaterSideCheck(g, 1300, 1318)); Assert.Null(cw.WaterSideCheck(g, 1300, 1324));
        // water beyond, but on land that is not his: the land rule refuses it
        var theirs = cw.PlacePlan(r.Hero, PurseKind.Person, -1, "harbour_quay", 1500, 1324, 0, false, T0);
        Assert.False(theirs.Ok);
        // a plan with no water side is not asked for water
        Assert.Null(cw.WaterSideCheck(cw.Plans().GridWithCellar("warehouse_timber", null, null)!, 1300, 1318));
        // the same quay turned to face west wants water along its west side
        var west = g.Transform(1, false); Assert.Equal("w", west.WaterSide);
        Assert.Equal("cn_needs_water_side", cw.WaterSideCheck(west, 1300, 1300)!.Key);
    }

    [Fact]
    public void LH2_OnHisShoreParcel_TheQuayIsBuiltHandsOn_AndItIsAHarbourRoom_WithEveryGramAccountedFor()
    {
        var r = Shore(); var cw = r.W; long t = T0;
        var pr = cw.PlacePlan(r.Hero, PurseKind.Person, -1, "harbour_quay", 1300, 1324, 0, false, t);
        Assert.True(pr.Ok, pr.Key + string.Join(",", pr.Refused.Take(3).Select(x => $"{x.Key}@{x.X},{x.Y},{x.Z}:{x.Piece}")));
        r.StockAll(pr.Site);
        r.Crew(pr.Site, 8, skill: 60);
        int hours = 0;
        for (; hours < 120 * 24 && cw.GhostsOf(pr.Site).Any(); hours++) { t += 3600; cw.AdvanceTo(t); }
        output.WriteLine($"a 24 m quay module built by eight hands in {hours / 24.0:0.0} days");
        Assert.Empty(cw.GhostsOf(pr.Site));
        var harbour = Assert.Single(cw.Rooms.Rooms, x => x.Primary?.Id == "harbour");
        Assert.Equal(24, harbour.Shape.WaterEdge); Assert.Equal(1, Ravensguard.Sim.Naval.HarbourBook.MooringCount(harbour));
        r.AssertMass(); r.AssertCoin();
    }
}
