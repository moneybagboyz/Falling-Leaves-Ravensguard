using Ravensguard.Content;
using Ravensguard.Sim.Combat;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Combat.Melee2;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.Leisure;

/// <summary>P8-LV-5 fair contests (docs/specs/phase8/21-bees-contests-minstrels.md section 3): BM-13 to BM-22. The purse comes from a real treasury and goes to the winner; nothing is minted.</summary>
[Collection("fight")]
public class ContestTests(FightFixture fx, ITestOutputHelper output)
{
    private static readonly int FairDay = LeisureRig.Day(2, 8);

    private static LeisureRig Rig(ulong seed = 11, long treasury = 200_000, bool archers = true)
    {
        var r = new LeisureRig(seed, treasury);
        r.Fair = new NextFairInfo("spring_fair", 7, ["archery", "wrestling"]);
        // the place's archers and wrestlers: sixteen of them, skilled by their rows
        int n = 0; foreach (var p in r.InSettlement(0).Where(p => p != r.Hero).Take(16)) { r.Skills.Set(p, Skill.Archery, (long)(25 + 4 * n) * CraftMath.MicroPerLevel); r.Skills.Set(p, Skill.Melee, (long)(25 + 4 * (15 - n)) * CraftMath.MicroPerLevel); n++; }
        _ = archers; return r;
    }

    private static void Announce(LeisureRig r) { r.Fair = new NextFairInfo("spring_fair", 7, ["archery", "wrestling"]); Contests.Announce(r.W, r.B.Contests, FairDay - 7); }

    [Fact]
    public void BM13_TheAnnouncement_PutsThePurseOfEachContestIntoAnEscrowChest_FromTheFiefsTreasury()
    {
        var r = Rig(); long total = r.TotalCoin(), t0 = r.L.Balance(r.Treasury).Mites;
        Announce(r);
        Assert.Equal(2, r.B.Contests.Contests.Count); Assert.Equal(2, r.Opened.Count);
        Assert.Equal(t0 - 2 * r.PursePerContest, r.L.Balance(r.Treasury).Mites);
        foreach (var c in r.B.Contests.Contests.Values) { Assert.Equal(r.PursePerContest, r.L.Balance(new PurseId(c.Escrow)).Mites); Assert.Equal(FairDay, c.FairDay); Assert.Equal(0, c.Settlement); Assert.Equal(r.PursePerContest / 20, c.Fee); }
        Assert.Equal(total, r.TotalCoin());
        Contests.Announce(r.W, r.B.Contests, FairDay - 7); Assert.Equal(2, r.B.Contests.Contests.Count);                // once
        Assert.Equal(2, r.Of("contest_announced").Count());
        r.Fair = new NextFairInfo("spring_fair", 6, ["archery"]); Assert.Empty(Contests.Announce(r.W, new ContestBook(), FairDay - 6));  // a week before, not another day
    }

    [Fact]
    public void BM14_WhenTheTreasuryCannotPay_ARichNeighbourDoes_AndWhenNobodyCanThereIsNoContest()
    {
        var r = Rig(treasury: 100); long total = r.TotalCoin();
        foreach (var p in r.InSettlement(0)) { var pp = r.W.PurseOf(p)!.Value; long bal = r.L.Balance(pp).Mites; if (bal > 0 && p != r.Hero) r.L.Transfer(pp, r.HeroPurse, new Coin(bal), TransferReason.Gift); }   // everyone is poor
        Announce(r); Assert.Empty(r.B.Contests.Contests);
        var rich = r.Person(5); r.L.Transfer(r.HeroPurse, r.W.PurseOf(rich)!.Value, new Coin(40_000), TransferReason.Gift);
        Announce(r); Assert.Equal(2, r.B.Contests.Contests.Count);
        Assert.All(r.B.Contests.Contests.Values, c => { Assert.Equal(r.W.PurseOf(rich), r.W.PurseOf(new EntityId(c.Patron))); Assert.Equal(r.W.PurseOf(rich)!.Value.Index, c.SourcePurse); });
        Assert.Equal(total, r.TotalCoin());
        Assert.All(r.Of("contest_announced"), e => Assert.Equal("ch_note_contest_patron", e.Causes[0].NoteKey));
    }

