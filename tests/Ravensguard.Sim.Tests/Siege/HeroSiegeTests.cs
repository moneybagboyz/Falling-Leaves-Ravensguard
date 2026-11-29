using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Burning;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Siege;
using Ravensguard.Sim.Trade;
using Ravensguard.Sim.WarSupply;
using Xunit;
using Xunit.Abstractions;
using Demo = Ravensguard.Sim.Tests.Siege.SiegeEndsTests.Demo;

namespace Ravensguard.Sim.Tests.Siege;

/// <summary>
/// P8-CL-5 (town walls 9b): the hero lays siege from the Army tab's <c>ar:</c> desk. The host he leads marches on an enemy-held walled place, invests it by the rules the lords' hosts use, builds engines, and he storms or lifts; the suburbs outside the
/// circuit are plundered (real coin and goods move) or burnt (the fire rules) with a grievance and a cause. Money and goods are closed throughout.
/// </summary>
public class HeroSiegeTests(ITestOutputHelper output)
{
    private static Demo HeroDemo(bool suburbs = false)
    {
        return SiegeEndsTests.MakeDemo(walled: true, suburbs: suburbs, hero: true);                // the hero leads the host
    }

    private static HeroResult Do(Demo d, HeroCommand c) => d.K.R.Do(c, d.K.Now * 3600);
    private static IEnumerable<ChronicleEntry> Entries(Demo d, string type) => d.K.State.Chronicle.All.Where(e => e.TypeId == type);

    private static SiegeRow Invested(Demo d)
    {
        var r = Do(d, ArmyDesk.Siege(d.Host.Id, d.Place, 0)); Assert.True(r.Ok, r.Message.Key);
        for (int i = 0; i < 30 && d.Siege == null; i++) d.ToDay(1);
        return d.Siege ?? throw new InvalidOperationException("the host never laid its siege");
    }

    [Fact]
    public void HS1_TheDeskRefusesWhatTheRulesRefuse_AndAnswersWithItsReason()
    {
        using var d = HeroDemo();
        Assert.Equal("ars_no_host", Do(d, ArmyDesk.Lift(9999, 0)).Message.Key);                                  // a host he does not lead
        Assert.Equal("ars_no_siege", Do(d, ArmyDesk.Lift(d.Host.Id, 0)).Message.Key);                            // no siege to lift
        Assert.Equal("ars_no_siege", Do(d, ArmyDesk.Storm(d.Host.Id, 0)).Message.Key);
        Assert.Equal("ars_no_siege", Do(d, ArmyDesk.Plunder(d.Host.Id, 0)).Message.Key);
        Assert.Equal("ars_not_enemy", Do(d, ArmyDesk.Siege(d.Host.Id, d.Point, 0)).Message.Key);                 // his own side's town
        var reg = d.K.State.Population.Region; var hs = d.Hs;
        int open = Enumerable.Range(0, reg.Settlements.Count).First(p => p != d.Place && hs.RealmOf(p) == SiegeEndsTests.Enemy && d.Sw.WallsOf!(p) == null);
        Assert.Equal("ars_open_place", Do(d, ArmyDesk.Siege(d.Host.Id, open, 0)).Message.Key);                   // nothing to besiege there
        Assert.Equal("ars_no_place", Do(d, ArmyDesk.Siege(d.Host.Id, 99_999, 0)).Message.Key);
        Assert.Equal("ars_not_ruler", Do(d, ArmyDesk.Call(-1, 0)).Message.Key);                                   // he rules no realm
        Assert.Equal(HeroCommandKind.Army, ArmyDesk.Siege(1, 2, 0).Kind);
        Assert.Equal("ar:siege|1|2", ArmyDesk.Siege(1, 2, 0).Tag);
        Assert.Equal(HeroResultCode.Invalid, Do(d, new HeroCommand { Kind = HeroCommandKind.Army, Tag = "ar:dance|1" }).Code);
        Assert.True(d.K.State.Economy!.Ledger.Audit().IsConserved);
    }

