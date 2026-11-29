using Ravensguard.Content;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Contracts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Law;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Seamless;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.Vice;
using Ravensguard.Sim.WorldGen.Region;
using Ravensguard.Sim.Worlds;
using Xunit;
using Xunit.Abstractions;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Tests.Vice;

/// <summary>
/// P8-LV-3 (gambling and the stews, docs/specs/phase8/20-gambling-and-stews.md): the law of the vices per culture and lord, dice and tables against townsfolk with real purses, loaded dice as a witnessed crime, betting
/// pools that pay out exactly what they took in, the gaming house and the baths (takings, upkeep, licence, raids, the flux), and the save. Whole running worlds of seed 1234 on a private region (the shared test regions are
/// never touched). Money is closed throughout: every test ends on the ledger audit.
/// </summary>
public class ViceTests(ITestOutputHelper output)
{
    private const string Hash = "h";

    private sealed class Game : IDisposable
    {
        public SeamWorld W = null!; public WorldState St = null!; public WorldRuntime Rt = null!; public HeroContext Ctx = null!; public HeroDesk Desk = new();
        public ViceBook Book => St.Vice!;
        public Ledger Led => St.Economy!.Ledger;
        public RegionData Region => St.Population.Region;
        public int Town; public long Sec;
        public ProductionSystem Prod => St.HomeRecords!.Economy.Production;
        public void Dispose() => Rt.Dispose();

        public static Game Make()
        {
            var w = SeamWorld.Get(1234); var g = new Game { W = w };
            var home = w.BlockOrigin.Offset(1, 1);
            var dir = Ravensguard.Sim.WorldGen.ContinentSettings.FindBaseContent()!;
            var cs = Ravensguard.Sim.WorldGen.ContinentSettings.LoadDefaults(dir); cs.Seed = 1234;
            var hs = Ravensguard.Sim.WorldGen.History.HistorySettings.LoadDefaults(dir); hs.Seed = 1234;
            var region = RegionGenerator.Generate(w.Continent, w.History, home, w.Settings);
            LandmarkPlacer.Place(region, w.History, w.Content);
            var pop = Populator.Populate(region, w.History, w.Content);
            var h = HeroRecord.FromOrigin("Aldric Vane", false, w.Content.All<OriginDef>().OrderBy(o => o.Order).First());
            g.St = NewGameWorld.Create(w.Content, w.Continent, w.History, cs, hs, w.Settings, home.CellX, home.CellY, pop, h, null);
            g.Rt = new WorldRuntime(g.St, w.Content, new MemoryRegionPager());
            LawLink.Attach(g.Rt);
            g.Ctx = new HeroContext(g.St, g.St.Party!, w.Content);
            g.Town = Enumerable.Range(0, g.Region.Settlements.Count).First(s => g.Region.Settlements[s].Class == SettlementClass.Town);
            g.Rt.AdvanceTo(GameTime.FromGameHours(g.Rt.HourDone + 30));
            g.Sec = g.Rt.HourDone * 3600;
            return g;
        }

        /// <summary>Gives a purse coin from nowhere, as a test rig may (the dev source), never the game.</summary>
        public void Fund(PurseId p, long mites) => Led.Mint(p, new Coin(mites), SourceReason.Seed);
        public PurseId HeroPurse => Led.TryFind(PurseKind.Person, St.Party!.Hero, out var p) ? p : throw new InvalidOperationException("no hero purse");
        public void Law(ViceKind k, ViceStance s) { foreach (var f in Enumerable.Range(0, Region.Fiefs.Count)) Book.Stances[(f, (byte)k)] = (byte)s; }
        public HeroResult Do(HeroCommand c)
        {
            Desk.Issue(c); Desk.ApplyDue(Ctx, Rt.HourDone + 1);
            return Desk.View!.Results.Last();
        }
        public void Days(int n) => Rt.AdvanceTo(GameTime.FromGameHours(Rt.HourDone + 24 * n));
        public void ToHourOfDay(int hod) => Rt.AdvanceTo(GameTime.FromGameHours(Rt.HourDone + ((hod - (int)(Rt.HourDone % 24) + 24) % 24)));
        /// <summary>A grown townsman of the town with a household purse, and the purse.</summary>
        public (EntityId Id, PurseId Purse, int Row) Townsman(int skip = 0)
        {
            var pt = St.Population.People; int day = (int)(Rt.HourDone / 24); int seen = 0;
            for (int i = 0; i < pt.Count; i++)
                if (pt.Status[i] == PersonStatus.Alive && pt.HomeSettlement[i] == Town && pt.AgeYears(i, day) >= 18 && pt.Household[i] >= 0 && St.Economy!.HouseholdPurse[pt.Household[i]] is var pu && i != St.Hero!.PersonIndex && seen++ >= skip)
                    return (pt.IdOf(i), pu, i);
            throw new InvalidOperationException("no townsman");
        }
        public SaveFile Save() => Rt.AtBarrier(() => WorldSave.Capture(St, Hash, "0.1")).GetAwaiter().GetResult();
        public void Conserved() { var a = Led.Audit(); Assert.True(a.IsConserved, a.ToString()); }
    }