    [Fact]
    public void BM15_AContestWithFewerThanTwoEntrants_IsCalledOff_AndEverythingGoesBack()
    {
        var r = Rig(); r.Fair = new NextFairInfo("spring_fair", 7, ["archery"]); long total = r.TotalCoin(), t0 = r.L.Balance(r.Treasury).Mites;
        Contests.Announce(r.W, r.B.Contests, FairDay - 7); var c = r.B.Contests.Contests.Values.Single();
        foreach (var p in r.InSettlement(0).Where(p => p != r.Hero)) { var pp = r.W.PurseOf(p)!.Value; long bal = r.L.Balance(pp).Mites; if (bal > 0) r.L.Transfer(pp, r.HeroPurse, new Coin(bal), TransferReason.Gift); }    // the place's archers are all broke on the day: none can pay the fee
        t0 = r.L.Balance(r.Treasury).Mites + r.PursePerContest;
        Assert.True(Contests.Enter(r.W, r.B.Contests, c.Id, r.Hero, FairDay - 1)); long afterEntry = r.L.Balance(r.HeroPurse).Mites;
        Contests.Draw(r.W, r.B.Contests, c.Id, FairDay);                                      // nobody can pay the fee: a field of one
        Assert.True(c.Cancelled); Assert.Equal(t0, r.L.Balance(r.Treasury).Mites); Assert.Equal(afterEntry + c.Fee, r.L.Balance(r.HeroPurse).Mites); Assert.Equal(0, r.L.Balance(new PurseId(c.Escrow)).Mites);
        Assert.Equal(total, r.TotalCoin());
    }

    [Fact]
    public void BM16_TheButts_ScoreByTheOneAimRule_ABetterArcherGroupsTighter_AndTheArrowIsDeterministic()
    {
        long Total(int skill) { long t = 0; for (ulong p = 1; p <= 40; p++) t += ArcheryButts.Round(7, 3, p, skill); return t; }
        long low = Total(15), mid = Total(50), high = Total(90);
        output.WriteLine($"40 rounds of nine at skill 15, 50, 90: {low}, {mid}, {high}");
        Assert.True(low < mid && mid < high);
        Assert.Equal(ArcheryButts.Arrow(7, 3, 9, 4, 60), ArcheryButts.Arrow(7, 3, 9, 4, 60));
        Assert.InRange(ArcheryButts.Round(1, 1, 1, 100), 0, 45);
        // the aim cone is the fight's: the instance method and the static rule agree for any input
        var w = fx.World();
        foreach (var skill in new[] { 0, 30, 60, 100 }) Assert.Equal(w.AimSigmaMdeg(skill, false, w.K.AimFullTicks, false, false), ArcheryButts.SigmaMdeg(skill));
        Assert.Equal(w.AimSigmaMdeg(40, true, 0, true, true), FightWorld.AimSigmaFor(w.K, 40, true, 0, true, true));
    }