    [Fact]
    public void HS2_TheHeroLaysSiege_TheHostMarchesInvests_BuildsEngines_AndTheStormIsHisOrder_EveryStepWithItsCause()
    {
        using var d = HeroDemo();
        var go = Do(d, ArmyDesk.Siege(d.Host.Id, -1, 0));                                                       // the nearest walled enemy place in reach
        Assert.True(go.Ok, go.Message.Key); Assert.Equal("ars_marching", go.Message.Key);
        Assert.Equal(HostState.Marching, d.Host.State);
        Assert.Equal(d.Place, d.K.Book.Campaigns[d.Host.Id].Objective);
        Assert.Equal("ars_host_busy", Do(d, ArmyDesk.Siege(d.Host.Id, d.Place, 0)).Message.Key);                 // on the march already
        for (int i = 0; i < 30 && d.Siege == null; i++) d.ToDay(1);
        var s = d.Siege!; Assert.NotNull(s); Assert.Equal(d.Place, s.Place); Assert.Equal(d.Host.Id, s.Host);
        var marched = Entries(d, "host_marched").Last(); Assert.Contains(marched.Causes, c => c.Kind == CauseKind.Campaign);
        var begun = Assert.Single(Entries(d, "siege_begun")); Assert.Equal(s.Entry, begun.Id.Value);
        Assert.Equal("ars_lines", Do(d, ArmyDesk.Storm(d.Host.Id, 0)).Message.Key);                              // the lines are not up
        Assert.Equal("ars_host_busy", Do(d, ArmyDesk.Siege(d.Host.Id, d.Place, 0)).Message.Key);                 // already besieging
        for (int i = 0; i < 6; i++) d.ToDay(1);
        output.WriteLine($"siege {s.State}; engines {s.Engines.Count}; men {s.MenAtStart} against {s.GarrisonAtStart}");
        Assert.True(s.Engines.Count > 0, "the camp lays engines by the besiegers' own rules (his host is no exception)");
        Assert.True(s.Open && s.Assaults == 0, "he has not ordered a storm: the camp never storms of its own accord");
        var storm = Do(d, ArmyDesk.Storm(d.Host.Id, 0)); Assert.True(storm.Ok, storm.Message.Key);
        Assert.Equal(1, s.Assaults);
        var assault = Assert.Single(Entries(d, "siege_assault")); Assert.Contains(assault.Causes, c => c.Kind == CauseKind.Siege && c.EventId == begun.Id);
        if (s.Open) Assert.Equal("ars_rest", Do(d, ArmyDesk.Storm(d.Host.Id, 0)).Message.Key);                    // the men must rest before another
        else { Assert.Equal(SiegeState.Stormed, s.State); Assert.Empty(Entries(d, "town_sacked")); }            // his host does not sack unbidden
        Assert.True(d.K.State.Economy!.Ledger.Audit().IsConserved); Assert.True(d.K.State.Economy.MassAuditHolds());
    }

    [Fact]
    public void HS3_TheHeroLifts_TheHostStaysInTheField_AndMayLayAnotherSiege()
    {
        using var d = HeroDemo();
        var s = Invested(d);
        d.ToDay(2);
        var lift = Do(d, ArmyDesk.Lift(d.Host.Id, 0)); Assert.True(lift.Ok, lift.Message.Key);
        Assert.Equal(SiegeState.Lifted, s.State); Assert.Equal("ch_note_sg_ordered", s.Why);
        var end = Assert.Single(Entries(d, "siege_abandoned"));
        Assert.Contains(end.Causes, c => c.Kind == CauseKind.Siege && c.EventId == new EntityId(s.Entry) && c.NoteKey == "ch_note_sg_ordered");
        Assert.False(d.Hs.IsBlockaded(d.Place));
        Assert.Equal(HostState.Camped, d.Host.State);
        d.ToDay(3);
        Assert.NotEqual(HostState.Disbanding, d.Host.State);                                                     // only a lord's brain sends the men home
        Assert.True(d.K.Book.Hosts.ContainsKey(d.Host.Id) && d.Hs.Exists(new HostId(d.Host.Supply)));
        Assert.Single(d.K.State.Sieges!.Sieges);                                                                // no siege laid by itself again
        var again = Do(d, ArmyDesk.Siege(d.Host.Id, d.Place, 0)); Assert.True(again.Ok, again.Message.Key);
        for (int i = 0; i < 30 && d.K.State.Sieges!.Sieges.Count < 2; i++) d.ToDay(1);
        Assert.Equal(2, d.K.State.Sieges!.Sieges.Count);
    }

