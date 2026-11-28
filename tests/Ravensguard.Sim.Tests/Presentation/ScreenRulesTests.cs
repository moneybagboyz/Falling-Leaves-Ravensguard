using Ravensguard.Content;
using Ravensguard.Game.Presentation;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Tests.Combat.Flavour;

namespace Ravensguard.Sim.Tests.Presentation;

/// <summary>PP-8 (P8-PP-2): the after-fight buttons, the morale bar, the horse diagram and the tooltip lines. The rules here; that they show at 960x540 is the smoke's (Phase3Smoke, "PP-8").</summary>
public class ScreenRulesTests(FlavourFixture fx) : IClassFixture<FlavourFixture>
{
    [Fact]
    public void PP8_AfterFight_FourNextSteps_EachGreyedWithItsReason()
    {
        var all = NextSteps.Plan(wounds: 2, bleeding: 1, spoils: 3, yielded: 1);
        Assert.Equal(["treat", "loot", "prisoners", "leave"], all.Select(s => s.Id));
        Assert.All(all, s => Assert.True(s.Enabled));
        var none = NextSteps.Plan(0, 0, 0, 0);
        Assert.Equal(["treat", "loot", "prisoners", "leave"], none.Select(s => s.Id));
        Assert.False(none[0].Enabled); Assert.False(none[1].Enabled); Assert.False(none[2].Enabled); Assert.True(none[3].Enabled);
        var en = Dialogue.TalkKit.EnCsv();
        foreach (var s in none) { Assert.True(en.ContainsKey(s.TextKey), s.TextKey); if (!s.Enabled) Assert.True(en.ContainsKey(s.WhyNotKey), s.WhyNotKey); }
        Assert.True(en.ContainsKey("pp_next_why_here"));
    }

    [Fact]
    public void PP8_MoraleBar_ThreeSteps_ThreeShapes_ThreeSeparateColours()
    {
        var steady = MoraleBar.Read(80, false); var waver = MoraleBar.Read(30, false); var broke = MoraleBar.Read(10, false); var rout = MoraleBar.Read(70, true);
        Assert.Equal(MoraleStep.Steady, steady.Step); Assert.Equal(MoraleStep.Wavering, waver.Step); Assert.Equal(MoraleStep.Breaking, broke.Step); Assert.Equal(MoraleStep.Breaking, rout.Step);
        Assert.Equal(3, new[] { steady.Shape, waver.Shape, broke.Shape }.Distinct().Count());
        Assert.Equal(3, new[] { (steady.R, steady.G, steady.B), (waver.R, waver.G, waver.B), (broke.R, broke.G, broke.B) }.Distinct().Count());
        Assert.Equal(MoraleStep.Steady, MoraleBar.Read(MoraleBar.WaverBelow, false).Step);
        Assert.Equal(MoraleStep.Wavering, MoraleBar.Read(MoraleBar.WaverBelow - 1, false).Step);
        Assert.Equal(MoraleStep.Wavering, MoraleBar.Read(MoraleBar.RoutBelow, false).Step);
        Assert.Equal(MoraleStep.Breaking, MoraleBar.Read(MoraleBar.RoutBelow - 1, false).Step);
        Assert.Equal(800, steady.FillPm);
        // the yellow differs in lightness from both others (blue and vermillion differ by shape and length)
        static double Lum(MoraleRead m) => 0.2126 * m.R + 0.7152 * m.G + 0.0722 * m.B;
        Assert.True(Math.Abs(Lum(steady) - Lum(waver)) > 40 && Math.Abs(Lum(waver) - Lum(broke)) > 40);
    }

    [Fact]
    public void PP8_HorseDiagram_HasACellForEveryTargetablePartOfTheHorsePlan()
    {
        var plan = fx.F.Db.Get<BodyPlanDef>("horse");
        var want = new List<string>();
        foreach (var p in plan.Parts.Where(p => p.Host == null)) { if (p.Sided) { want.Add(p.Id + "_l"); want.Add(p.Id + "_r"); } else want.Add(p.Id); }
        var have = HorseDiagram.Cells.Select(c => c.PartId).ToList();
        Assert.Equal(want.Order(StringComparer.Ordinal), have.Order(StringComparer.Ordinal));
        foreach (var c in HorseDiagram.Cells) Assert.True(c.X >= 0 && c.Y >= 0 && c.X + c.W <= HorseDiagram.Width && c.Y + c.H <= HorseDiagram.Height, c.PartId);
        Assert.Equal(3, HorseDiagram.Shade(true, true, true)); Assert.Equal(2, HorseDiagram.Shade(false, true, true)); Assert.Equal(1, HorseDiagram.Shade(false, false, true)); Assert.Equal(0, HorseDiagram.Shade(false, false, false));
        Assert.True(fx.En.ContainsKey("pp_horse_title"));
    }

    [Fact]
    public void PP8_Tooltips_EdgePercentOfNew_AndProtectionMultiple()
    {
        Assert.Equal(82, ItemTips.EdgePct(700));
        Assert.Equal(100, ItemTips.EdgePct(1000));
        Assert.Equal(40, ItemTips.EdgePct(0));
        var tiers = QualityTiers.Default;
        Assert.Equal("1.0", ItemTips.ProtectionX(tiers.Combat(ItemQuality.Common)));
        Assert.Equal("1.4", ItemTips.ProtectionX(1400));
        Assert.Equal("1.25", ItemTips.ProtectionX(1250));
        Assert.Equal("Edge 82% of new", string.Format(fx.En["pp_tip_edge"], ItemTips.EdgePct(700)));
    }
}
