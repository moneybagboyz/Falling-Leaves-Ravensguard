using System.Runtime.CompilerServices;
using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Animals;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Carts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Economy.Markets;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Naval;

/// <summary>
/// P8-LW-5b (leftovers 3.10, R4): barge cargo. Each barge of the running sea has a crew of two of the village nearest its upstream end (the first man's household is the freight purse). The regional carters' lot between two books that
/// lie within 2 km of the two ends of one barge's waterway does not move at once: it goes into the barge's hold when the barge lies at the seller's end (else it waits, and nothing moves that day), is listed at the buyer's book when the
/// voyage reaches the buyer's end, and the freight, the crew's wages for the leg (150 mites a man-day), shared among the lots delivered by their mass, is paid by the buyer to the freight purse. Lots ride in book order, then good id.
/// Saved as naval key 10. Integer only, no draw.
/// </summary>
public sealed class BargeOps
{
    public const int EndRadiusM = 2000, CrewMen = 2, WageMitesPerManDay = 150, KCrew1 = 6, KCrew2 = 7;
    private static readonly ConditionalWeakTable<EconomyWorld, BargeOps> Cache = new();
    private readonly EconomyWorld _ew; private readonly SimWorld _w; private readonly ArmyWorld _aw;
    private BargeOps(EconomyWorld ew, ArmyWorld aw) { _ew = ew; _w = ew.World; _aw = aw; }

    /// <summary>The barge world of a simulated world, or null while it has no economy, no naval host or no waterway big enough for a barge.</summary>
    public static BargeOps? For(SimWorld w)
    {
        var ew = w.Get<EconomyWorld>(); var aw = w.Get<ArmyWorld>();
        if (ew == null || aw?.Sea == null) return null;
        return Cache.TryGetValue(ew, out var ops) ? ops : Cache.GetValue(ew, e => new BargeOps(e, aw));
    }

    private NavalBook? Peek => _aw.Sea!.Peek();
    private RideBook? Rides => _aw.Sea!.Rides();

    private static long D2(int ax, int ay, int bx, int by) { long dx = ax - bx, dy = ay - by; return dx * dx + dy * dy; }

    /// <summary>The barges of the sea, by waterway: (waterway id, vehicle, the two ends in region metres).</summary>
    private IEnumerable<(Waterway Way, VehicleRow Barge)> Barges()
    {
        var nb = Peek; var rides = Rides; if (nb == null || rides == null) yield break;
        foreach (var w in _w.Population.Region.Waterways.OrderBy(x => x.Id))
            if (w.Points.Length >= 2 && nb.Trade.TryGetValue((2, w.Id), out long id) && rides.Vehicles.Find(new EntityId((ulong)id)) is { } v) yield return (w, v);
    }

    /// <summary>The barge that serves the two settlements (one within 2 km of each end of its waterway), the end the seller is at (0 upstream, 1 the mouth) and whether the barge lies at that end now (within 300 m).</summary>
    public (VehicleRow Barge, Waterway Way, int SellerEnd, bool AtSeller)? Serving(int seller, int buyer)
    {
        var region = _w.Population.Region; var s = region.Settlements[seller]; var b = region.Settlements[buyer];
        foreach (var (w, v) in Barges())
        {
            var a = w.Points[0]; var z = w.Points[^1]; long r2 = (long)EndRadiusM * EndRadiusM;
            int se = -1;
            if (D2(s.CenterX, s.CenterY, a.X, a.Y) <= r2 && D2(b.CenterX, b.CenterY, z.X, z.Y) <= r2) se = 0;
            else if (D2(s.CenterX, s.CenterY, z.X, z.Y) <= r2 && D2(b.CenterX, b.CenterY, a.X, a.Y) <= r2) se = 1;
            if (se < 0) continue;
            var (ex, ey) = se == 0 ? (a.X, a.Y) : (z.X, z.Y);
            bool at = D2((int)((v.XMm - _aw.OriginXMm) / 1000), (int)((v.YMm - _aw.OriginYMm) / 1000), ex, ey) <= 300L * 300;
            return (v, w, se, at);
        }
        return null;
    }

