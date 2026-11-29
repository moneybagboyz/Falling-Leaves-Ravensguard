using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Seamless;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Vice;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.History;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;
using Xunit;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Vice;

/// <summary>
/// P8-CL-2: betting on the fair's contests. The leisure world's hooks drive the vice book's pools (<see cref="ContestBets"/>): a contest announced opens a pool, the draw fixes the odds and the townsfolk's stakes, the hero's
/// <c>vc:bet</c> names an entrant, and the settlement pays the winners by their stake weighed by <see cref="Contests.OddsPm"/>. Coin is closed throughout: every move is a ledger transfer and no Mint is called.
/// </summary>
public class ContestBetTests(ITestOutputHelper output)
{
    /// <summary>A real running world of seed 1234 with the leisure link, advanced to the morning's draw of its first contest.</summary>
    private sealed class Rig : IDisposable
    {
        public WorldState St = null!; public WorldRuntime Rt = null!; public HeroContext Ctx = null!; public HeroDesk Desk = new();
        public Ledger Led => St.Economy!.Ledger;
        public void Dispose() => Rt.Dispose();

        public static Rig Make()
        {
            var w = SeamWorld.Get(1234); var g = new Rig();
            var home = w.BlockOrigin.Offset(1, 1);
            var dir = ContinentSettings.FindBaseContent()!;
            var cs = ContinentSettings.LoadDefaults(dir); cs.Seed = 1234;
            var hs = HistorySettings.LoadDefaults(dir); hs.Seed = 1234;
            var region = RegionGenerator.Generate(w.Continent, w.History, home, w.Settings);
            LandmarkPlacer.Place(region, w.History, w.Content);
            var pop = Populator.Populate(region, w.History, w.Content);
            var origin = w.Content.All<Ravensguard.Content.OriginDef>().OrderBy(o => o.Order).First();
            g.St = NewGameWorld.Create(w.Content, w.Continent, w.History, cs, hs, w.Settings, home.CellX, home.CellY, pop.CloneOnGeneratedRegion(), HeroRecord.FromOrigin("Aldric Vane", false, origin), null);
            g.St.Content = w.Content;
            g.Rt = new WorldRuntime(g.St, w.Content, new MemoryRegionPager());
            Phase6Links.AttachAll(g.Rt, w.Content);
            g.Ctx = new HeroContext(g.St, g.St.Party!, w.Content);
            return g;
        }

        public PurseId HeroPurse => Led.TryFind(PurseKind.Person, St.Party!.Hero, out var p) ? p : throw new InvalidOperationException("no hero purse");
        public void To(long hour) => Rt.AdvanceTo(GameTime.FromGameHours(hour));
        public HeroResult Do(HeroCommand c) { Desk.Issue(c); Desk.ApplyDue(Ctx, Rt.HourDone + 1); return Desk.View!.Results.Last(); }
    }

    /// <summary>The first contest of the world that is drawn with an entrant to back, found by running whole days; null when the seed holds none in two years.</summary>
    private Contest? FirstDrawn(Rig g)
    {
        long start = g.Rt.HourDone + (24 - g.Rt.HourDone % 24) % 24;
        for (long day = start / 24; day < start / 24 + 2L * TimeConst.DaysPerYear; day++)
        {
            g.To(day * 24 + 1);
            var open = g.St.Leisure?.Contests.Contests.Values.FirstOrDefault(c => !c.Paid && !c.Cancelled && c.FairDay >= day);
            if (open == null) continue;
            g.To(open.FairDay * 24L + 9);                                                       // the morning's draw is at hour 8, the play from 10
            if (open.Drawn && !open.Cancelled) return open;
            day = open.FairDay;
        }
        return null;
    }