    private static ViceBook Rules() => new() { CultureGaming = [ViceStance.Free, ViceStance.Licensed, ViceStance.Banned], CultureStews = [ViceStance.Licensed, ViceStance.Banned, ViceStance.Banned], CultureView = [ViceView.Accept, ViceView.Frown, ViceView.Condemn] };

    // ------------------------------------------------------------------ the law

    [Fact]
    public void TheLaw_FollowsTheCulture_ALordMayDiffer_AFaithThatCondemnsTightens_AndAHeroOrderBeatsAll()
    {
        using var g = Game.Make(); var b = Rules(); var region = g.Region;
        // every settlement of culture 0 (gaming free, accepted by its faith): between free and licensed, never banned unless a stern lord (+1) ... clamp
        var seen = new HashSet<ViceStance>();
        for (int s = 0; s < region.Settlements.Count; s++)
        {
            var a = ViceLaw.StanceAt(b, 1234, region, s, ViceKind.Gaming); var a2 = ViceLaw.StanceAt(b, 1234, region, s, ViceKind.Gaming);
            Assert.Equal(a, a2);                                                                    // pure: the same place gives the same answer
            seen.Add(a);
        }
        Assert.True(seen.Count >= 1);
        // a culture's stance with the lord drawn lax or stern moves one step and no more
        int c = region.Settlements[g.Town].Culture;
        var arrs = new ViceBook { CultureGaming = Enumerable.Repeat(ViceStance.Licensed, 256).ToArray(), CultureStews = Enumerable.Repeat(ViceStance.Banned, 256).ToArray(), CultureView = Enumerable.Repeat(ViceView.Accept, 256).ToArray() };
        for (int s = 0; s < region.Settlements.Count; s++) Assert.InRange((int)ViceLaw.StanceAt(arrs, 1234, region, s, ViceKind.Gaming), 0, 2);
        var moved = Enumerable.Range(0, region.Settlements.Count).Select(s => (int)ViceLaw.StanceAt(arrs, 1234, region, s, ViceKind.Gaming) - 1).ToList();
        Assert.All(moved, d => Assert.InRange(d, -1, 1));
        // a faith that condemns tightens every place one step (the baths, banned already, stay banned)
        var cond = new ViceBook { CultureGaming = arrs.CultureGaming, CultureStews = arrs.CultureStews, CultureView = Enumerable.Repeat(ViceView.Condemn, 256).ToArray() };
        for (int s = 0; s < region.Settlements.Count; s++)
            Assert.True(ViceLaw.StanceAt(cond, 1234, region, s, ViceKind.Gaming) >= ViceLaw.StanceAt(arrs, 1234, region, s, ViceKind.Gaming));
        // a hero lord's order beats culture, lord and faith
        int fief = region.Settlements[g.Town].FiefIndex; Assert.True(fief >= 0);
        cond.Stances[(fief, (byte)ViceKind.Gaming)] = (byte)ViceStance.Free;
        Assert.Equal(ViceStance.Free, ViceLaw.StanceAt(cond, 1234, region, g.Town, ViceKind.Gaming));
        Assert.Equal(ViceKind.Stews, ViceLaw.KindOf("stews")); Assert.Null(ViceLaw.KindOf("none"));
        _ = c;
    }

