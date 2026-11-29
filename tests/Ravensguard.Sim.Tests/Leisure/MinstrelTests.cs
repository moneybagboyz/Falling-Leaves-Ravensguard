using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Leisure;

/// <summary>P8-LV-5 minstrels (docs/specs/phase8/21-bees-contests-minstrels.md section 4): BM-24 to BM-31.</summary>
public class MinstrelTests(ITestOutputHelper output)
{
    private static LeisureRig Rig(ulong seed = 11)
    {
        var r = new LeisureRig(seed);
        r.Skills.Set(r.Hero, Skill.Minstrelsy, 40L * CraftMath.MicroPerLevel);
        r.HeroStore.Create(r.G("lute"), 1, CreateReason.Other);
        r.Tavern.Store.Create(r.G("bread"), 5_000, CreateReason.Other);
        return r;
    }

    [Fact]
    public void BM24_ANightAtTheTavern_IsPaidFromItsPurse_WithAMeal_AndGifts_AllTransfers()
    {
        var r = Rig(); long total = r.TotalCoin(), tav0 = r.L.Balance(r.Tavern.Purse).Mites, hero0 = r.L.Balance(r.HeroPurse).Mites;
        long breadTav0 = r.Tavern.Store.Qty(r.G("bread"));
        var res = Minstrels.PlayTavern(r.W, r.B.Minstrels, r.Hero, 0, 20);
        output.WriteLine($"{res}");
        Assert.True(res.Played); Assert.Equal(Minstrels.PayOf(40), res.PayMites); Assert.Equal(150 * 90 / 100, res.PayMites);
        Assert.Equal(tav0 - res.PayMites, r.L.Balance(r.Tavern.Purse).Mites); Assert.Equal(hero0 + res.PayMites + res.GiftMites, r.L.Balance(r.HeroPurse).Mites);
        Assert.True(res.Meal); Assert.Equal(breadTav0 - Minstrels.MealBreadG, r.Tavern.Store.Qty(r.G("bread"))); Assert.Equal(Minstrels.MealBreadG, r.HeroStore.Qty(r.G("bread")));
        Assert.InRange(res.GiftMites, 6, 6 * (1 + 50 / 20)); Assert.Equal(2, res.Tales); Assert.Equal(1, r.TalesTold);
        Assert.Equal(total, r.TotalCoin());
        var row = r.B.Minstrels.Rows[r.Hero.Value]; Assert.Equal(1, row.Played); Assert.Equal("lute", row.Instrument); Assert.Equal(res.PayMites + res.GiftMites, row.EarnedMites);
    }

    [Fact]
    public void BM25_WithoutAnInstrumentTheHeroCannotPlay_AndATavernThatCannotPayPaysNothing()
    {
        var r = Rig(); r.HeroStore.Destroy(r.G("lute"), 1, DestroyReason.Other);
        var no = Minstrels.PlayTavern(r.W, r.B.Minstrels, r.Hero, 0, 20); Assert.False(no.Played); Assert.Equal("no_instrument", no.Why); Assert.Empty(r.B.Minstrels.Rows);
        r.HeroStore.Create(r.G("harp"), 1, CreateReason.Other);
        var poor = new LeisureRig(11, tavernCoin: 100); poor.HeroStore.Create(poor.G("fiddle"), 1, CreateReason.Other); poor.Skills.Set(poor.Hero, Skill.Minstrelsy, 40L * CraftMath.MicroPerLevel);
        long tav = poor.L.Balance(poor.Tavern.Purse).Mites;
        var res = Minstrels.PlayTavern(poor.W, poor.B.Minstrels, poor.Hero, 0, 20);
        Assert.True(res.Played); Assert.Equal(0, res.PayMites); Assert.Equal("no_pay", res.Why); Assert.Equal(tav, poor.L.Balance(poor.Tavern.Purse).Mites);          // gifts only
        Assert.Equal("harp", Minstrels.InstrumentOf(r.W, r.B.Minstrels, r.Hero));
        var none = Minstrels.PlayTavern(r.W, r.B.Minstrels, r.Hero, 1, 21); Assert.Equal("no_tavern", none.Why);
    }