    [Fact]
    public void HS4_Plunder_MovesRealCoinAndGoods_FromTheSuburbHouseholds_WithAGrievanceAndACause()
    {
        using var d = HeroDemo(suburbs: true);
        var s = Invested(d); var sw = d.Sw; var econ = d.K.State.Economy!; var led = econ.Ledger; var ht = d.K.State.Population.Households;
        var homes = sw.SuburbHouseholds(d.Place); Assert.NotEmpty(homes);
        Assert.True(homes.Count <= sw.SuburbsOf(d.Place).Count);
        long Coin() => homes.Sum(h => led.Balance(econ.HouseholdPurse[h]).Mites);
        long Goods() { long g = 0; foreach (int h in homes) foreach (var (id, q) in econ.HouseholdStore[h].Rows()) g += q * Math.Max(1, econ.Goods.MassG(id, 1)); return g; }
        var soldiers = d.Hs.SoldiersPurse(d.Hid); var bag = d.Hs.BaggageOf(d.Hid);
        long coin0 = Coin(), goods0 = Goods(), sold0 = led.Balance(soldiers).Mites, plunder0 = led.Flow(TransferReason.Plunder).Mites, bag0 = bag.TotalMassG();
        var r = Do(d, ArmyDesk.Plunder(d.Host.Id, 0)); Assert.True(r.Ok, r.Message.Key);
        long taken = coin0 - Coin(); output.WriteLine($"suburbs of {d.Place}: {homes.Count} houses, {taken} mites and {(goods0 - Goods()) / 1000} kg taken");
        Assert.True(taken > 0 && goods0 > Goods(), "real coin and goods left the huts");
        Assert.Equal(taken, led.Balance(soldiers).Mites - sold0);                                                // every mite is in the soldiers' purse
        Assert.Equal(taken, led.Flow(TransferReason.Plunder).Mites - plunder0);
        Assert.Equal(goods0 - Goods(), bag.TotalMassG() - bag0);                                                // and the goods in the baggage: moved, nothing made
        Assert.True(taken <= coin0 * SuburbConfig.PlunderCoinPct / 100 + homes.Count);
        Assert.Equal(taken, s.SuburbMites); Assert.Equal(SuburbConfig.Plundered, s.Suburbs);
        var e = Assert.Single(Entries(d, "suburb_plundered"));
        Assert.Contains(e.Causes, c => c.Kind == CauseKind.Siege && c.EventId == new EntityId(s.Entry) && c.NoteKey == "ch_note_sg_suburb_plunder");
        int day = (int)(d.K.Now / 24);
        Assert.Contains(homes, h => d.K.State.Unrest!.Live(ht.IdOf(h).Value, day).Any(g => g.Kind == "plundered"));
        Assert.Equal("ars_done_plunder", Do(d, ArmyDesk.Plunder(d.Host.Id, 0)).Message.Key);                    // once a siege
        Assert.True(led.Audit().IsConserved); Assert.True(econ.MassAuditHolds());
    }

    [Fact]
    public void HS5_Burning_PutsATorchToTheHuts_ByTheFireRules_AndTheirHouseholdsLoseGoodsAndBearAGrievance()
    {
        using var d = HeroDemo(suburbs: true);
        var s = Invested(d); var econ = d.K.State.Economy!; var ht = d.K.State.Population.Households; var fw = d.K.R.Sim.Get<FireWorld>()!;
        var homes = d.Sw.SuburbHouseholds(d.Place);
        long Goods() { long g = 0; foreach (int h in homes) foreach (var (id, q) in econ.HouseholdStore[h].Rows()) g += q * Math.Max(1, econ.Goods.MassG(id, 1)); return g; }
        long goods0 = Goods(); int incidents0 = fw.Book.Incidents.Count;
        var r = Do(d, ArmyDesk.Burn(d.Host.Id, 0)); Assert.True(r.Ok, r.Message.Key);
        output.WriteLine($"{s.SuburbBurned} huts took the torch; fire cells {fw.Book.Cells.Count}; goods {goods0 / 1000} -> {Goods() / 1000} kg");
        Assert.True(s.SuburbBurned > 0 && fw.Book.Cells.Count > 0 && fw.Book.Incidents.Count > incidents0, "the fire rules hold the fire");
        Assert.True(Goods() < goods0);
        var started = Entries(d, "fire_started").Where(x => x.Causes.Any(c => c.Kind == CauseKind.Siege && c.NoteKey == "ch_note_fire_siege")).ToList();
        Assert.NotEmpty(started); Assert.All(started, x => Assert.Contains(x.Causes, c => c.EventId == new EntityId(s.Entry)));
        var e = Assert.Single(Entries(d, "suburb_burned"));
        Assert.Contains(e.Causes, c => c.Kind == CauseKind.Siege && c.EventId == new EntityId(s.Entry) && c.NoteKey == "ch_note_sg_suburb_burn");
        Assert.Contains(homes, h => d.K.State.Unrest!.Live(ht.IdOf(h).Value, (int)(d.K.Now / 24)).Any(g => g.Kind == "burned_out"));
        Assert.Equal("ars_done_burn", Do(d, ArmyDesk.Burn(d.Host.Id, 0)).Message.Key);
        Assert.Equal(SuburbConfig.Burned, s.Suburbs & SuburbConfig.Burned);
        d.ToDay(1);
        Assert.True(d.K.State.Economy!.Ledger.Audit().IsConserved);
    }