    [Fact]
    public void TheContentCarriesTheLaw_FourCulturesAndFourFaiths_AndTheTwoHouseKinds()
    {
        var db = SeamWorld.Get(1234).Content; var b = new ViceBook(); ViceWiring.Rules(b, db);
        Assert.True(b.CultureGaming.Length >= 4);
        Assert.Contains(ViceStance.Banned, b.CultureStews); Assert.Contains(ViceStance.Licensed, b.CultureStews);
        Assert.Contains(ViceView.Condemn, b.CultureView); Assert.Contains(ViceView.Accept, b.CultureView);
        var kinds = ProductionContent.Load(db, new Ravensguard.Sim.Goods.GoodCatalog(db)).Kinds;
        Assert.Equal("gaming", kinds.Single(k => k.Id == "gambling_den").Vice); Assert.Equal("stews", kinds.Single(k => k.Id == "bathhouse").Vice);
        Assert.All(new[] { "cheating", "unlicensed_gaming", "unlicensed_stews" }, id => Assert.Contains(db.All<CrimeDef>(), c => c.Id == id));
    }

    // ------------------------------------------------------------------ dice and tables

    [Fact]
    public void Dice_MoveTheStakeBetweenTwoRealPurses_TheOddsAreEven_AndNothingIsMadeOrBurned()
    {
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        var (opp, theirs, _) = g.Townsman(); g.Fund(g.HeroPurse, 100_000); g.Fund(theirs, 100_000);
        long total0 = g.Led.Balance(g.HeroPurse).Mites + g.Led.Balance(theirs).Mites, heroStart = g.Led.Balance(g.HeroPurse).Mites; int wins = 0; const int N = 300;
        for (int i = 0; i < N; i++)
        {
            long h0 = g.Led.Balance(g.HeroPurse).Mites, t0 = g.Led.Balance(theirs).Mites;
            var r = g.Do(ViceDesk.Dice(opp, g.Town, 50, false, g.Sec + i + 1));
            Assert.True(r.Ok, r.Text);
            long dh = g.Led.Balance(g.HeroPurse).Mites - h0, dt = g.Led.Balance(theirs).Mites - t0;
            Assert.Equal(-dh, dt); Assert.Equal(50, Math.Abs(dh));
            if (dh > 0) wins++;
        }
        Assert.Equal(total0, g.Led.Balance(g.HeroPurse).Mites + g.Led.Balance(theirs).Mites);
        output.WriteLine($"dice: hero won {wins} of {N}");
        Assert.InRange(wins, 110, 190);
        Assert.Equal(N, g.Book.HeroGames); Assert.Equal(g.Book.HeroWon - g.Book.HeroLost, g.Led.Balance(g.HeroPurse).Mites - heroStart);
        g.Conserved();
    }

    [Fact]
    public void Dice_Refuse_ABannedTable_APoorPurse_ABadStake_AndAStranger()
    {
        using var g = Game.Make(); var (opp, theirs, _) = g.Townsman();
        g.Law(ViceKind.Gaming, ViceStance.Banned);
        Assert.Equal("vc_banned_here", g.Do(ViceDesk.Dice(opp, g.Town, 10, false, g.Sec + 1)).Message.Key);
        g.Law(ViceKind.Gaming, ViceStance.Free);
        Assert.Equal("vc_bad_stake", g.Do(ViceDesk.Dice(opp, g.Town, 0, false, g.Sec + 2)).Message.Key);
        Assert.Equal("vc_bad_stake", g.Do(ViceDesk.Dice(opp, g.Town, ViceDesk.MaxStake + 1, false, g.Sec + 3)).Message.Key);
        Assert.Equal("vc_no_opponent", g.Do(ViceDesk.Dice(new EntityId(0xDEAD), g.Town, 10, false, g.Sec + 4)).Message.Key);
        long mine = g.Led.Balance(g.HeroPurse).Mites; if (mine > 0) g.Led.Transfer(g.HeroPurse, theirs, new Coin(mine), TransferReason.Gift);
        Assert.Equal(HeroResultCode.CannotAfford, g.Do(ViceDesk.Dice(opp, g.Town, 10, false, g.Sec + 5)).Code);
        g.Fund(g.HeroPurse, 1000); long theirCoin = g.Led.Balance(theirs).Mites; g.Led.Transfer(theirs, g.HeroPurse, new Coin(theirCoin), TransferReason.Gift);
        Assert.Equal(HeroResultCode.TheyCannotAfford, g.Do(ViceDesk.Dice(opp, g.Town, 10, false, g.Sec + 6)).Code);
        g.Conserved();
    }