    [Fact]
    public void BM26_ThePerformanceSkillGrowsByUse_AndABetterPlayerEarnsMore()
    {
        var r = Rig(); long m0 = r.Skills.Micro(r.Hero, Skill.Minstrelsy);
        for (int d = 0; d < 20; d++) Minstrels.PlayTavern(r.W, r.B.Minstrels, r.Hero, 0, d, 20);
        Assert.True(r.Skills.Micro(r.Hero, Skill.Minstrelsy) > m0);
        Assert.True(Minstrels.PayOf(80) > Minstrels.PayOf(20)); Assert.Equal(150 * 150 / 100, Minstrels.PayOf(100)); Assert.Equal(75, Minstrels.PayOf(0));
        Assert.Equal(110, Minstrels.Quality(100, true));
    }

    [Fact]
    public void BM27_AFairIsPlayedForGiftsAlone_AndTheTalesAreToldThere()
    {
        var r = Rig(); long tav0 = r.L.Balance(r.Tavern.Purse).Mites;
        var res = Minstrels.PlayFair(r.W, r.B.Minstrels, r.Hero, 0, 8);
        Assert.True(res.Played); Assert.Equal(0, res.PayMites); Assert.True(res.GiftMites >= 12); Assert.Equal(tav0, r.L.Balance(r.Tavern.Purse).Mites); Assert.Equal(1, r.TalesTold);
    }

    [Fact]
    public void BM28_ALordsHallKeepsAMinstrel_OnAStipendEachSeason_FromTheTreasury()
    {
        var r = Rig(); Minstrels.PlayTavern(r.W, r.B.Minstrels, r.Hero, 0, 5);
        r.Skills.Set(r.Hero, Skill.Minstrelsy, 25L * CraftMath.MicroPerLevel); Assert.False(Minstrels.Keep(r.W, r.B.Minstrels, r.Hero, 0, 6));          // not good enough yet
        r.Skills.Set(r.Hero, Skill.Minstrelsy, 50L * CraftMath.MicroPerLevel); long total = r.TotalCoin();
        Assert.True(Minstrels.Keep(r.W, r.B.Minstrels, r.Hero, 0, 6)); Assert.False(Minstrels.Keep(r.W, r.B.Minstrels, r.Hero, 0, 7));
        Assert.Single(r.Of("minstrel_kept"));
        long t0 = r.L.Balance(r.Treasury).Mites, h0 = r.L.Balance(r.HeroPurse).Mites;
        int day = LeisureRig.Day(2, 16);                                                       // a season's first day
        Minstrels.OnDay(r.W, r.B.Minstrels, day);
        long stipend = Minstrels.PayOf(50) * Minstrels.StipendDays;
        Assert.Equal(t0 - stipend, r.L.Balance(r.Treasury).Mites); Assert.Equal(h0 + stipend, r.L.Balance(r.HeroPurse).Mites); Assert.Equal(total, r.TotalCoin());
        Minstrels.OnDay(r.W, r.B.Minstrels, day + 1); Assert.Equal(t0 - stipend, r.L.Balance(r.Treasury).Mites);                // only on the first day
    }

