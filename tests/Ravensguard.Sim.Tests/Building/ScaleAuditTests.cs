using Ravensguard.Content;
using Ravensguard.Sim.Building;
using Ravensguard.Sim.Tests.Landmarks;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Building;

/// <summary>
/// P8-LV-4 (docs/reviews/phase-8-scale-audit.md): every building blueprint against a historical footprint. A footprint is the plan's outer size in metres (a cell is a metre): <c>long</c> is its longer side and <c>short</c> the shorter. The ranges are the
/// medieval (11th to 14th century, north-west European) outer sizes of the building type. A new blueprint with no row here, or outside its row, fails; a row is changed only with a reason in the review.
/// </summary>
public class ScaleAuditTests(ITestOutputHelper output)
{
    // id: (longMin, longMax, shortMin, shortMax)
    private static readonly Dictionary<string, (int LMin, int LMax, int SMin, int SMax)> Audit = new()
    {
        // dwellings
        ["hovel"] = (3, 8, 3, 6), ["test_cottage"] = (4, 10, 3, 6), ["peasant_cottage"] = (5, 10, 3, 6), ["cottage_two_room"] = (6, 12, 4, 7), ["cottage_stone"] = (6, 12, 4, 7), ["croft_with_byre"] = (8, 16, 4, 7),
        ["longhouse"] = (12, 32, 4, 8), ["longhouse_poor"] = (12, 30, 4, 6), ["longhouse_hall"] = (14, 32, 6, 10),
        ["burgage_townhouse"] = (8, 16, 4, 9), ["burgage_poor"] = (8, 16, 4, 7), ["burgage_middling"] = (8, 16, 4, 8), ["merchant_house"] = (10, 18, 5, 10),
        ["manor_house_small"] = (10, 24, 7, 12), ["manor_hall"] = (12, 30, 8, 14), ["tower_house"] = (7, 14, 7, 14), ["fortified_manor"] = (16, 40, 12, 30), ["priest_house"] = (7, 14, 5, 9),
        // farm
        ["byre"] = (6, 12, 4, 6), ["sheepfold"] = (8, 30, 6, 16), ["hay_barn"] = (8, 25, 4, 10), ["dovecote"] = (3, 8, 3, 8), ["granary"] = (6, 15, 4, 8),
        ["barn"] = (15, 40, 6, 14), ["barn_farm"] = (15, 25, 7, 12), ["barn_long"] = (20, 40, 9, 14), ["tithe_barn"] = (30, 60, 9, 16),
        // church, civic and defence
        ["chapel"] = (6, 30, 5, 15), ["chapel_wood"] = (6, 20, 4, 10), ["parish_church"] = (15, 45, 7, 20), ["minster_small"] = (30, 70, 15, 35),
        ["market_stalls"] = (10, 40, 6, 20), ["market_hall"] = (12, 35, 8, 16), ["well_house"] = (3, 8, 3, 8), ["inn"] = (12, 30, 8, 16), ["alehouse"] = (6, 14, 4, 8), ["tavern"] = (8, 20, 5, 10),
        ["guardhouse"] = (8, 16, 5, 10), ["gaol"] = (8, 16, 6, 12), ["toll_house"] = (6, 12, 4, 9), ["practice_yard"] = (8, 30, 6, 20),
        ["watch_tower"] = (5, 12, 5, 12), ["town_gate"] = (12, 35, 6, 14), ["wall_segment"] = (10, 30, 3, 8), ["palisade_gate"] = (8, 16, 5, 10),
        ["wall_corner_tower"] = (6, 16, 6, 16),                          // a corner tower is 6 to 12 m across; the plan also holds the two stubs of wall it joins
        ["keep"] = (12, 30, 12, 30),                                     // the small end of the range (a baronial tower keep); the castle's own keep is this plan
        ["castle_hall"] = (12, 35, 8, 14), ["castle_stables"] = (10, 35, 5, 10),
        // trades and industry
        ["smithy"] = (6, 14, 4, 8), ["smithy_house"] = (6, 14, 4, 8), ["bakery"] = (6, 14, 4, 9), ["brewhouse"] = (8, 16, 5, 10), ["tannery"] = (8, 16, 5, 10), ["weavers_shop"] = (6, 14, 4, 9),
        ["carpenter_shop"] = (8, 16, 5, 9), ["cooperage"] = (7, 14, 5, 9), ["pottery"] = (6, 16, 5, 12), ["charcoal_clamp_site"] = (8, 25, 6, 15), ["watermill"] = (8, 18, 6, 10), ["windmill"] = (5, 10, 5, 10),
        ["sawpit"] = (6, 14, 3, 8), ["windmill_post"] = (4, 9, 4, 9), ["saw_shed_frame"] = (6, 14, 4, 8), ["saw_mill_gang"] = (8, 20, 6, 12), ["stamp_mill"] = (6, 16, 5, 10), ["fulling_mill"] = (6, 14, 5, 10),
        ["hammer_mill_small"] = (6, 14, 5, 10), ["furnace_house"] = (6, 14, 6, 14), ["manufactory_hall_smiths"] = (16, 40, 10, 20), ["ropewalk_120"] = (60, 300, 3, 8),
        ["armoury_keep"] = (8, 20, 6, 14), ["barracks_40"] = (14, 40, 8, 16), ["granary_depot"] = (14, 40, 8, 16), ["warehouse_stone"] = (12, 35, 8, 18), ["warehouse_timber"] = (8, 30, 6, 14),
        ["harbour_quay"] = (10, 60, 4, 12), ["harbour_quay_crane"] = (10, 60, 4, 12),
    };