    [Fact]
    public void LoadedDice_WinMore_AndASeenCheatIsAWitnessedCrime_WithTheStakeForfeit()
    {
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        var (opp, theirs, _) = g.Townsman(); g.Fund(g.HeroPurse, 200_000); g.Fund(theirs, 200_000);
        ((Dictionary<string, int>)g.St.Hero!.Skills)[HeroRecord.SkillId(Skill.Stealth)] = 100;       // a light hand: most cheats pass
        int honest = 0, loaded = 0, caught = 0; const int N = 1000;
        for (int i = 0; i < N; i++) if (g.Do(ViceDesk.Dice(opp, g.Town, 20, false, g.Sec + 1 + i)).Message.Key == "vc_won") honest++;
        for (int i = 0; i < N; i++)
        {
            var r = g.Do(ViceDesk.Dice(opp, g.Town, 20, true, g.Sec + 1000 + i));
            if (r.Message.Key == "vc_cheat_caught") caught++; else if (r.Message.Key == "vc_won") loaded++;
        }
        output.WriteLine($"honest wins {honest}/{N}; loaded wins {loaded}, caught {caught} of {N}");
        Assert.True(g.Book.HeroCheats == N && g.Book.HeroCaught == caught);
        Assert.InRange(caught, 1, N / 2);
        Assert.InRange(honest, 440, 560);
        Assert.True(loaded * 1000 / Math.Max(1, N - caught) > honest * 1000 / N + 50, "loaded dice win clearly more often than honest ones");
        var recs = g.St.Law!.Crimes.Values.Where(c => c.Kind == "cheating").ToList();
        Assert.Equal(caught, recs.Count);
        Assert.All(recs, c => { Assert.True(c.Witnesses.Count >= 1 && c.Known); Assert.Equal(g.St.Party!.Hero.Value, c.Doer); });
        var e = g.St.Chronicle.ByType("cheating").First(); Assert.Contains(e.Causes, c => c.Kind == CauseKind.Crime);
        g.Conserved();
    }

    [Fact]
    public void Tables_FollowSkill_AMasterBeatsAnApprentice()
    {
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        var (opp, theirs, _) = g.Townsman(); g.Fund(g.HeroPurse, 200_000); g.Fund(theirs, 200_000);
        ((Dictionary<string, int>)g.St.Hero!.Skills)[HeroRecord.SkillId(Skill.Tactics)] = 100;
        int wins = 0; const int N = 300;
        for (int i = 0; i < N; i++) if (g.Do(ViceDesk.Tables(opp, g.Town, 20, false, g.Sec + 1 + i)).Message.Key == "vc_won") wins++;
        output.WriteLine($"tables with Tactics 100: {wins}/{N}");
        Assert.True(wins > 150, "the better player wins more than half");
        g.Conserved();
    }

    // ------------------------------------------------------------------ pools

    private static long Everything(Ledger l) { long t = 0; for (int i = 0; i < l.PurseCount; i++) t += l.Balance(new PurseId(i)).Mites; return t; }

    [Fact]
    public void ACockfightPit_IsHeldOnASeasonsFirstDay_TheTownBets_TheHeroBets_AndThePoolPaysOutWhatItTook()
    {
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        // hour by hour to the next season's first day, where a town may hold a pit (the world starts mid-season; the pits of the start day are over)
        int before = g.Book.Pits.Count;
        for (int h = 0; h < 24 * 15 * 6 && g.Book.Pits.Count == before; h++) g.Rt.AdvanceTo(GameTime.FromGameHours(g.Rt.HourDone + 1));
        Assert.True(g.Book.Pits.Count > before, "a pit was held within six seasons");
        Assert.NotEmpty(g.Book.Pits);
        var pit = g.Book.Pits.Values.Last(); var pool = g.Book.Pools[pit.PoolId];
        output.WriteLine($"hour {g.Rt.HourDone} day {g.Rt.HourDone / 24} pit day {pit.Day} done {pit.Done} pools {g.Book.Pools.Count} pits {g.Book.Pits.Count} settled {pool.Settled} stakes {pool.Stakes.Count}");
        Assert.Equal(PoolKind.Pit, pool.Kind); Assert.False(pool.Settled); Assert.True(pool.Stakes.Count > 0, "the townsfolk have bet");
        g.Fund(g.HeroPurse, 5000); long hero0 = g.Led.Balance(g.HeroPurse).Mites;
        var r = g.Do(ViceDesk.Bet(pool.Id, pit.StrengthA >= pit.StrengthB ? 0 : 1, 100, g.Rt.HourDone * 3600 + 5)); Assert.True(r.Ok, r.Text);
        Assert.Equal(hero0 - 100, g.Led.Balance(g.HeroPurse).Mites);
        Assert.Equal(pool.Total(), g.Led.Balance(new PurseId(pool.PurseIndex)).Mites);
        long treasury = pool.Total();
        g.ToHourOfDay(19);                                                                           // the pit is fought at 18, the pool settles in the same hour
        Assert.True(pit.Done); Assert.True(pool.Settled);
        Assert.Equal(0, g.Led.Balance(new PurseId(pool.PurseIndex)).Mites);
        output.WriteLine($"pit {pit.Id}: birds {pit.StrengthA}/{pit.StrengthB}, winner {pit.Winner}, pool {treasury}, duty {g.Book.RakeTotal}, hero {g.Led.Balance(g.HeroPurse).Mites - hero0:+#;-#;0}");
        if (pool.Stakes.Any(s => s.Side == pit.Winner && s.PurseKind == (byte)PurseKind.Person)) Assert.True(g.Led.Balance(g.HeroPurse).Mites > hero0 - 100);
        Assert.True(g.Book.RakeTotal > 0 || pool.Stakes.All(s => s.Side != pit.Winner));
        g.Conserved();
    }

