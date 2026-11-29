using Ravensguard.Content;
using Ravensguard.Sim.Combat;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Sites;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Tests.Sites;

/// <summary>
/// P8-LM-4 (docs/specs/phase8/03-landmarks-npcs-and-bestiary.md section 7), the LM-3 leftovers: LM4-4 a hold in the fight save, LM4-5 a prospected body opened as a mine, LM4-6 the troll's and the lindworm's
/// own halls, LM4-7 the drowned mine. The first needs no world; the rest are versioned (<c>RegionSettings.OutsideContent</c>), so an older world keeps its templates.
/// </summary>
[Collection("sites")]
public class OutsideBestiaryTests(SiteFixture fx, Xunit.Abstractions.ITestOutputHelper output)
{
    private FighterKit Monster(string id, int team, int x, int y = 0) => FightSetup.Roll(fx.C, FightSetup.KitDef(fx.C, id, id), 1, 900 + (ulong)id.Length * 31 + (ulong)(x / 100), id, team, x, y, team == 0 ? 1000 : -1000, 0);

    private static FighterKit Man(string name, int team, int x, int y = 0, bool armoured = false, int strength = 1250) => new()
    {
        Name = name, Team = team, X = x, Y = y, Weapon = new WeaponInstance("arming_sword", "iron"), Skill = 50, Strength = strength, FaceX = team == 0 ? FightMath.One : -FightMath.One,
        Worn = armoured ? [new WornItem("shirt", "linen"), new WornItem("mail_hauberk", "iron"), new WornItem("helm", "iron")] : [],
    };

    [Fact]
    public void LM4_4_AHoldSavedMidGrip_ComesBackAsAHold_AndTheFightGoesOnTheSame_AFightWithoutOneHasNoKey()
    {
        FightWorld Make()
        {
            var w = new FightWorld(fx.C, 11, 1, 8 * 3600) { NoStruggle = true, WaterAt = (x, y) => true };
            w.Add(Monster("bog_thing", 0, 0)); w.Add(Man("Aldric", 1, 1200));
            Assert.True(w.Seize(0, 1));
            for (int t = 0; t < 20 * 7; t++) w.Step();
            return w;
        }
        var a = Make();
        Assert.Single(a.Holds);
        var rec = FightRecord.Capture(a, "test");
        Assert.NotNull(rec.Monsters);
        var bytes = rec.ToBytes();
        var b = FightRecord.FromBytes(bytes).Restore(fx.C);
        b.NoStruggle = true; b.WaterAt = (x, y) => true;
        Assert.Equal(bytes, FightRecord.Capture(b, "test").ToBytes());                       // a save, a load and a save again
        var hold = Assert.Single(b.Holds);
        Assert.Equal(a.Holds[0].UnderS, hold.UnderS); Assert.Equal(a.Holds[0].ForceN, hold.ForceN); Assert.Equal(0, b.Fighters[1].HeldBy);
        Assert.Equal(a.Hash(), b.Hash());
        for (int t = 0; t < 20 * 40; t++) { a.Step(); b.Step(); }
        Assert.Equal(a.Hash(), b.Hash());                                                    // the grip resumes: the man is still held and the breath rule goes on
        Assert.Equal(a.Fighters[1].Book.State, b.Fighters[1].Book.State);
        Assert.Equal(a.Holds.Count, b.Holds.Count);
        // the lindworm's constrict too (its serial is saved)
        var c = new FightWorld(fx.C, 12, 1, 8 * 3600) { NoStruggle = true };
        c.Add(Monster("lindworm", 0, 0)); c.Add(Man("Aldric", 1, 1500, armoured: true));
        Assert.True(c.Seize(0, 1));
        for (int t = 0; t < 20 * 4; t++) c.Step();
        var d = FightRecord.FromBytes(FightRecord.Capture(c, "test").ToBytes()).Restore(fx.C); d.NoStruggle = true;
        for (int t = 0; t < 20 * 6; t++) { c.Step(); d.Step(); }
        Assert.Equal(c.Hash(), d.Hash());
        // a fight with no monster in it carries no key, so its bytes are as they were
        var plain = new FightWorld(fx.C, 3, 1, 8 * 3600); plain.Add(Man("A", 0, 0)); plain.Add(Man("B", 1, 1500));
        for (int t = 0; t < 40; t++) plain.Step();
        Assert.Null(FightRecord.Capture(plain, "test").Monsters);
    }

