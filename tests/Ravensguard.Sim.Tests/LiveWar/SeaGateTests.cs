using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Armies;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5b (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH4's sea-gate half and the seeded harbour's business (LH3's AI side): a profitable export goes by the sea gate, a ship calls and hauls, the holder takes the customs.</summary>
public class SeaGateTests(ITestOutputHelper output)
{
    /// <summary>A running test world with a harbour seeded at its busiest market and the only road out shut, so that the sea is the way to the one neighbour with a sea edge.</summary>
    private static (ArmyRig K, HarbourRow Row, int Neighbour) Coastal()
    {
        var k = new ArmyRig(); k.Raised();
        var aw = k.Aw; var ew = k.R.Sim.Get<EconomyWorld>()!; var tr = ew.Trade; var st = tr.Link.State;
        var nb = k.State.Naval ??= new NavalBook();
        int town = ew.Markets.AllBooks().Where(b => b.Merchants.Count > 0).OrderByDescending(b => b.Population).ThenBy(b => b.SettlementIndex).First().SettlementIndex;
        var row = new HarbourRow { Id = HarbourBook.SettlementId(town), Settlement = town, Source = HarbourSource.Seeded, QuayX = 1000, QuayY = 1000 };
        row.Moorings.Add(new Mooring { XMm = 1_000_000, YMm = 1_000_000 }); row.Moorings.Add(new Mooring { XMm = 1_030_000, YMm = 1_000_000 });
        var (hid, hkind) = Ravensguard.Sim.Land.LandRegistry.LordOf(k.State.Population, town); row.Holder = hid; row.HolderKind = hkind;
        nb.Harbours.Rows[row.Id] = row;
        int neighbour = tr.Link.Mine.Edges.First().Neighbour;
        foreach (var e in st.Edges) e.Closed = true;                                         // no road out: only the ship goes
        var old = aw.Sea!;
        aw.Sea = new SeaRaidHost { Peek = old.Peek, Ensure = old.Ensure, Rides = old.Rides, Captives = old.Captives, History = old.History, HomeRegion = old.HomeRegion, Rules = old.Rules, Edges = () => [new SeaEdge(Math.Min(old.HomeRegion, neighbour), Math.Max(old.HomeRegion, neighbour), 24)] };
        return (k, row, neighbour);
    }

    [Fact]
    public void LH3_ASeededHarbour_OpensABusinessOfTheLord_WhichHiresPorters_AndTheChronicleSaysSo()
    {
        var (k, row, _) = Coastal(); using var _k = k;
        var ew = k.R.Sim.Get<EconomyWorld>()!;
        k.To(k.Now + 24 * 3);
        Assert.NotEqual(0UL, row.Business);
        var biz = ew.Production.ById(new EntityId(row.Business))!;
        Assert.Equal("harbour", ew.Production.KindOf(biz).Id); Assert.Equal(BusinessState.Open, biz.State);
        Assert.Equal(k.State.Population.FiefLord[k.State.Population.Region.Settlements[row.Settlement].FiefIndex], biz.Owner);
        k.To(k.Now + 24 * 7);
        output.WriteLine($"harbour {row.Id}: staff {biz.Staff.Count}, purse {ew.World.Economy.Ledger.Balance(biz.Purse).Mites}, idle in town {ew.Labour.IdleCount(row.Settlement, k.Day)}, wage offer {biz.WageOfferMites}, unfilled {biz.UnfilledDays}");
        Assert.True(biz.Staff.Count > 0, "porters hired within ten days");
        Assert.Contains(k.State.Chronicle.All, e => e.TypeId == "harbour_opened" && e.Subjects.Contains(k.State.Population.Region.Settlements[row.Settlement].Id));
        Assert.True(ew.World.Economy.MassAuditHolds()); Assert.True(ew.World.Economy.Ledger.Audit().IsConserved);
    }

    [Fact]
    public void LH4_AProfitableExport_GoesByTheSeaGate_AShipMoorsAndHauls_TheHolderTakesTheCustoms_MassAndCoinExact()
    {
        var (k, row, neighbour) = Coastal(); using var _k = k;
        var ew = k.R.Sim.Get<EconomyWorld>()!; var tr = ew.Trade; var eco = ew.World.Economy; var led = eco.Ledger; var nb = k.State.Naval!;
        var hops = HarbourOps.For(k.R.Sim)!;
        k.To(k.Now + 24 * 12);                                                                         // the business opens and its porters are hired
        var holder = hops.HolderPurse(row); long holder0 = led.Balance(holder).Mites;
        long coin0 = led.Audit().InPurses.Mites + tr.Link.State.TotalCoin();
        bool sawSea = false, sawMoored = false, sawHaul = false; int maxCalls = 0;
        for (int h = 0; h < 24 * 60; h++)
        {
            k.To(k.Now + 1);
            if (h % 48 == 0)                                                                   // a glut of wool in the town's book: the profitable export
            {
                var bk = ew.Markets.AllBooks().First(b => b.SettlementIndex == row.Settlement); var mp = bk.Merchants.First(); ushort wool = eco.Goods.IdOf("wool_raw");
                long units = 15_000_000 / Math.Max(1, eco.Goods.MassG(wool, 1)); mp.Store.Create(wool, units, Ravensguard.Sim.Goods.CreateReason.Import); bk.List(mp, wool, units, 1000, k.Day, merchantLot: true);
            }
            if (h % 24 == 0) foreach (var et in tr.Link.Mine.Edges) { et.PayBudgetMites = 50_000_000 + et.CoinNetIn; Array.Fill(et.SpareG, 50_000_000_000L); }      // the neighbour's coin and stock for the season (the continent tick sets them each season)
            if (tr.Link.State.Caravans.All.Any(c => c.SeaHarbour == row.Id)) sawSea = true;
            maxCalls = Math.Max(maxCalls, nb.Calls.Count);
            foreach (var c in nb.Calls.Values) { if (c.State == CallState.Moored || c.State == CallState.Hauling || c.State == CallState.Loading) sawMoored = true; if (c.InG > 0) sawHaul = true; }
        }
        long duty = led.Balance(holder).Mites - holder0;
        output.WriteLine($"sea trips seen {sawSea}, moored {sawMoored}, hauled {sawHaul}, calls in {row.CallsIn}, duty to the holder {duty}, season {row.DutySeason}, trips {tr.TripsStarted}/{tr.TripsDone}");
        Assert.True(sawSea, "a merchant's trip chose the sea gate");
        Assert.True(sawMoored && sawHaul, "a ship moored at the quay and its hold was hauled");
        Assert.True(row.CallsIn > 0 && row.CallsOut > 0);
        Assert.True(duty > 0 && row.DutySeason > 0, "the customs went to the holder of the quay's land");
        Assert.True(eco.MassAuditHolds(), "every gram is in a store");
        Assert.Equal(0, led.Audit().Imbalance.Mites);
        _ = coin0; _ = neighbour;
    }

    [Fact]
    public void LH5_TheLedgersFiefTab_HasAHarbourCustomsLine_ForEachQuayTheHeroHolds_AndNoneForOthers()
    {
        var (k, row, _) = Coastal(); using var _k = k;
        Assert.Empty(Ravensguard.Sim.WarSupply.WarScreens.HarbourCustoms(k.State));                    // the lord's quay: not the hero's books
        row.Holder = k.State.Party!.Hero; row.HolderKind = PurseKind.Person; row.DutySeason = 12_345; row.CallsIn = 3; row.CallsOut = 3;
        var line = Assert.Single(Ravensguard.Sim.WarSupply.WarScreens.HarbourCustoms(k.State));
        Assert.Equal(12_345, line.Mites); Assert.EndsWith("lg_hb_customs", line.Cells[0]); Assert.Equal("3 / 3", line.Cells[3]);
        var view = Ravensguard.Sim.WarSupply.WarScreens.With(k.State, EconFixtureContent(), new Ravensguard.Sim.Production.LedgerView(1, [], 0, 0, 0, 0), k.Day);
        Assert.Contains(view!.Rows, r => r.Tab == Ravensguard.Sim.Production.LedgerTab.Fief && r.Cells[0].EndsWith("lg_hb_customs"));
    }

    private static Ravensguard.Content.ContentDatabase EconFixtureContent() => Ravensguard.Sim.Tests.Economy.EconFixture.Content;
}