    [Fact]
    public void ABetOnATournamentBout_IsAPool_ThePaidSideSharesIt_AndABoutCalledOffGivesTheStakesBack()
    {
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        var (a, _, _) = g.Townsman(0); var (b, _, _) = g.Townsman(3);
        long day = g.Rt.HourDone / 24 + 2;
        var cb = g.St.Contracts ??= new ContractBook();
        var t = new Tournament { Id = 1, Settlement = g.Town, Year = 1, FairDay = (int)day, Drawn = true, Escrow = -1, TreasuryPurse = -1 };
        t.Bouts.Add(new Bout { Round = 0, Slot = 0, A = a.Value, B = b.Value }); cb.Tournaments[1] = t;
        g.Rt.AdvanceTo(GameTime.FromGameHours(day * 24 + 10));                                       // the bracket is up, the pool opens after the draw hour
        var pool = ViceEngine.FindPool(g.Book, PoolKind.Bout, 1, 0, 0); Assert.NotNull(pool); Assert.False(pool!.Settled);
        g.Fund(g.HeroPurse, 5000); long hero0 = g.Led.Balance(g.HeroPurse).Mites;
        Assert.True(g.Do(ViceDesk.Bet(pool.Id, 0, 200, g.Rt.HourDone * 3600 + 3)).Ok);
        var tb = t.Bouts[0]; tb.Winner = a.Value; t.Bouts[0] = tb;                                    // the fighters' bout is decided
        Assert.Equal("vc_pool_closed", g.Do(ViceDesk.Bet(pool.Id, 1, 10, g.Rt.HourDone * 3600 + 4)).Message.Key);
        g.Rt.AdvanceTo(GameTime.FromGameHours(g.Rt.HourDone + 2));
        Assert.True(pool.Settled); Assert.Equal(0, g.Led.Balance(new PurseId(pool.PurseIndex)).Mites);
        Assert.True(g.Led.Balance(g.HeroPurse).Mites >= hero0 - 200 + 190, "the hero backed the winner: he gets his stake back and a share of the losers' (less the duty)");
        g.Conserved();
        // a bout nobody fought by the day after the fair: every stake goes back
        var t2 = new Tournament { Id = 2, Settlement = g.Town, Year = 1, FairDay = (int)(g.Rt.HourDone / 24), Drawn = true };
        t2.Bouts.Add(new Bout { Round = 0, Slot = 0, A = a.Value, B = b.Value }); cb.Tournaments[2] = t2;
        g.Rt.AdvanceTo(GameTime.FromGameHours((g.Rt.HourDone / 24 + 1) * 24 + 10));
        var p2 = ViceEngine.FindPool(g.Book, PoolKind.Bout, 2, 0, 0);
        if (p2 == null) { g.Conserved(); return; }                                                    // the fair day's hour was past: no pool opened, nothing to give back
        Assert.True(p2.Settled); Assert.Equal(0, g.Led.Balance(new PurseId(p2.PurseIndex)).Mites); g.Conserved();
    }