    /// <summary>Plans a footprint audit does not apply to: the industry tiers' yard strips (open ground, not a building).</summary>
    private static bool Exempt(BlueprintEntry e) => e.Def.Kind != BlueprintKind.Building || e.Def.Id.StartsWith("tier_", StringComparison.Ordinal);

    /// <summary>The plan the older worlds still stamp that the audit found too small: its replacement is stamped at barn scale 1.</summary>
    private static readonly Dictionary<string, string> Superseded = new() { ["barn"] = "barn_farm, barn_long and tithe_barn (barn scale 1): a 12 x 7 m barn is under the 15 to 40 m of a medieval barn" };

    [Fact]
    public void LV4_6_EveryBuildingBlueprintHasAHistoricalFootprint_AndStandsInsideIt()
    {
        var lib = BuildingLibrary.FromDatabase(TestWorld.Get(1).Content);
        var ids = lib.Blueprints.Where(e => !Exempt(e)).Select(e => e.Def.Id).ToHashSet();
        foreach (var i in ids) Assert.True(Audit.ContainsKey(i), $"{i} has no audit row");              // a new plan needs its row
        foreach (var i in Audit.Keys) Assert.True(ids.Contains(i), $"audit row {i} has no plan");            // and a row is not left behind
        int ok = 0, over = 0;
        foreach (var e in lib.Blueprints.Where(e => !Exempt(e)).OrderBy(e => e.Def.Id, StringComparer.Ordinal))
        {
            int w = e.Def.Rows.Max(r => r.Length), h = e.Def.Rows.Count, lo = Math.Min(w, h), hi = Math.Max(w, h);
            var a = Audit[e.Def.Id];
            bool inside = hi >= a.LMin && hi <= a.LMax && lo >= a.SMin && lo <= a.SMax;
            if (!inside) { Assert.True(Superseded.ContainsKey(e.Def.Id), $"{e.Def.Id} is {hi} x {lo} m, outside {a.LMin}..{a.LMax} x {a.SMin}..{a.SMax}"); over++; }
            else ok++;
            output.WriteLine($"{e.Def.Id,-26} {hi,3} x {lo,-3} m  historical {a.LMin}..{a.LMax} x {a.SMin}..{a.SMax}{(inside ? "" : "  OUT: " + Superseded[e.Def.Id])}");
        }
        Assert.Equal(1, over);                                            // only the old barn
        Assert.True(ok >= 75, $"{ok} plans audited");
    }

    [Fact]
    public void LV4_7_TheNewPlansPassTheBlueprintCheckAndTheRoomDetector()
    {
        var lib = BuildingLibrary.FromDatabase(TestWorld.Get(1).Content);
        foreach (var id in new[] { "barn_farm", "barn_long", "tithe_barn", "castle_hall", "castle_stables" })
        {
            var e = lib.Blueprints.First(b => b.Def.Id == id);
            Assert.Empty(BlueprintValidator.Validate(e, lib));
            var g = lib.Parse(e, new List<BlueprintIssue>())!;
            var rooms = lib.Detector.Detect(g);
            Assert.NotEmpty(rooms);
            output.WriteLine($"{id}: {g.Width} x {g.Height}, rooms {string.Join(", ", rooms.Select(r => r.Primary?.Id ?? "(" + string.Join(",", r.DeclaredPurposes) + ")"))}");
        }
        int w0 = lib.Blueprints.First(b => b.Def.Id == "tithe_barn").Def.Rows[0].Length;
        Assert.Equal(40, w0);
    }
}