    /// <summary>The first man's household purse of a barge's crew (the freight purse), or null when it has none.</summary>
    public PurseId? FreightPurse(int waterway)
    {
        var nb = Peek; if (nb == null || !nb.Trade.TryGetValue(((byte)KCrew1, waterway), out long id)) return null;
        var pt = _w.People; int row = pt.IndexOf(new EntityId((ulong)id)); if (row < 0 || pt.Household[row] < 0) return null;
        return _w.Economy.HouseholdPurse[pt.Household[row]];
    }

    /// <summary>Crews a barge of two men of the village nearest its upstream end (sailors first, then fishers, then idle men; never the hero, a soldier or a man away), if it has none yet; true when it has a crew.</summary>
    public bool Crew(Waterway w)
    {
        var nb = _aw.Sea!.Ensure(); var pt = _w.People; var region = _w.Population.Region;
        if (nb.Trade.ContainsKey(((byte)KCrew1, w.Id))) return true;
        int day = (int)_w.Population.NowDay;
        var byDist = Enumerable.Range(0, region.Settlements.Count).OrderBy(s => D2(region.Settlements[s].CenterX, region.Settlements[s].CenterY, w.Points[0].X, w.Points[0].Y)).ThenBy(s => s).Take(4).ToList();
        var men = new List<int>();
        foreach (int near in byDist)                                                                              // the nearest village's men first; a village with too few lends from the next
        {
            var cand = Enumerable.Range(0, pt.Count).Where(i => pt.IsAlive(i) && pt.Sex[i] == Sex.Male && pt.HomeSettlement[i] == near && pt.AgeYears(i, day) is >= 16 and <= 50 && !_aw.IsHero(pt.IdOf(i).Value)
                && _aw.Soldiers?.Book.Rows.ContainsKey(pt.IdOf(i).Value) != true && !_aw.Book.IsAway(pt.IdOf(i).Value) && pt.Household[i] >= 0 && !men.Contains(i)
                && pt.Occupation[i] is Occupation.Sailor or Occupation.Fisher or Occupation.None or Occupation.Labourer)
                .OrderBy(i => pt.Occupation[i] == Occupation.Sailor ? 0 : pt.Occupation[i] == Occupation.Fisher ? 1 : pt.Occupation[i] == Occupation.None ? 2 : 3).ThenBy(i => i);
            foreach (int i in cand) { if (men.Count >= CrewMen) break; men.Add(i); }
            if (men.Count >= CrewMen) break;
        }
        if (men.Count < CrewMen) return false;
        for (int k = 0; k < CrewMen; k++) { pt.Occupation[men[k]] = Occupation.Sailor; nb.Trade[((byte)(KCrew1 + k), w.Id)] = (long)pt.IdOf(men[k]).Value; }
        nb.Touch();
        return true;
    }

    /// <summary>A lot just bought for a book goes into the barge's hold (the goods leave the buyer's store, which holds them till the barge reaches the buyer's end); returns the units loaded (the hold's room decides).</summary>
    public long Load(VehicleRow barge, MarketParty buyer, int sellerBook, int buyerBook, ushort good, long units)
    {
        var nb = _aw.Sea!.Ensure(); if (units <= 0) return 0;
        long moved = Store.MoveUpTo(buyer.Store, barge.Cargo, good, units);
        if (moved <= 0) return 0;
        var lot = nb.BargeLots.FirstOrDefault(l => l.Barge == barge.Id.Value && l.SellerBook == sellerBook && l.BuyerBook == buyerBook && l.Good == good && l.Buyer == buyer.Id.Value && l.Aboard);
        if (lot != null) lot.Units += moved;
        else nb.BargeLots.Add(new BargeLot { Barge = barge.Id.Value, SellerBook = sellerBook, BuyerBook = buyerBook, Buyer = buyer.Id.Value, Good = good, Units = moved, Aboard = true });
        nb.BargeLots.Sort((a, b) => a.Barge != b.Barge ? a.Barge.CompareTo(b.Barge) : a.SellerBook != b.SellerBook ? a.SellerBook.CompareTo(b.SellerBook) : a.BuyerBook != b.BuyerBook ? a.BuyerBook.CompareTo(b.BuyerBook) : a.Good.CompareTo(b.Good));
        nb.Touch();
        return moved;
    }