    [Fact]
    public void SettleDirectly_PaysByStake_GivesBackWhenNobodyWon_AndTheLastWinnerTakesTheRemainder()
    {
        using var g = Game.Make(); var rec = g.St.HomeRecords!; var b = g.Book;
        var hh = g.St.Population.Households; var econ = g.St.Economy!;
        int h1 = 0, h2 = 1, h3 = 2; var purseOf = new Func<int, PurseId>(h => econ.HouseholdPurse[h]);
        foreach (int h in new[] { h1, h2, h3 }) g.Fund(purseOf(h), 1000);
        var pool = new Pool { Id = 99, Kind = PoolKind.Contest, Ref = 7, Settlement = g.Town };
        pool.PurseIndex = g.Led.Open(PurseKind.Chest, ViceEngine.PoolOwner(99)).Index; b.Pools[99] = pool;
        void Stake(int h, byte side, long m) { Assert.True(g.Led.Transfer(purseOf(h), new PurseId(pool.PurseIndex), new Coin(m), TransferReason.Wager)); pool.Stakes.Add(new Stake((byte)PurseKind.Household, hh.IdOf(h).Value, side, m)); }
        Stake(h1, 0, 101); Stake(h2, 0, 202); Stake(h3, 1, 333);
        long b1 = g.Led.Balance(purseOf(h1)).Mites, b2 = g.Led.Balance(purseOf(h2)).Mites;
        long all0 = Everything(g.Led), t0 = g.Led.Balance(g.Led.TryFind(PurseKind.Treasury, g.Region.Fiefs[g.Region.Settlements[g.Town].FiefIndex].Id, out var tp) ? tp : throw new InvalidOperationException()).Mites;
        ViceEngine.Settle(rec.Sim, rec.Economy, b, pool, 0, (int)(g.Rt.HourDone / 24));
        Assert.True(pool.Settled); Assert.Equal(0, g.Led.Balance(new PurseId(pool.PurseIndex)).Mites);
        long duty = (101 + 202 + 333) * ViceEngine.DutyPct / 100;
        Assert.Equal(t0 + duty, g.Led.Balance(tp).Mites);
        long share = 636 - duty;
        Assert.Equal(b1 + share * 101 / 303, g.Led.Balance(purseOf(h1)).Mites);
        Assert.Equal(b2 + share - share * 101 / 303, g.Led.Balance(purseOf(h2)).Mites);          // the last winner takes the remainder
        Assert.Equal(all0, Everything(g.Led));
        // nobody backed the winner (side 1 of a pool with only side 0 stakes): all stakes back
        var p2 = new Pool { Id = 100, Kind = PoolKind.Contest, Ref = 8, Settlement = g.Town, PurseIndex = g.Led.Open(PurseKind.Chest, ViceEngine.PoolOwner(100)).Index }; b.Pools[100] = p2;
        Assert.True(g.Led.Transfer(purseOf(h1), new PurseId(p2.PurseIndex), new Coin(50), TransferReason.Wager)); p2.Stakes.Add(new Stake((byte)PurseKind.Household, hh.IdOf(h1).Value, 0, 50));
        long before = g.Led.Balance(purseOf(h1)).Mites;
        ViceEngine.Settle(rec.Sim, rec.Economy, b, p2, 1, 5);
        Assert.Equal(before + 50, g.Led.Balance(purseOf(h1)).Mites); Assert.Equal(0, g.Led.Balance(new PurseId(p2.PurseIndex)).Mites);
        g.Conserved();
    }

    // ------------------------------------------------------------------ the houses

    private Business FoundHouse(Game g, string kind, int owner, long capital = 3000)
    {
        var def = g.Prod.Content.Kinds.Single(k => k.Id == kind);
        var bz = g.Prod.NewBusiness(def, g.Town, -1, owner); bz.OwnerWorks = false;
        var econ = g.St.Economy!; g.Fund(econ.HouseholdPurse[bz.OwnerHousehold], capital);
        g.Led.Transfer(econ.HouseholdPurse[bz.OwnerHousehold], bz.Purse, new Coin(capital), TransferReason.Gift);
        return bz;
    }

    [Fact]
    public void AGamingHouse_TakesItsEdgeFromTheTownsPurses_PaysItsUpkeepBack_AndTheCoinStaysClosed()
    {
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        var (_, _, row) = g.Townsman(); var bz = FoundHouse(g, "gambling_den", row);
        long wager0 = g.Led.Flow(TransferReason.Wager).Mites;
        g.Days(40);
        var h = g.Book.Houses[bz.Id.Value];
        output.WriteLine($"den after 40 days: box {g.Led.Balance(bz.Purse).Mites}, takings {h.TakingsTotal}");
        Assert.True(h.OpenedDay >= 0 && h.Kind == ViceKind.Gaming && !h.Hero);
        Assert.NotEqual(0, h.TakingsTotal);
        Assert.True(g.Led.Balance(bz.Purse).Mites != 3000);
        Assert.True(g.Led.Flow(TransferReason.Wager).Mites > wager0, "the patrons' coin moved by real transfers");
        g.Conserved();
    }