    [Fact]
    public void BM29_NpcMinstrelsTakeUpTheLute_AndPlayAtHome_OnACircuit_AndAtFairs()
    {
        var r = new LeisureRig(3) { PopScale = 3 }; int found = 0;
        for (int y = 1; y <= 19; y++) { Minstrels.Recruit(r.W, r.B.Minstrels, y, LeisureRig.Day(y, 3)); found = r.B.Minstrels.Rows.Count; }
        Assert.InRange(found, 1, 1);                                                          // one a place that has a tavern (only the first has)
        var m = r.B.Minstrels.Rows.Values.Single(); Assert.NotEqual(r.Hero.Value, m.Person); Assert.Contains(m.Instrument, Minstrels.Instruments);
        Assert.InRange(r.W.Level(new EntityId(m.Person), Skill.Minstrelsy), 20, 44);
        long total = r.TotalCoin();
        for (int d = LeisureRig.Day(20, 4); d < LeisureRig.Day(20, 4) + 20; d++) Minstrels.OnDay(r.W, r.B.Minstrels, d);
        output.WriteLine($"played {m.Played} times, earned {m.EarnedMites}");
        Assert.InRange(m.Played, 3, 6); Assert.True(m.EarnedMites > 0); Assert.Equal(total, r.TotalCoin()); Assert.True(r.TalesTold >= m.Played);
        r.Fair = new NextFairInfo("spring_fair", 0, ["archery"]); int played = m.Played; Minstrels.OnDay(r.W, r.B.Minstrels, LeisureRig.Day(21, 8));
        Assert.Equal(played + 1, m.Played);
        // the circuit: three nearest taverns, one a season; with one tavern in the world there is none and he stays home
        Assert.Equal(-1, Minstrels.CircuitStop(r.W, m, 5));
    }

    [Fact]
    public void BM30_TheMinstrelsBookSavesAndLoads_ToTheSameBytes()
    {
        var r = Rig(); Minstrels.PlayTavern(r.W, r.B.Minstrels, r.Hero, 0, 5); Minstrels.Keep(r.W, r.B.Minstrels, r.Hero, 0, 6);
        var bytes = SaveCodec.SerializeCompressed(LeisureSave.Capture(r.B)); var back = SaveCodec.DeserializeCompressed<LeisureSave>(bytes).Restore();
        Assert.Equal(r.B.Hash(), back.Hash()); Assert.Equal(bytes, SaveCodec.SerializeCompressed(LeisureSave.Capture(back)));
        Assert.Equal(0, back.Minstrels.Rows[r.Hero.Value].KeptBy);
    }

    [Fact]
    public void BM31_AYearOfEverything_IsClosedMoney_NoMintCall_AndTwoRunsAgree()
    {
        long Run(ulong seed)
        {
            var r = new LeisureRig(seed); r.Fair = new NextFairInfo("spring_fair", 7, ["archery", "wrestling"]);
            long c0 = r.TotalCoin(), minted = r.L.Sourced(SourceReason.Mint).Mites;
            int n = 0; foreach (var p in r.InSettlement(0).Where(p => p != r.Hero).Take(12)) { r.Skills.Set(p, Skill.Archery, (long)(30 + 3 * n) * CraftMath.MicroPerLevel); r.Skills.Set(p, Skill.Melee, (long)(30 + 3 * n) * CraftMath.MicroPerLevel); n++; }
            for (int y = 1; y <= 3; y++)
                for (int d = 1; d <= 60; d++)
                {
                    r.Fair = d switch { 1 => new NextFairInfo("spring_fair", 7, ["archery", "wrestling"]), 8 => new NextFairInfo("spring_fair", 0, ["archery", "wrestling"]), _ => d < 8 ? new NextFairInfo("spring_fair", 8 - d, ["archery", "wrestling"]) : null };
                    for (int h = 0; h < 24; h++) LeisureSystem.OnHour(r.W, r.B, LeisureRig.Day(y, d) * 24L + h);
                }
            Assert.Equal(c0, r.TotalCoin()); Assert.Equal(minted, r.L.Sourced(SourceReason.Mint).Mites);
            Assert.True(r.B.Contests.Contests.Values.Any(c => c.Paid), "a contest was fought");
            return r.B.Hash();
        }
        Assert.Equal(Run(21), Run(21)); Assert.NotEqual(Run(21), Run(22));
    }
}