    [Fact]
    public void AContestOpensAPool_TheDrawFixesTheOdds_TheHeroBacksAnEntrant_AndTheSettlementPaysByTheOdds_WithTheCoinClosed()
    {
        using var g = Rig.Make(); var led = g.Led;
        var c = FirstDrawn(g);
        output.WriteLine(c == null ? "no drawn contest" : $"contest {c.Id} {c.Kind} fair day {c.FairDay} entrants {c.Entrants.Count}");
        Assert.NotNull(c);
        var book = g.St.Vice!; var pool = ViceEngine.FindPool(book, PoolKind.Contest, c!.Id, 0, 0);
        Assert.NotNull(pool);
        Assert.Equal(c.Entrants.Count, pool!.Odds.Count);
        var expected = Contests.OddsPm(LeisureWiring.From(g.St, g.St.Content, null, null, (int)(g.Rt.HourDone / 24)), c).Select(o => Math.Max(1, o.Pm)).ToList();
        Assert.Equal(expected.Count, pool.Odds.Count);
        Assert.True(pool.Stakes.Count > 0, "the townsfolk laid stakes at the draw");
        Assert.All(pool.Stakes, s => Assert.True(s.Side < pool.Odds.Count));
        Assert.Equal(pool.Total(), led.Balance(new PurseId(pool.PurseIndex)).Mites);

        // the hero lays 100 on every runner (so he has backed the winner, whoever it is)
        long hero0 = led.Balance(g.HeroPurse).Mites;
        led.Mint(g.HeroPurse, new Coin(1000), SourceReason.Seed);                                // a test rig's purse, as the other rigs do (the sim itself has no new Mint call)
        long sec = g.Rt.HourDone * 3600 + 4;
        Assert.Equal("vc_contest_closed", g.Do(ViceDesk.Bet(pool.Id, 0, 100, (c.FairDay * 24L + 10) * 3600 + 5)).Message.Key);       // after the play begins: refused
        Assert.Equal("HERO_MAKES_NO_SENSE", g.Do(ViceDesk.Bet(pool.Id, pool.Odds.Count, 100, sec)).Message.Key);                    // no such entrant
        for (int side = 0; side < pool.Odds.Count; side++) Assert.Equal("vc_bet_placed", g.Do(ViceDesk.Bet(pool.Id, side, 100, sec)).Message.Key);
        long laid = 100L * pool.Odds.Count;
        Assert.Equal(hero0 + 1000 - laid, led.Balance(g.HeroPurse).Mites);
        var info = ContestBets.Info(g.St, c.Id)!;
        Assert.True(info.Open); Assert.All(info.HeroStaked, m => Assert.Equal(100, m));
        long rake0 = book.RakeTotal;
        var stakes = pool.Stakes.ToList(); var odds = pool.Odds.ToList(); long total = pool.Total();

        // the day plays out: the pool is paid, empty, the duty is in the treasury and the winners were paid by weight
        g.To(c.FairDay * 24L + 22);
        Assert.True(c.Paid);
        Assert.True(pool.Settled); Assert.Equal(0, led.Balance(new PurseId(pool.PurseIndex)).Mites);
        int winner = c.Entrants.IndexOf(c.Winner); Assert.True(winner >= 0);
        long duty = total * ViceEngine.DutyPct / 100;
        Assert.True(book.RakeTotal >= rake0 + duty, "the duty went to the town's treasury (the day's other pools pay theirs too)");
        long Wt(Stake st) => st.Mites * 1_000_000 / odds[st.Side];
        long winSum = stakes.Where(x => x.Side == winner).Sum(Wt), share = total - duty, paid = 0, heroGot = 0; int last = stakes.FindLastIndex(x => x.Side == winner);
        for (int i = 0; i < stakes.Count; i++)
        {
            if (stakes[i].Side != winner) continue;
            long pay = i == last ? share - paid : share * Wt(stakes[i]) / winSum; paid += pay;
            if (stakes[i].PurseKind == (byte)PurseKind.Person) heroGot += pay;
        }
        output.WriteLine($"winner {winner}, odds {string.Join(",", odds)}, pool {total}, hero got {heroGot} for 100");
        Assert.True(heroGot > 0);
        Assert.Equal(hero0 + 1000 - laid + heroGot, led.Balance(g.HeroPurse).Mites);
        Assert.True(led.Audit().IsConserved);
        Assert.False(ContestBets.Info(g.St, c.Id)!.Open);
    }

    [Fact]
    public void ThePayoutIsByStakeWeighedByTheOdds_ALongShotThatWinsPaysMoreForTheMiteThanAFavouriteDoes()
    {
        var p = new Pool { Id = 1, Kind = PoolKind.Contest, Odds = [800, 200] };
        long fav = p.WeightOf(new Stake(0, 1, 0, 100)), shot = p.WeightOf(new Stake(0, 2, 1, 100));
        Assert.Equal(4, shot / fav);                                                              // the same 100 mites weighs four times as much on the 200-in-1000 runner
        var even = new Pool { Id = 2, Kind = PoolKind.Bout };
        Assert.Equal(100, even.WeightOf(new Stake(0, 1, 0, 100)));                                // a bout or a pit weighs by the stake alone, as before
        var row = new ContestBetRow(1, true, 1000, [new RunnerRow(0, "A", false, 800, 800, 0, 800L * 1_000_000 / 800), new RunnerRow(1, "B", false, 200, 200, 0, 200L * 1_000_000 / 200)]);
        Assert.True(ContestBetRow.Quote(row, 1, 100) > ContestBetRow.Quote(row, 0, 100), "the long shot returns more for the same stake");
        Assert.Equal(0, ContestBetRow.Quote(row, 5, 100));
    }

    [Fact]
    public void TheOddsRoundTripThroughTheSave()
    {
        var b = new ViceBook { NextPool = 2 };
        b.Pools[1] = new Pool { Id = 1, Kind = PoolKind.Contest, Ref = 7, PurseIndex = 3, Odds = [100, 250, 650] };
        b.Pools[1].Stakes.Add(new Stake((byte)PurseKind.Person, 5, 2, 40));
        var back = ViceSave.Capture(b).Restore();
        Assert.Equal([100, 250, 650], back.Pools[1].Odds);
        Assert.Equal(b.Hash(), back.Hash());
        b.Pools[1] = new Pool { Id = 1, Kind = PoolKind.Bout, PurseIndex = 3 };
        Assert.Empty(ViceSave.Capture(b).Restore().Pools[1].Odds);
    }
}