    [Fact]
    public void BM17_AnArcheryContest_FillsTheField_ShootsTheButts_AndPaysTheBestToTheLetter_FromTheEscrow()
    {
        var r = Rig(); long total = r.TotalCoin(); Announce(r);
        var c = r.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Archery);
        Assert.True(Contests.Enter(r.W, r.B.Contests, c.Id, r.Hero, FairDay - 2));
        long hero0 = r.L.Balance(r.HeroPurse).Mites;
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8);
        Assert.True(c.Drawn); Assert.Equal(Contests.MaxEntrants, c.Entrants.Count); Assert.Contains(r.Hero.Value, c.Entrants);
        Assert.Equal(r.PursePerContest + c.Fee * Contests.MaxEntrants, r.L.Balance(new PurseId(c.Escrow)).Mites);
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 11);
        Assert.False(c.Paid);                                                                  // the hero has not shot
        Assert.True(Contests.Shoot(r.W, r.B.Contests, c.Id, r.Hero, FairDay)); Assert.False(Contests.Shoot(r.W, r.B.Contests, c.Id, r.Hero, FairDay));
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 12);
        Assert.True(c.Paid); Assert.Equal(0, r.L.Balance(new PurseId(c.Escrow)).Mites);
        int best = c.Scores.Max(); Assert.Equal(best, c.Scores[c.Entrants.IndexOf(c.Winner)]);
        Assert.Equal(c.PaidMites, r.PursePerContest + c.Fee * Contests.MaxEntrants);
        Assert.Equal(total, r.TotalCoin()); Assert.Equal(2, r.Settled.Count);               // the wrestling of the day was fought too
        var e = r.Of("contest_won").Single(x => x.Data["kind"] == "archery"); Assert.Equal(c.Winner == r.Hero.Value ? "1" : "0", e.Data["hero"]);
        output.WriteLine($"scores {string.Join(",", c.Scores)} won by {c.Winner} for {c.PaidMites}");
    }

    [Fact]
    public void BM18_TheHerosRoundIsShotForHim_AtTheDaysEnd_IfHeDidNot()
    {
        var r = Rig(); Announce(r); var c = r.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Archery);
        Contests.Enter(r.W, r.B.Contests, c.Id, r.Hero, FairDay - 1);
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8); Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 14);
        Assert.False(c.Paid); Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 20);
        Assert.True(c.Paid); Assert.All(c.Scores, s => Assert.True(s >= 0));
        long micro = r.Skills.Micro(r.Person(10), Skill.Archery); Assert.True(micro > 0);
    }

    [Fact]
    public void BM19_AWrestlingBracket_IsDrawnByTheBracketStream_AndPaysTheFinalsWinner()
    {
        var r = Rig(); long total = r.TotalCoin(); Announce(r);
        var c = r.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Wrestling);
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8);
        Assert.True(c.Drawn); Assert.Equal(4, c.Bouts.Count(b => b.Round == 0));
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 12);
        Assert.True(c.Paid); Assert.Equal(7, c.Bouts.Count); Assert.Contains(c.Winner, c.Entrants);
        Assert.Equal(c.Winner, c.Bouts.Last().Winner); Assert.Equal(0, r.L.Balance(new PurseId(c.Escrow)).Mites); Assert.Equal(total, r.TotalCoin());
        // two runs of the same world draw the same bracket and the same winner
        var r2 = Rig(); Announce(r2); var c2 = r2.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Wrestling);
        Contests.OnHour(r2.W, r2.B.Contests, FairDay * 24L + 8); Contests.OnHour(r2.W, r2.B.Contests, FairDay * 24L + 12);
        Assert.Equal(c.Winner, c2.Winner); Assert.Equal(c.Bouts.Select(b => (b.A, b.B, b.Winner)), c2.Bouts.Select(b => (b.A, b.B, b.Winner)));
        long micro = r.Skills.Micro(c.Entrants.First(e => e != r.Hero.Value) is var x ? new EntityId(x) : r.Hero, Skill.Melee); Assert.True(micro > 0);
    }

    [Fact]
    public void BM20_TheHerosBoutWaitsForTheFightsRecord_AForgedResultChangesNothing_AndTheDaysEndSettlesIt()
    {
        var r = Rig(); Announce(r); var c = r.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Wrestling);
        Contests.Enter(r.W, r.B.Contests, c.Id, r.Hero, FairDay - 1);
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8); Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 12);
        Assert.False(c.Paid);                                                                  // the hero's bout is not fought
        var hb = c.Bouts.First(b => b.A == r.Hero.Value || b.B == r.Hero.Value); var foe = hb.A == r.Hero.Value ? hb.B : hb.A;
        Assert.False(Contests.ReportBout(r.W, r.B.Contests, c.Id, hb.Round, hb.Slot, r.Hero, FairDay));                 // no record: forged
        Assert.False(Contests.ReportBout(r.W, r.B.Contests, c.Id, 0, 99, r.Hero, FairDay));                            // no such bout
        r.Records = (a, b, d) => new EntityId(foe);
        Assert.False(Contests.ReportBout(r.W, r.B.Contests, c.Id, hb.Round, hb.Slot, r.Hero, FairDay));                // the record names the other man
        Assert.True(Contests.ReportBout(r.W, r.B.Contests, c.Id, hb.Round, hb.Slot, new EntityId(foe), FairDay));
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 20);
        Assert.True(c.Paid);
        // with no record at all, the day's end settles the hero's bouts by the rating draw
        var r3 = Rig(); Announce(r3); var c3 = r3.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Wrestling); Contests.Enter(r3.W, r3.B.Contests, c3.Id, r3.Hero, FairDay - 1);
        Contests.OnHour(r3.W, r3.B.Contests, FairDay * 24L + 8); Contests.OnHour(r3.W, r3.B.Contests, FairDay * 24L + 20); Assert.True(c3.Paid);
    }

    [Fact]
    public void BM21_TheBettingHooks_AreTold_AndTheOddsAreTheRatingsShares()
    {
        var r = Rig(); Announce(r); var c = r.B.Contests.Contests.Values.First();
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8);
        var odds = Contests.OddsPm(r.W, c); Assert.Equal(c.Entrants.Count, odds.Count); Assert.InRange(odds.Sum(o => o.Pm), 990, 1000);
        Assert.Equal(odds.OrderByDescending(o => o.Pm).First().Person, c.Entrants.OrderByDescending(e => Contests.RatingOf(r.W, c.Kind, new EntityId(e))).ThenBy(e => e).First());
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 20);
        Assert.Equal(2, r.Opened.Count); Assert.Equal(2, r.Settled.Count);                       // betting reads the two, takes no bet here
    }

    [Fact]
    public void BM22_WrestlingIsFoughtThroughTheFightResolver_BareHanded_AtPracticeRules()
    {
        var a = new FighterKit { Name = "A", Weapon = FightCalibration.Sword, Skill = 55, Worn = [new WornItem("tunic", "linen"), new WornItem("mail_hauberk", "iron")], Person = 1 };
        var b = new FighterKit { Name = "B", Weapon = FightCalibration.Sword, Skill = 35, Worn = [new WornItem("tunic", "linen")], Person = 2 };
        int aWins = 0, decided = 0;
        for (int i = 0; i < 12; i++)
        {
            var setup = FightSetup.Wrestling(fx.C, a, b, 9, 11 * 3600 + i * 700, 4);
            Assert.Equal(FightKind.Practice, setup.Kind); Assert.All(setup.Kits, k => { Assert.True(k.Blunted); Assert.Null(k.Weapon); Assert.Null(k.Shield); Assert.Null(k.Launcher); });
            Assert.DoesNotContain(setup.Kits.SelectMany(k => k.Worn), wi => wi.ShapeId == "mail_hauberk");        // no armour at the ring
            var w = setup.Start(fx.C, null); Assert.Equal(3, w.Rules.CleanHitsToWin);
            for (int t = 0; t < 20 * 180 && !w.IsOver; t++) w.StepWithAi();
            Assert.True(w.IsOver); Assert.DoesNotContain(w.Fighters, f => f.Act == FAct.Dead);
            if (w.HitsWinner() >= 0) { decided++; if (w.Fighters[w.HitsWinner()].Team == 0) aWins++; }
        }
        output.WriteLine($"{decided} bouts decided, the better man won {aWins}");
        Assert.True(decided >= 8); Assert.InRange(aWins, 1, decided);
        // the world's hook: the same fight run for two people by id
        var run = LeisureWiring.WrestlingFight(fx.C, id => id.Value == 1 ? a : b, 9);
        var first = run(new EntityId(1), new EntityId(2), 5); Assert.Equal(first, run(new EntityId(1), new EntityId(2), 5));
        // and a contest that has the hook uses it in place of the rating draw
        var r = Rig(); Announce(r); var c = r.B.Contests.Contests.Values.Single(x => x.Kind == ContestKind.Wrestling);
        int fought = 0; r.Fight = (x, y, d) => { fought++; return x; };
        Contests.Enter(r.W, r.B.Contests, c.Id, r.Hero, FairDay);                               // up to the morning's draw
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8); Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 12);
        Assert.Equal(0, fought); Assert.False(c.Paid);                                          // the hero's bouts wait for him until the day's end
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 20);
        Assert.InRange(fought, 1, 3); Assert.True(c.Paid);                                      // only the hero's bouts are fought through the fight; the rest are the rating draw
    }

    [Fact]
    public void BM23_AContestBookSavesAndLoads_ToTheSameBytes()
    {
        var r = Rig(); Announce(r);
        Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 8); Contests.OnHour(r.W, r.B.Contests, FairDay * 24L + 12);
        var bytes = SaveCodec.SerializeCompressed(LeisureSave.Capture(r.B));
        var back = SaveCodec.DeserializeCompressed<LeisureSave>(bytes).Restore();
        Assert.Equal(r.B.Hash(), back.Hash()); Assert.Equal(bytes, SaveCodec.SerializeCompressed(LeisureSave.Capture(back)));
        Assert.Equal(r.B.Contests.Contests.Values.Select(c => c.Winner), back.Contests.Contests.Values.Select(c => c.Winner));
    }
}
