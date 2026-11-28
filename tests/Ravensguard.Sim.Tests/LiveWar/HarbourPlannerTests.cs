using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Tests.Armies;
using Ravensguard.Sim.WorldGen.Region;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5b (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH8, an AI lord with coin and coastal land posts the harbour plan as civic contracts, once, and the finished quay is his business.</summary>
public class HarbourPlannerTests(ITestOutputHelper output)
{
    /// <summary>A sea laid 6 tiles east of the largest settlement of the first fief that has a lord and a household (the test region is inland), and coin for that lord.</summary>
    private static (ArmyRig K, int Fief, int Settlement, int Hh) Coast(long crowns)
    {
        var k = new ArmyRig(); k.Raised();
        var pop = k.State.Population; var region = pop.Region; int S = Region.Size, T = Region.TileM;
        int f = Enumerable.Range(0, region.Fiefs.Count).First(i => pop.FiefLordHousehold[i] >= 0 && pop.Households.MemberCount[pop.FiefLordHousehold[i]] > 0 && region.Fiefs[i].Settlements.Count > 0);
        int s = region.Fiefs[f].Settlements.OrderByDescending(x => region.Settlements[x].TargetPop).ThenBy(x => x).First();
        int tx = region.Settlements[s].CenterX / T + 5, ty = region.Settlements[s].CenterY / T;
        for (int y = Math.Max(0, ty - 40); y < Math.Min(S, ty + 40); y++) for (int x = tx; x < S; x++) region.Water[y * S + x] |= WaterFlags.Sea;
        int hh = pop.FiefLordHousehold[f]; var eco = k.State.Economy!;
        if (crowns > 0) eco.Ledger.Mint(eco.HouseholdPurse[hh], Coin.FromCrowns((int)crowns), SourceReason.Seed);
        return (k, f, s, hh);
    }

    [Fact]
    public void LH8_ALordWithCoinAndShore_PostsTheQuayPlanOnce_ThreeCivicContracts_EscrowKept_AndNotWhereAHarbourStands()
    {
        var (k, f, s, hh) = Coast(5000); using var _k = k;
        var ops = HarbourOps.For(k.R.Sim)!; var cw = k.R.Sim.Get<ConstructionWorld>()!; var led = k.State.Economy!.Ledger;
        var now = GameTime.FromGameHours(k.Now);
        var lordId = k.State.Population.Households.IdOf(hh); var landRule = cw.May;
        cw.May = (p, h2, act, x, y) => p == lordId ? new Ravensguard.Sim.Land.MayResult(true, "", default, "") : landRule!(p, h2, act, x, y);       // the lord holds the shore (the test region's shore is some farm's parcel)
        long coin0 = led.Audit().InPurses.Mites;
        int posted = HarbourPlanner.Season(k.R.Sim, ops, cw, now);
        var civic = cw.Book.Contracts.Values.Where(c => c.Kind == ContractKind.Civic && c.Blueprint is HarbourPlanner.Quay or HarbourPlanner.Warehouse or "harbour_quay_crane").ToList();
        output.WriteLine($"fief {f} settlement {s}: posted {posted}, {civic.Count} civic contracts: {string.Join(", ", civic.Select(c => c.Blueprint + " " + c.LabourMites))}");
        Assert.Equal(1, posted); Assert.Equal(3, civic.Count);
        Assert.All(civic, c => Assert.Equal(k.State.Population.Households.IdOf(hh), c.Client));
        Assert.All(civic, c => Assert.True(c.LabourMites > 0, "the labour of each contract is in its escrow"));
        Assert.Equal(coin0, led.Audit().InPurses.Mites); Assert.True(k.State.Economy!.MassAuditHolds());       // every payment a transfer: the coin is where it was, and the piles hold bought goods
        // a year's plan is one: asked again the same year (and with a plan open) it posts nothing
        Assert.Equal(0, HarbourPlanner.Season(k.R.Sim, ops, cw, now));
        Assert.Equal(3, cw.Book.Contracts.Values.Count(c => c.Kind == ContractKind.Civic && c.Blueprint is HarbourPlanner.Quay or HarbourPlanner.Warehouse or "harbour_quay_crane"));
    }

    [Fact]
    public void LH8_WhenTheBuildersAreDone_TheFinishedQuayIsTheLordsHarbour_WithHisBusiness_AndEverythingExact()
    {
        var (k, f, s, hh) = Coast(5000); using var _k = k;
        var ops = HarbourOps.For(k.R.Sim)!; var cw = k.R.Sim.Get<ConstructionWorld>()!; var eco = k.State.Economy!; var led = eco.Ledger;
        var lordId = k.State.Population.Households.IdOf(hh); var landRule = cw.May;
        cw.May = (p, h2, act, x, y) => p == lordId ? new Ravensguard.Sim.Land.MayResult(true, "", default, "") : landRule!(p, h2, act, x, y);
        Assert.Equal(1, HarbourPlanner.Season(k.R.Sim, ops, cw, GameTime.FromGameHours(k.Now)));
        var sites = cw.Book.Sites.Values.Where(x => x.Owner == lordId).ToList(); Assert.Equal(3, sites.Count);
        foreach (var site in sites) foreach (var (g, need) in cw.Needed(site).ToList()) { long have = cw.PileOf(site).Qty(g); if (need > have) cw.PileOf(site).Create(g, need - have, CreateReason.Import); cw.Refresh(site); }   // the market's stock short of the bill: the rest comes in
        // the builders' own pace is the construction tests' business; here the three sites are built through the abstract path (what the hours would have done) and the handover is looked at
        long sec = k.Now * 3600L;
        foreach (var site in sites) cw.BuildAtOnce(site, sec);
        k.To(k.Now + 2);
        output.WriteLine($"states {string.Join(",", sites.Select(x => x.State))}");
        Assert.DoesNotContain(sites, x => x.Open);
        var made = HarbourPlanner.Daily(ops, cw);
        var row = Assert.Single(made);
        Assert.Equal(HarbourSource.Built, row.Source); Assert.NotEqual(0UL, row.Business); Assert.Equal(2, row.Moorings.Count);
        var biz = ops.Economy.Production.ById(new EntityId(row.Business))!;
        Assert.Equal(k.State.Population.FiefLord[f], biz.Owner);                                    // the business is his, the lord's
        Assert.Equal(0, led.Audit().Imbalance.Mites); Assert.True(eco.MassAuditHolds());
        Assert.Empty(HarbourPlanner.Daily(ops, cw));                                                // and it is founded once
    }

    [Fact]
    public void LH8_WhereAHarbourStands_TheLordPlansNone()
    {
        var (k, f, s, hh) = Coast(5000); using var _k = k;
        var ops = HarbourOps.For(k.R.Sim)!; var cw = k.R.Sim.Get<ConstructionWorld>()!;
        ops.Book.Harbours.Rows[HarbourBook.SettlementId(s)] = new HarbourRow { Id = HarbourBook.SettlementId(s), Settlement = s, Source = HarbourSource.Seeded };
        Assert.Equal(0, HarbourPlanner.Season(k.R.Sim, ops, cw, GameTime.FromGameHours(k.Now)));
        Assert.DoesNotContain(cw.Book.Sites.Values, x => x.Blueprint == HarbourPlanner.Quay);
    }

    [Fact]
    public void LH8_ALordWithoutTheCoin_PostsNothing_AndPlacesNothing()
    {
        var (k, f, s, hh) = Coast(0); using var _k = k;
        var eco = k.State.Economy!; var led = eco.Ledger;
        foreach (var hid in Enumerable.Range(0, 1)) _ = hid;
        long bal = led.Balance(eco.HouseholdPurse[hh]).Mites; if (bal > 0) led.Transfer(eco.HouseholdPurse[hh], led.Open(PurseKind.Treasury, k.State.Population.Region.Fiefs[f].Id), new Coin(bal), TransferReason.Gift);
        var ops = HarbourOps.For(k.R.Sim)!; var cw = k.R.Sim.Get<ConstructionWorld>()!;
        int sites0 = cw.Book.Sites.Count;
        Assert.Equal(0, HarbourPlanner.Season(k.R.Sim, ops, cw, GameTime.FromGameHours(k.Now)));
        Assert.Equal(sites0, cw.Book.Sites.Count); Assert.DoesNotContain(cw.Book.Contracts.Values, c => c.Kind == ContractKind.Civic && c.Blueprint == HarbourPlanner.Quay);
    }
}
