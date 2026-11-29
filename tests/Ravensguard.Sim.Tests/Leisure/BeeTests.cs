using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Leisure;

/// <summary>P8-LV-5 bees (docs/specs/phase8/21-bees-contests-minstrels.md section 2): BM-1 to BM-9.</summary>
public class BeeTests(ITestOutputHelper output)
{
    private static BeeBook Yard(LeisureRig r, EntityId keeper, int hives, int strength = 900, int place = 0)
    {
        for (int i = 0; i < hives; i++) Beekeeping.AddHive(r.B.Bees, keeper.Value, place, 0, strength, HiveOrigin.Seeded);
        r.B.Bees.Keepers[keeper.Value] = new Keeper { Person = keeper.Value, Place = place };
        return r.B.Bees;
    }

    [Fact]
    public void BM1_TheForageFollowsTheWeather_AColdWetSummerIsAboutHalfAGoodOne()
    {
        var r = new LeisureRig(); int day = LeisureRig.Day(2, 31);
        r.GoodYear(); var good = Beekeeping.Forage(r.W, day, 0).ForagePm;
        r.BadYear(); var bad = Beekeeping.Forage(r.W, day, 0).ForagePm;
        output.WriteLine($"good {good} bad {bad}");
        Assert.InRange(good, 1200, 1500); Assert.True(bad < good / 2, $"{bad} against {good}");
        Assert.Equal(1000, BeeRules.ForagePm(13, 7, 100, 0));          // 13 + 2 x 7 = 27 of 27: a usual year
        // a drought halves the flowers (to 600 in 1,000); a garden adds 120 each, three at most
        Assert.Equal(BeeRules.ForagePm(12, 12, 100, 0) * 600 / 1000, BeeRules.ForagePm(12, 12, 10, 0));
        Assert.Equal(BeeRules.ForagePm(10, 10, 100, 0) + 360, BeeRules.ForagePm(10, 10, 100, 9));
        Assert.True(BeeRules.IsFlyingDay(12, 9)); Assert.False(BeeRules.IsFlyingDay(11, 0)); Assert.False(BeeRules.IsFlyingDay(20, 10));
    }

    [Fact]
    public void BM2_TheYieldIsIntegerAndSkillAndStrengthScaleIt_AUsualYearLeavesAboutEightKilograms()
    {
        Assert.Equal(14_400, BeeRules.YieldG(1000, 1000, 0));
        Assert.Equal(7_200, BeeRules.YieldG(1000, 500, 0)); Assert.Equal(20_800, BeeRules.YieldG(1000, 1000, 100));
        Assert.True(BeeRules.YieldG(1000, 1000, 100) > BeeRules.YieldG(1000, 1000, 0));
        Assert.Equal(7_400, BeeRules.YieldG(1000, 1000, 0) - BeeRules.WinterNeedG);        // the keeper's take from a full hive in a usual year
    }

    [Fact]
    public void BM2_TheHarvest_MakesHoneyAndWax_IntoTheKeepersStore_AndTheChronicleSaysWhyTheYearWasGood()
    {
        var r = new LeisureRig(); r.GoodYear(); var k = r.Person(6); Yard(r, k, 3);
        var honey = r.G("honey"); var wax = r.G("beeswax"); var store = r.W.StoreOf(k)!;
        var rec = Beekeeping.Harvest(r.W, r.B.Bees, 1, LeisureRig.Day(1, 31));
        output.WriteLine($"{rec.HoneyG} g honey, {rec.WaxG} g wax, forage {rec.ForagePm}");
        Assert.Equal(rec.HoneyG, store.Qty(honey)); Assert.Equal(rec.WaxG, store.Qty(wax)); Assert.True(rec.HoneyG > 10_000);
        Assert.InRange(rec.WaxG, rec.HoneyG / 10 - 3, rec.HoneyG / 10 + 3);
        Assert.All(r.B.Bees.Hives.Values, h => { Assert.Equal(BeeRules.WinterNeedG, h.StoresG); Assert.Equal(1, h.HarvestYear); });
        var e = Assert.Single(r.Of("honey_year")); Assert.Equal(CauseKind.Weather, e.Causes[0].Kind); Assert.Equal("ch_note_bees_good", e.Causes[0].NoteKey);
        Assert.Same(rec, Beekeeping.Harvest(r.W, r.B.Bees, 1, LeisureRig.Day(1, 31)));       // a second call the same year does nothing
        Assert.Single(r.Of("honey_year"));
        Assert.Equal(rec.HoneyG, r.Ml.Created(honey, CreateReason.Harvest)); Assert.Equal(0, r.Ml.Created(honey, CreateReason.Other));
    }