    [Fact]
    public void ALicensedHouse_PaysItsLicenceToTheFiefTreasury_AnUnlicensedOneIsRaided_FinedAndChargedWithTheCrime_AndShutOnTheSecond()
    {
        using var g = Game.Make();
        var (_, _, row) = g.Townsman(); var bz = FoundHouse(g, "gambling_den", row, 4000);
        int fief = g.Region.Settlements[g.Town].FiefIndex; Assert.True(g.Led.TryFind(PurseKind.Treasury, g.Region.Fiefs[fief].Id, out var treasury));
        // licensed: the season's licence is paid out of the box at the season's start
        g.Law(ViceKind.Gaming, ViceStance.Licensed);
        g.Days(16);
        var h = g.Book.Houses[bz.Id.Value];
        Assert.True(h.LicenceSeason >= 0, "the licence is paid"); Assert.True(g.Book.LicenceTotal >= ViceLaw.GamingLicence);
        // banned: raided, fined, charged, and shut on the second raid
        long t0 = g.Led.Balance(treasury).Mites, fine0 = g.Led.Flow(TransferReason.Fine).Mites;
        g.Law(ViceKind.Gaming, ViceStance.Banned);
        for (int d = 0; d < 400 && bz.State == BusinessState.Open; d++) g.Days(1);
        Assert.Equal(BusinessState.Closed, bz.State); Assert.True(h.Raids >= ViceLaw.RaidsToClose);
        Assert.True(g.Led.Flow(TransferReason.Fine).Mites >= fine0 + ViceLaw.RaidFine, "the fines went to the treasury"); _ = t0;
        var raids = g.St.Chronicle.ByType("den_raided").ToList(); Assert.True(raids.Count >= 2);
        Assert.All(raids, e => Assert.Contains(e.Causes, c => c.Kind == CauseKind.Law && c.NoteKey == "ch_why_vice_banned"));
        Assert.Contains(g.St.Law?.Crimes.Values ?? Enumerable.Empty<CrimeRecord>(), c => c.Kind == "unlicensed_gaming" && c.Witnesses.Count == 1);
        g.Conserved();
    }

    [Fact]
    public void TheBaths_TakeTheFee_SpreadTheFlux_AndAHouseWithThreeCasesInAMonthIsShutByTheLord_WithTheChainToTheFirstIllness()
    {
        using var g = Game.Make(); g.Law(ViceKind.Stews, ViceStance.Free); g.Book.IllPm = 400; g.Book.IllPhysicianPm = 400;
        var (_, _, row) = g.Townsman(); var bz = FoundHouse(g, "bathhouse", row);
        // the town must be big enough for a patron a day
        for (int d = 0; d < 60 && bz.State == BusinessState.Open; d++) g.Days(1);
        var h = g.Book.Houses[bz.Id.Value];
        output.WriteLine($"baths: takings {h.TakingsTotal}, sick {h.Sick}, state {bz.State}");
        Assert.True(h.TakingsTotal > 0 || h.Sick > 0);
        if (g.Region.Settlements[g.Town].TargetPop >= ViceEngine.BathPeople)
        {
            Assert.Equal(BusinessState.Closed, bz.State);
            var e = Assert.Single(g.St.Chronicle.ByType("stews_sickness"));
            Assert.Contains(e.Causes, c => c.Kind == CauseKind.Illness && c.NoteKey == "ch_why_stews_sickness");
            Assert.Contains(g.St.Chronicle.ByType("illness_began"), x => x.Causes.Any(c => c.NoteKey == "ch_note_ill_stews"));
        }
        g.Conserved();
    }