    /// <summary>
    /// The hour's deliveries: a barge that lies within 300 m of the buyer's end hands its lots over (from the hold into the buyer's store, listed at the buyer's book), and the freight, the leg's wages for the crew, is shared among the lots
    /// delivered by their mass and paid by each buyer to the freight purse. Returns the lots delivered.
    /// </summary>
    public int Hour(int day)
    {
        var nb = Peek; var rides = Rides; if (nb == null || rides == null || nb.BargeLots.Count == 0) return 0;
        var region = _w.Population.Region; var eco = _w.Economy; var led = eco.Ledger; int delivered = 0;
        foreach (var group in nb.BargeLots.Where(l => l.Aboard).GroupBy(l => l.Barge).OrderBy(g => g.Key).ToList())
        {
            if (rides.Vehicles.Find(new EntityId(group.Key)) is not { } barge) continue;
            var due = new List<BargeLot>();
            foreach (var l in group.OrderBy(l => l.BuyerBook).ThenBy(l => l.Good))
            {
                var st = region.Settlements[l.BuyerBook];
                var w = Barges().FirstOrDefault(x => x.Barge.Id.Value == group.Key).Way; if (w == null) continue;
                var end = D2(st.CenterX, st.CenterY, w.Points[0].X, w.Points[0].Y) <= D2(st.CenterX, st.CenterY, w.Points[^1].X, w.Points[^1].Y) ? w.Points[0] : w.Points[^1];
                if (D2((int)((barge.XMm - _aw.OriginXMm) / 1000), (int)((barge.YMm - _aw.OriginYMm) / 1000), end.X, end.Y) <= 300L * 300) due.Add(l);
            }
            if (due.Count == 0) continue;
            var way = Barges().First(x => x.Barge.Id.Value == group.Key).Way;
            long legMm = new WaterPath(way).LengthMm; int mmps = rides.Works.Voyages.TryGetValue(barge.Id, out var vy) && vy.GroundMmps > 0 ? vy.GroundMmps : 1500;
            long legSec = Voyages.LegSeconds(legMm, mmps);
            long wages = Math.Max(1, (legSec * CrewMen * WageMitesPerManDay + 86399) / 86400);                      // the crew's wages for the leg
            long totalMass = due.Sum(l => eco.Goods.MassG(l.Good, l.Units)); var freightPurse = FreightPurse(way.Id);
            foreach (var l in due)
            {
                var book = _ew.Markets.AllBooks().FirstOrDefault(b => b.SettlementIndex == l.BuyerBook); var party = book?.Merchants.FirstOrDefault(x => x.Id.Value == l.Buyer);
                if (book == null || party == null) continue;
                Store.Move(barge.Cargo, party.Store, l.Good, l.Units);
                long share = totalMass <= 0 ? 0 : wages * eco.Goods.MassG(l.Good, l.Units) / totalMass;
                if (share > 0 && freightPurse is { } fp && led.Transfer(party.Purse, fp, new Coin(share), TransferReason.Fee)) l.FreightMites = share;
                book.List(party, l.Good, l.Units, 1000, day, merchantLot: true);
                nb.BargeLots.Remove(l); delivered++;
            }
        }
        if (delivered > 0) nb.Touch();
        return delivered;
    }
}

/// <summary>The barges' hour (H1 after the ships): lots reach the buyer's end. A no-op while no lot rides.</summary>
[AbstractSystem]
public sealed class BargeHourSystem : AbstractSystem
{
    public BargeHourSystem() : base("barge_lots", TickPhase.H1Caravans, SystemOrder.Ships + 3) { }
    public override void Step(TickContext ctx)
    {
        if (BargeOps.For(ctx.World) is { } ops) ops.Hour((int)ctx.Day);
    }
}