    [Fact]
    public void BM3_ABadSummerIsAPoorHoneyYear_NothingIsTaken_AndTheHivesAreLeftShort()
    {
        var r = new LeisureRig(); r.BadYear(); var k = r.Person(6); Yard(r, k, 4, 800);
        var rec = Beekeeping.Harvest(r.W, r.B.Bees, 1, LeisureRig.Day(1, 31));
        output.WriteLine($"forage {rec.ForagePm}, honey {rec.HoneyG}");
        Assert.Equal(0, rec.HoneyG); Assert.Equal(0, r.W.StoreOf(k)!.Qty(r.G("honey")));
        Assert.Equal("ch_note_bees_poor", r.Of("honey_year").Single().Causes[0].NoteKey);
        Assert.All(r.B.Bees.Hives.Values, h => Assert.True(h.StoresG < BeeRules.WinterNeedG));
        // and the winter takes more of them than it takes of fed colonies in a good year
        var good = new LeisureRig(); good.GoodYear(); var gk = good.Person(6); Yard(good, gk, 40, 900); Beekeeping.Harvest(good.W, good.B.Bees, 1, LeisureRig.Day(1, 31));
        var poor = new LeisureRig(); poor.BadYear(); var pk = poor.Person(6); Yard(poor, pk, 40, 900); Beekeeping.Harvest(poor.W, poor.B.Bees, 1, LeisureRig.Day(1, 31));
        var (gw, gl) = Beekeeping.Winter(good.W, good.B.Bees, 1, LeisureRig.Day(1, 60)); var (pw, pl) = Beekeeping.Winter(poor.W, poor.B.Bees, 1, LeisureRig.Day(1, 60));
        output.WriteLine($"good year: {gw} wintered {gl} lost; poor year: {pw} wintered {pl} lost");
        Assert.True(pl > gl + 5, $"{pl} lost against {gl}");
    }

    [Fact]
    public void BM4_TheWinterIsDrawn_FromTheColdAndTheStores_AndTwoRunsAgree()
    {
        Assert.Equal(920, BeeRules.WinterSurvivePm(0, BeeRules.WinterNeedG));
        Assert.Equal(920 - 15 * 6, BeeRules.WinterSurvivePm(6, BeeRules.WinterNeedG));
        Assert.Equal(920 - 300, BeeRules.WinterSurvivePm(0, BeeRules.WinterNeedG / 2));
        Assert.Equal(320, BeeRules.WinterSurvivePm(0, 0));
        (int, int) Run(Func<long, int> mean)
        {
            var r = new LeisureRig(); r.Mean = mean; var k = r.Person(6); Yard(r, k, 50, 900); foreach (var h in r.B.Bees.Hives.Values) h.StoresG = BeeRules.WinterNeedG;
            return Beekeeping.Winter(r.W, r.B.Bees, 3, LeisureRig.Day(3, 60));
        }
        var mild = Run(_ => 3); var hard = Run(d => d % 60 >= 45 ? -10 : 5);
        Assert.Equal(mild, Run(_ => 3));                                                      // deterministic
        Assert.True(hard.Item2 > mild.Item2, $"hard {hard} mild {mild}");
        Assert.Equal(50, mild.Item1 + mild.Item2);
    }