    [Fact]
    public void LM4_5_AProspectedBodyIsOpenedAsAMine_ADeeperBodyHasMoreLevels_AndTheSiteIsTheSameTwice()
    {
        Assert.Equal(10, MineSites.DepthFor(0)); Assert.Equal(10, MineSites.DepthFor(3));
        long prev = 0;
        foreach (long t in new long[] { 1, 4, 16, 64, 256, 1024, 100_000_000 }) { int d = MineSites.DepthFor(t); Assert.True(d >= prev && d is >= 10 and <= 80); prev = d; }
        Assert.True(MineSites.DepthFor(100_000_000) > MineSites.DepthFor(4));
        var tw = TestWorld.Get(2);
        var region = RegionGenerator.Generate(tw.Continent, tw.History, tw.Pick.CellX, tw.Pick.CellY, tw.RegionSettings);   // opening a mine adds a site: to a copy, never to the shared region
        var book = new SiteBook();
        var cmd = SiteDesk.OpenMineCommand(40, 41, (int)MineralType.Iron, 900, MineSites.DepthFor(900), "The iron workings", 100);
        Assert.StartsWith(SiteDesk.OpenMinePrefix, cmd.Tag);
        var s = MineSites.Open(book, region, 40, 41, MineralType.Iron, 900, MineSites.DepthFor(900), "The iron workings", 3)!;
        Assert.Equal(MineSites.LevelsFor(MineSites.DepthFor(900)), s.Levels);
        Assert.Same(s, MineSites.Open(book, region, 40, 41, MineralType.Iron, 900, MineSites.DepthFor(900), "The iron workings", 3));
    }

    [Fact]
    public void LM4_6_TheTrollAndTheLindwormHaveTheirOwnHalls_InANewWorld_AndAnOlderWorldKeepsThePlainLairCave()
    {
        foreach (var (kind, tpl, room, levels) in new[] { ("mountain_troll", "cave.troll_hall", "troll_hall", 2), ("lindworm", "cave.worm_nest", "worm_nest", 3) })
        {
            var h = SiteFixture.Of(SiteKind.Cave, "den", 7400UL + (ulong)kind.Length, levels, true, kind);
            var old = SiteGen.Generate(fx.S, h, 41);
            Assert.Equal("cave.lair", old.Template);                                          // content version 0: as before
            var m = SiteGen.Generate(fx.S, h with { ContentVersion = 1 }, 41);
            Assert.Equal(tpl, m.Template);
            Assert.Contains(m.Inhabitants, n => n.Monster == kind);
            Assert.True(fx.S.Rooms.ContainsKey(room));
        }
        Assert.Empty(fx.S.Validate());
    }

    [Fact]
    public void LM4_7_AnAbandonedMineOfThreeLevels_IsDrowned_InANewWorld_AndNothingElseIs()
    {
        var tw = TestWorld.Get(1);
        // the site's history carries the rule: abandoned, three levels or more, a new world, not a hero's mine
        Site Mine(MineState st, int levels, bool opened = false) => new() { Id = new EntityId(900_000 + (ulong)levels * 10 + (ulong)st), Kind = SiteKind.Mine, SubKind = "iron", Mine = st, Levels = levels, HeroOpened = opened, Name = "Test mine" };
        var v1 = new SiteBook { ContentVersion = 1 }; var v0 = new SiteBook();
        Assert.True(SiteHistoryInfo.Of(Mine(MineState.Abandoned, 3), tw.History, 0, 0, v1).Drowned);
        Assert.True(SiteHistoryInfo.Of(Mine(MineState.Abandoned, 4), tw.History, 0, 0, v1).Drowned);
        Assert.False(SiteHistoryInfo.Of(Mine(MineState.Abandoned, 2), tw.History, 0, 0, v1).Drowned);
        Assert.False(SiteHistoryInfo.Of(Mine(MineState.Active, 4), tw.History, 0, 0, v1).Drowned);
        Assert.False(SiteHistoryInfo.Of(Mine(MineState.Collapsed, 3), tw.History, 0, 0, v1).Drowned);
        Assert.True(SiteHistoryInfo.Of(Mine(MineState.Collapsed, 4), tw.History, 0, 0, v1).Drowned);                 // a deep cave-in lets the water into the lowest workings
        Assert.False(SiteHistoryInfo.Of(Mine(MineState.Abandoned, 4, opened: true), tw.History, 0, 0, v1).Drowned);
        Assert.False(SiteHistoryInfo.Of(Mine(MineState.Abandoned, 4), tw.History, 0, 0, v0).Drowned);             // an older world keeps its mine
        Assert.False(SiteHistoryInfo.Of(Mine(MineState.Abandoned, 4), tw.History, 0, 0, null).Drowned);
        // and the generator takes the template for it
        var h = SiteFixture.Of(SiteKind.Mine, "iron", 7500, 3, mine: MineState.Abandoned) with { Drowned = true };
        Assert.Equal("mine.drowned", SiteGen.Generate(fx.S, h, 41).Template);
        Assert.Equal("mine.abandoned", SiteGen.Generate(fx.S, SiteFixture.Of(SiteKind.Mine, "iron", 7501, 3, mine: MineState.Abandoned), 41).Template);
        // the region's own mines: some are drowned in some world
        int found = 0;
        for (ulong seed = 1; seed <= 10; seed++) found += TestWorld.Get(seed).Region.Sites.Count(s => SiteHistoryInfo.Of(s, TestWorld.Get(seed).History, 0, 0, v1).Drowned);
        output.WriteLine($"drowned mines over ten seeds: {found}");
        Assert.True(found > 0);
    }
}
