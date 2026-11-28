using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Tests.Armies;
using Xunit.Abstractions;

namespace Ravensguard.Sim.Tests.LiveWar;

/// <summary>P8-LW-5b (docs/specs/phase8/17-war-leftovers-and-harbours.md 9): LH13, barge cargo.</summary>
public class BargeCargoTests(ITestOutputHelper output)
{
    [Fact]
    public void LH13_ALotBetweenTwoBargeServedBooks_WaitsForTheBarge_RidesIt_AndIsListedAtTheBuyersEnd_FreightIsTheLegsWages_MassAndCoinExact()
    {
        using var k = new ArmyRig(); k.Raised();
        var aw = k.Aw; var ew = k.R.Sim.Get<EconomyWorld>()!; var eco = k.State.Economy!; var led = eco.Ledger; var region = k.State.Population.Region;
        var way = region.Waterways.Where(x => x.Points.Length >= 2 && x.WidthCm.Length > 0).OrderBy(x => x.Id).First();
        for (int i = 0; i < way.WidthCm.Length; i++) way.WidthCm[i] = Math.Max(way.WidthCm[i], 500);                 // a river wide enough for a barge
        // two market towns of one fief, one at each end of the waterway
        var books = ew.Markets.AllBooks().Where(b => b.Merchants.Count > 0).GroupBy(b => region.Settlements[b.SettlementIndex].FiefIndex).First(g => g.Count() >= 2).OrderBy(b => b.SettlementIndex).Take(2).ToList();
        var seller = books[0]; var buyer = books[1];
        region.Settlements[seller.SettlementIndex].CenterX = way.Points[0].X; region.Settlements[seller.SettlementIndex].CenterY = way.Points[0].Y;
        region.Settlements[buyer.SettlementIndex].CenterX = way.Points[^1].X; region.Settlements[buyer.SettlementIndex].CenterY = way.Points[^1].Y;
        k.To(k.Now + 24);
        var day = aw.SeaTradeDay(k.Env()); Assert.True(day.Barges > 0, "the waterway carries a barge");
        var nb = k.State.Naval!; var ops = BargeOps.For(k.R.Sim)!;
        Assert.True(nb.Trade.ContainsKey((6, way.Id)) && nb.Trade.ContainsKey((7, way.Id)), "two men crew it");
        Assert.NotNull(ops.FreightPurse(way.Id));
        var barge = ops.Serving(seller.SettlementIndex, buyer.SettlementIndex)!.Value.Barge;

        // the goods: a glut of wheat at the seller, none at the buyer, whose merchant has coin
        ushort wool = eco.Goods.IdOf("wheat"); var sm = seller.Merchants.First(); var bm = buyer.Merchants.First();
        long units = 3_000_000_000L / Math.Max(1, eco.Goods.MassG(wool, 1)); sm.Store.Create(wool, units, CreateReason.Import); seller.List(sm, wool, units, 100, k.Day, merchantLot: true);
        led.Mint(bm.Purse, new Coin(2_000_000), SourceReason.Seed);
        foreach (var l in buyer.Goods[wool].Lots.ToList()) { buyer.BookStore.Destroy(wool, l.Qty, DestroyReason.Consumed); buyer.Goods[wool].StockUnits -= l.Qty; buyer.Goods[wool].Lots.Remove(l); }
        long stockSeller0 = seller.Goods[wool].StockUnits, stockBuyer0 = buyer.Goods[wool].StockUnits;

        // the barge is away from the seller's end: nothing moves
        barge.XMm = aw.OriginXMm + way.Points[^1].X * 1000L; barge.YMm = aw.OriginYMm + way.Points[^1].Y * 1000L;
        var now = GameTime.FromGameHours(k.Now);
        ew.Regional.Barges = ops; ew.Regional.Daily(now);
        { var gb = buyer.Goods[wool]; output.WriteLine($"buyer cover {gb.Demand * gb.TargetCoverDays} stock {gb.StockUnits}; seller stock {seller.Goods[wool].StockUnits} cover {seller.Goods[wool].Demand * seller.Goods[wool].TargetCoverDays}; merchants {buyer.Merchants.Count} cash {led.Balance(bm.Purse).Mites}; serving {ops.Serving(seller.SettlementIndex, buyer.SettlementIndex)}"); }
        Assert.Empty(nb.BargeLots); Assert.Equal(stockBuyer0, buyer.Goods[wool].StockUnits); Assert.Equal(stockSeller0, seller.Goods[wool].StockUnits);

        // the barge lies at the seller's end: the lot is bought and rides, nothing is listed at the buyer's book yet
        barge.XMm = aw.OriginXMm + way.Points[0].X * 1000L; barge.YMm = aw.OriginYMm + way.Points[0].Y * 1000L;
        long coin0 = led.Audit().InPurses.Mites;
        ew.Regional.Daily(now);
        output.WriteLine($"after: moved {ew.Regional.MovedUnits}, lots {nb.BargeLots.Count}, buyer stock {buyer.Goods[wool].StockUnits}, serving {ops.Serving(seller.SettlementIndex, buyer.SettlementIndex)?.AtSeller}, seller stock {seller.Goods[wool].StockUnits}, barge cap {barge.Cargo.CapacityMassG}");
        var lot = Assert.Single(nb.BargeLots, l => l.Good == wool);
        output.WriteLine($"lot: {lot.Units} units on the barge, buyer's book {buyer.Goods[wool].StockUnits}, hold {barge.Cargo.Qty(wool)}");
        Assert.True(lot.Aboard && lot.Units > 0 && barge.Cargo.Qty(wool) == lot.Units);
        Assert.Equal(stockBuyer0, buyer.Goods[wool].StockUnits);                                                      // not before the barge reaches the buyer's end
        Assert.True(eco.MassAuditHolds());

        // the barge reaches the buyer's end: the lot is listed there, the freight is the leg's wages for the crew, paid by the buyer to the freight purse
        barge.XMm = aw.OriginXMm + way.Points[^1].X * 1000L; barge.YMm = aw.OriginYMm + way.Points[^1].Y * 1000L;
        var fp = ops.FreightPurse(way.Id)!.Value; long fp0 = led.Balance(fp).Mites, buyer0 = led.Balance(bm.Purse).Mites;
        int n = ops.Hour(k.Day);
        Assert.True(n >= 1); Assert.DoesNotContain(nb.BargeLots, l => l.Good == wool);
        Assert.Equal(stockBuyer0 + lot.Units, buyer.Goods[wool].StockUnits);
        long legSec = Ravensguard.Sim.Carts.Voyages.LegSeconds(new Ravensguard.Sim.Carts.WaterPath(way).LengthMm, 1500);
        long wages = (legSec * BargeOps.CrewMen * BargeOps.WageMitesPerManDay + 86399) / 86400;
        output.WriteLine($"freight {led.Balance(fp).Mites - fp0}, the leg's wages {wages} (leg {legSec} s)");
        Assert.True(led.Balance(fp).Mites - fp0 > 0 && led.Balance(fp).Mites - fp0 <= wages, "the buyers paid the crew's wages for the leg between them");
        Assert.Equal(led.Balance(fp).Mites - fp0, buyer0 - led.Balance(bm.Purse).Mites);
        Assert.True(eco.MassAuditHolds()); Assert.Equal(0, led.Audit().Imbalance.Mites); Assert.Equal(coin0, led.Audit().InPurses.Mites);
    }

    [Fact]
    public void LH13_TheLotsOnABarge_SaveAndLoadByteForByte_AsNavalKeyTen()
    {
        var nb = new NavalBook();
        nb.BargeLots.Add(new BargeLot { Barge = 77, SellerBook = 3, BuyerBook = 9, Buyer = 1234, Good = 5, Units = 400_000, FreightMites = 0, Aboard = true });
        nb.BargeLots.Add(new BargeLot { Barge = 77, SellerBook = 3, BuyerBook = 9, Buyer = 1234, Good = 8, Units = 12_000, Aboard = true });
        var bytes = SaveCodec.SerializeCompressed(NavalSave.CaptureOrNull(nb));
        var back = SaveCodec.DeserializeCompressed<NavalSave>(bytes).Restore();
        Assert.Equal(2, back.BargeLots.Count); Assert.Equal(nb.Hash(), back.Hash());
        Assert.Equal(bytes, SaveCodec.SerializeCompressed(NavalSave.CaptureOrNull(back)));
    }
}