    [Fact]
    public void BM5_AStrongHiveSwarms_TheNeighboursCatchIt_AndWhatNobodyCatchesIsLost()
    {
        var r = new LeisureRig(11); var k = r.Person(6); r.W.Skills.Set(k, Skill.Beekeeping, 90L * Ravensguard.Sim.Crafting.CraftMath.MicroPerLevel);
        Yard(r, k, 30, 900);
        Beekeeping.Swarming(r.W, r.B.Bees, 1, LeisureRig.Day(1, 12));
        int swarms = r.B.Bees.Swarms.Count; output.WriteLine($"{swarms} swarms of 30 strong hives");
        Assert.InRange(swarms, 3, 25); Assert.All(r.B.Bees.Swarms.Values, s => Assert.Equal(0, s.State));
        Assert.Equal(swarms, r.B.Bees.Hives.Values.Count(h => h.StrengthPm == 900 - BeeRules.SwarmTakesPm));
        int before = r.B.Bees.Hives.Count;
        Beekeeping.NeighboursCatch(r.W, r.B.Bees, 1, LeisureRig.Day(1, 13));
        int caught = r.B.Bees.Swarms.Values.Count(s => s.State == 1); Assert.True(caught > 0); Assert.Equal(before + caught, r.B.Bees.Hives.Count);
        Assert.Equal(caught, r.Of("swarm_taken").Count());
        Beekeeping.EndSwarms(r.B.Bees, LeisureRig.Day(1, 17));
        Assert.DoesNotContain(r.B.Bees.Swarms.Values, s => s.State == 0);
        Assert.All(r.B.Bees.Hives.Values.Where(h => h.Origin == HiveOrigin.Caught), h => Assert.Equal(BeeRules.NewSwarmPm, h.StrengthPm));
    }

    [Fact]
    public void BM5_TheHeroCatchesASwarmIntoASkepThatStands_AndNotIntoAnythingElse()
    {
        var r = new LeisureRig(); var k = r.Person(6); Yard(r, k, 30, 950);
        Beekeeping.Swarming(r.W, r.B.Bees, 2, LeisureRig.Day(2, 12));
        var swarm = r.B.Bees.Swarms.Values.First();
        Assert.Null(Beekeeping.CatchSwarm(r.W, r.B.Bees, swarm.Id, r.Hero, (5, 5, 0), LeisureRig.Day(2, 13)));          // no skep stands there
        r.Skeps.Add((5, 5, 0)); r.W.Skills.Set(r.Hero, Skill.Beekeeping, 100L * Ravensguard.Sim.Crafting.CraftMath.MicroPerLevel);
        Hive? got = null; for (int d = 13; d <= 17 && got == null; d++) got = Beekeeping.CatchSwarm(r.W, r.B.Bees, swarm.Id, r.Hero, (5, 5, 0), LeisureRig.Day(2, d));
        Assert.NotNull(got); Assert.True(got!.HasCell); Assert.Equal(r.Hero.Value, got.Keeper); Assert.Equal(1, swarm.State);
        Assert.Null(Beekeeping.CatchSwarm(r.W, r.B.Bees, swarm.Id, r.Hero, (5, 5, 0), LeisureRig.Day(2, 15)));          // it is gone, and the skep is full
    }

    [Fact]
    public void BM6_AHiveWhoseSkepIsGone_IsLostWithIt()
    {
        var r = new LeisureRig(); r.Skeps.Add((1, 1, 0)); r.Skeps.Add((2, 1, 0));
        var a = Beekeeping.AddHive(r.B.Bees, r.Hero.Value, 0, 1, 700, HiveOrigin.Caught, (1, 1, 0)); var b = Beekeeping.AddHive(r.B.Bees, r.Hero.Value, 0, 1, 700, HiveOrigin.Caught, (2, 1, 0));
        var free = Beekeeping.AddHive(r.B.Bees, r.Person(6).Value, 0, 1, 700, HiveOrigin.Seeded);                       // an NPC's hive has no cell and cannot burn
        Assert.Equal(0, Beekeeping.ReapLost(r.W, r.B.Bees, LeisureRig.Day(2, 5)));
        r.Skeps.Remove((1, 1, 0));
        Assert.Equal(1, Beekeeping.ReapLost(r.W, r.B.Bees, LeisureRig.Day(2, 6)));
        Assert.Equal(HiveState.Dead, a.State); Assert.Equal(HiveState.Active, b.State); Assert.Equal(HiveState.Active, free.State);
    }