    [Fact]
    public void HS6_TheSameOrders_OnTheSameWorld_GiveTheSameSiegeBookAndChronicle_AndTheSiegeRowSavesItsKeys()
    {
        string Run(out int entries)
        {
            using var d = HeroDemo(suburbs: true);
            var s = Invested(d); d.ToDay(2);
            Do(d, ArmyDesk.Plunder(d.Host.Id, 0)); Do(d, ArmyDesk.Burn(d.Host.Id, 0)); d.ToDay(3); Do(d, ArmyDesk.Storm(d.Host.Id, 0)); d.ToDay(2);
            entries = d.K.State.Chronicle.All.Count();
            return $"{d.K.State.Sieges!.Hash():X}/{d.K.Book.Hash():X}/{d.K.State.Chronicle.All.Count(e => e.TypeId.StartsWith("suburb_"))}";
        }
        string a = Run(out int ea), b = Run(out int eb);
        output.WriteLine(a); Assert.Equal(a, b); Assert.Equal(ea, eb);
        // the row's additive keys survive the codec
        var row = new SiegeRow { Id = 3, Suburbs = 3, SuburbMites = 77, SuburbG = 5000, SuburbBurned = 4 };
        var back = Ravensguard.Sim.Save.SaveCodec.Deserialize<SiegeRow>(Ravensguard.Sim.Save.SaveCodec.Serialize(row));
        Assert.Equal((3, 77L, 5000L, 4), (back.Suburbs, back.SuburbMites, back.SuburbG, back.SuburbBurned));
        // a siege that touched no suburb hashes as before
        var plain = new SiegeBook(); plain.Sieges[1] = new SiegeRow { Id = 1 }; var touched = new SiegeBook(); touched.Sieges[1] = new SiegeRow { Id = 1, Suburbs = 1 };
        Assert.NotEqual(plain.Hash(), touched.Hash());
    }

    [Fact]
    public void HS7_ALordsHost_ShortOfFood_PlundersTheSuburbsAsForage_WithTheSameRule()
    {
        using var d = SiegeEndsTests.MakeDemo(walled: true, suburbs: true);                                       // a lord's host: nobody orders it
        var bag = d.Hs.BaggageOf(d.Hid); var econ = d.K.State.Economy!;
        var s = d.Sw.Invest(d.K.Env(), d.Host.Id, d.Place)!;
        foreach (var (g, q) in bag.Rows().ToList()) if (econ.Goods.FoodMeasuresPpm(g) > 0) bag.DestroyUpTo(g, q, Ravensguard.Sim.Goods.DestroyReason.Spoiled);            // the train's grain is gone
        Assert.True(d.Hs.BaggageDaysMilli(d.Hid, (int)(d.K.Now / 24)) < SuburbConfig.ForageBelowDays * 1000L);
        long bag0 = bag.TotalMassG();
        for (int i = 0; i < 3 && s.Suburbs == 0; i++) d.ToDay(1);
        Assert.Equal(SuburbConfig.Plundered, s.Suburbs & SuburbConfig.Plundered);
        Assert.True(s.SuburbG > 0 && bag0 >= 0, "the baggage took the huts' goods");
        var e = Assert.Single(Entries(d, "suburb_plundered")); Assert.Contains(e.Causes, c => c.Kind == CauseKind.Siege && c.EventId == new EntityId(s.Entry));
        d.ToDay(2); Assert.Single(Entries(d, "suburb_plundered"));                                                // once a siege
        Assert.True(d.K.State.Economy!.Ledger.Audit().IsConserved); Assert.True(econ.MassAuditHolds());
    }
}