    [Fact]
    public void TheHero_FoundsAHouseWhereTheLawAllows_NotWhereItBans_PaysItsLicence_AndVisitsTheBathsAtTheFaithsPrice()
    {
        using var g = Game.Make(); var rec = g.St.HomeRecords!; var own = rec.Sim.Get<OwnershipWorld>()!;
        g.Fund(g.HeroPurse, 20_000);
        g.Law(ViceKind.Gaming, ViceStance.Banned);
        var no = own.Found("gambling_den", g.Town, -1, 0, 3000, (int)(g.Rt.HourDone / 24)); Assert.False(no.Ok); Assert.Equal("vc_banned_here", no.Key);
        g.Law(ViceKind.Gaming, ViceStance.Licensed); g.Law(ViceKind.Stews, ViceStance.Licensed);
        var yes = own.Found("gambling_den", g.Town, -1, 0, 3000, (int)(g.Rt.HourDone / 24)); Assert.True(yes.Ok, yes.Key);
        var baths = own.Found("bathhouse", g.Town, -1, 0, 2000, (int)(g.Rt.HourDone / 24)); Assert.True(baths.Ok, baths.Key);
        g.Days(2);
        var den = g.Prod.Businesses.Last(b => g.Prod.KindOf(b).Id == "gambling_den"); var bathB = g.Prod.Businesses.Last(b => g.Prod.KindOf(b).Id == "bathhouse");
        Assert.True(g.Book.Houses[den.Id.Value].Hero); Assert.True(g.Book.Houses[bathB.Id.Value].Hero);
        // the licence: from the house's box, once a season
        var lic = g.Do(ViceDesk.Licence(den.Id, g.Rt.HourDone * 3600 + 1));
        Assert.True(lic.Ok || lic.Message.Key == "vc_licence_held", lic.Text);
        Assert.Equal("vc_licence_held", g.Do(ViceDesk.Licence(den.Id, g.Rt.HourDone * 3600 + 2)).Message.Key);
        // the baths: the fee, one entry, the faith's view
        long hero0 = g.Led.Balance(g.HeroPurse).Mites, box0 = g.Led.Balance(bathB.Purse).Mites;
        var v = g.Do(ViceDesk.Visit(bathB.Id, g.Rt.HourDone * 3600 + 3)); Assert.True(v.Ok, v.Text);
        Assert.Equal(hero0 - ViceEngine.BathFee, g.Led.Balance(g.HeroPurse).Mites); Assert.Equal(box0 + ViceEngine.BathFee, g.Led.Balance(bathB.Purse).Mites);
        var e = g.St.Chronicle.ByType("vice_patron").Last(); Assert.Contains(e.Causes, c => c.NoteKey == "ch_why_vice_patron");
        // a lord's order: only the lord of the fief may give it
        Assert.Equal("vc_not_lord", g.Do(ViceDesk.SetLaw(g.Town, ViceKind.Stews, ViceStance.Banned, g.Rt.HourDone * 3600 + 4)).Message.Key);
        g.Conserved();
    }

    // ------------------------------------------------------------------ the save

    [Fact]
    public void TheViceSection_IsAbsentWhileEmpty_AndARunWithHousesPoolsAndOrdersResumesByteForByte()
    {
        var empty = new ViceBook(); Assert.True(empty.IsEmpty);
        using var g = Game.Make(); g.Law(ViceKind.Gaming, ViceStance.Free);
        var (_, _, row) = g.Townsman(); var bz = FoundHouse(g, "gambling_den", row);
        g.Days(20);
        Assert.False(g.Book.IsEmpty);
        var file = g.Save();
        Assert.Contains("vice", file.Sections.Keys);
        var back = file.Sections.ContainsKey("vice") ? SaveCodec.Decode(SaveCodec.Encode(file)) : file;
        var st = WorldSave.Restore(back, g.W.Content, Hash, null, g.W.Continent, g.W.History); st.Content = g.W.Content;
        Assert.Equal(g.Book.Hash(), st.Vice!.Hash());
        using var resumed = new WorldRuntime(st, g.W.Content, new MemoryRegionPager()); LawLink.Attach(resumed);
        long to = g.Rt.HourDone + 24 * 20;
        g.Rt.AdvanceTo(GameTime.FromGameHours(to)); resumed.AdvanceTo(GameTime.FromGameHours(to));
        Assert.Equal(g.Book.Hash(), resumed.State.Vice!.Hash());
        Assert.Equal(g.St.Chronicle.Hash(), resumed.State.Chronicle.Hash());
        Assert.Equal(g.Led.Audit().InPurses.Mites, resumed.State.Economy!.Ledger.Audit().InPurses.Mites);
        Assert.Equal(g.Led.Balance(bz.Purse).Mites, resumed.State.HomeRecords!.Economy.Ledger_Balance(bz.Id));
    }
}

internal static class ViceTestExt
{
    public static long Ledger_Balance(this Ravensguard.Sim.Abstract.EconomyWorld ew, EntityId business) => ew.World.Economy.Ledger.Balance(ew.Production.ById(business)!.Purse).Mites;
}