    [Fact]
    public void BM7_ASwarmBought_IsATransferOfCoin_FromTheBuyerToTheKeeper()
    {
        var r = new LeisureRig(); var k = r.Person(6); Yard(r, k, 3, 900); r.Skeps.Add((3, 3, 0));
        long total = r.TotalCoin(), price = Beekeeping.SwarmPriceMites(r.W); output.WriteLine($"a swarm costs {price}");
        Assert.InRange(price, 250, 330);
        long hero0 = r.L.Balance(r.HeroPurse).Mites, keeper0 = r.L.Balance(r.W.PurseOf(k)!.Value).Mites;
        Assert.False(Beekeeping.BuySwarm(r.W, r.B.Bees, r.Hero, k.Value, (9, 9, 0), LeisureRig.Day(2, 5)));              // no skep at the cell
        Assert.True(Beekeeping.BuySwarm(r.W, r.B.Bees, r.Hero, k.Value, (3, 3, 0), LeisureRig.Day(2, 5)));
        Assert.Equal(hero0 - price, r.L.Balance(r.HeroPurse).Mites); Assert.Equal(keeper0 + price, r.L.Balance(r.W.PurseOf(k)!.Value).Mites); Assert.Equal(total, r.TotalCoin());
        Assert.Equal(4, r.B.Bees.LiveOf(k.Value).Count() + r.B.Bees.LiveOf(r.Hero.Value).Count());
        Assert.False(Beekeeping.BuySwarm(r.W, r.B.Bees, r.Hero, k.Value, (3, 3, 0), LeisureRig.Day(2, 6)));              // the skep is taken now
        // a keeper with one colony has none to spare
        var lone = r.Person(30); Yard(r, lone, 1, 900); r.Skeps.Add((4, 4, 0));
        Assert.False(Beekeeping.BuySwarm(r.W, r.B.Bees, r.Hero, lone.Value, (4, 4, 0), LeisureRig.Day(2, 7)));
    }

    [Fact]
    public void BM8_TheSales_MoveCoinAndGoodsBetweenRealPurses_AndMintNothing()
    {
        var r = new LeisureRig(); r.GoodYear(); var k = r.Person(6); Yard(r, k, 8, 950);
        var rec = Beekeeping.Harvest(r.W, r.B.Bees, 1, LeisureRig.Day(1, 31)); Assert.True(rec.HoneyG > 40_000);
        long total = r.TotalCoin(); long sourced = r.L.Sourced(SourceReason.Mint).Mites;
        var honey = r.G("honey"); var wax = r.G("beeswax"); var candles = r.G("wax_candles");
        long keeperHoney0 = r.W.StoreOf(k)!.Qty(honey), keeperCoin0 = r.L.Balance(r.W.PurseOf(k)!.Value).Mites;
        Beekeeping.Sell(r.W, r.B.Bees, 1, LeisureRig.Day(1, 32));
        Assert.Equal(total, r.TotalCoin()); Assert.Equal(sourced, r.L.Sourced(SourceReason.Mint).Mites);
        Assert.True(r.W.StoreOf(k)!.Qty(honey) < keeperHoney0 && r.W.StoreOf(k)!.Qty(honey) >= BeeRules.KeeperKeepG - 1);
        Assert.True(r.L.Balance(r.W.PurseOf(k)!.Value).Mites > keeperCoin0, "the keeper was paid");
        // the neighbours' honey: moved, not made
        var ks = r.W.StoreOf(k)!; long neighbours = r.InSettlement(0).Select(p => r.W.StoreOf(p)!).Where(s => !ReferenceEquals(s, ks)).Distinct().Sum(s => s.Qty(honey));
        Assert.Equal(keeperHoney0, r.W.StoreOf(k)!.Qty(honey) + neighbours + r.HeroStore.Qty(honey) - 0);
        // the chandler bought wax and, with staff, dipped what it held in whole batches into candles
        Assert.True(r.Chandler.Store.Qty(wax) + r.Chandler.Store.Qty(candles) > 0); Assert.True(r.Chandler.Store.Qty(candles) % BeeRules.CandleBatchOutG == 0);
        Assert.Equal(r.Ml.Destroyed(wax, DestroyReason.Consumed) / BeeRules.CandleBatchWaxG, r.Chandler.Store.Qty(candles) / BeeRules.CandleBatchOutG);
        // the chapel buys candles in the winter, from the fief's treasury, and burns them
        long chap0 = r.L.Balance(r.Treasury).Mites; long cand = r.Chandler.Store.Qty(candles);
        Beekeeping.Chapel(r.W, r.B.Bees, LeisureRig.Day(1, 46));
        if (cand > 0) { Assert.True(r.L.Balance(r.Treasury).Mites < chap0); Assert.True(r.Chandler.Store.Qty(candles) < cand); Assert.Equal(cand - r.Chandler.Store.Qty(candles), r.Ml.Destroyed(candles, DestroyReason.Burned)); }
        Assert.Equal(total, r.TotalCoin());
    }

    [Fact]
    public void BM9_PeopleTakeUpBees_OnceAYear_NeverTheHero_AndTheirSkillIsRecorded()
    {
        var r = new LeisureRig(11); Beekeeping.Recruit(r.W, r.B.Bees, 1, LeisureRig.Day(1, 3));
        var first = r.B.Bees.Keepers.Count; output.WriteLine($"{first} keepers, {r.B.Bees.Hives.Count} hives");
        Beekeeping.Recruit(r.W, r.B.Bees, 1, LeisureRig.Day(1, 3)); Assert.Equal(first, r.B.Bees.Keepers.Count);         // once a year
        for (int y = 2; y < 12; y++) Beekeeping.Recruit(r.W, r.B.Bees, y, LeisureRig.Day(y, 3));
        Assert.InRange(r.B.Bees.Keepers.Count, 1, 6);                                                                   // 80 adults a place: at most 1 + 80 / 200 = 1 each
        Assert.DoesNotContain(r.Hero.Value, r.B.Bees.Keepers.Keys);
        foreach (var k in r.B.Bees.Keepers.Values) { Assert.InRange(r.W.Level(new EntityId(k.Person), Skill.Beekeeping), 15, 35); Assert.InRange(r.B.Bees.LiveOf(k.Person).Count(), 2, 4); }
        var again = new LeisureRig(11); for (int y = 1; y < 12; y++) Beekeeping.Recruit(again.W, again.B.Bees, y, LeisureRig.Day(y, 3));
        Assert.Equal(r.B.Bees.Keepers.Keys, again.B.Bees.Keepers.Keys);
    }

    [Fact]
    public void BM10_TheSkillGrowsByUse_EachHarvestAndEachCatchTrainsTheKeeper()
    {
        var r = new LeisureRig(); var k = r.Person(6); Yard(r, k, 4, 900); r.GoodYear();
        long m0 = r.Skills.Micro(k, Skill.Beekeeping);
        for (int y = 1; y <= 5; y++) Beekeeping.Harvest(r.W, r.B.Bees, y, LeisureRig.Day(y, 31));
        long m1 = r.Skills.Micro(k, Skill.Beekeeping); output.WriteLine($"micro {m0} -> {m1}");
        Assert.True(m1 > m0);
    }

    [Fact]
    public void BM11_TheBooksSaveAndLoad_ToTheSameHash_AndAnEmptyBookWritesNothing()
    {
        var r = new LeisureRig(); r.GoodYear();
        for (int y = 1; y <= 3; y++) r.Days(LeisureRig.Day(y, 1), LeisureRig.Day(y, 60));
        Assert.False(r.B.IsEmpty); Assert.True(new LeisureBook().IsEmpty);
        var bytes = SaveCodec.SerializeCompressed(LeisureSave.Capture(r.B));
        var back = SaveCodec.DeserializeCompressed<LeisureSave>(bytes).Restore();
        Assert.Equal(r.B.Hash(), back.Hash());
        Assert.Equal(bytes, SaveCodec.SerializeCompressed(LeisureSave.Capture(back)));
    }

    [Fact]
    public void BM12_ThreeYears_TwoRunsAreOne_AndTheWorldsCoinIsClosed()
    {
        long Run(ulong seed, out long coin0, out long coin1, out int honeyYears)
        {
            var r = new LeisureRig(seed); coin0 = r.TotalCoin();
            for (int y = 1; y <= 3; y++) r.Days(LeisureRig.Day(y, 1), LeisureRig.Day(y, 60));
            coin1 = r.TotalCoin(); honeyYears = r.B.Bees.Years.Count(y => y.HoneyG > 0);
            return r.B.Hash();
        }
        long a = Run(5, out var c0, out var c1, out var hy), b = Run(5, out _, out _, out _), c = Run(6, out _, out _, out _);
        Assert.Equal(a, b); Assert.NotEqual(a, c);
        Assert.Equal(c0, c1); Assert.True(hy >= 1, "some honey was taken in three years");
    }
}
