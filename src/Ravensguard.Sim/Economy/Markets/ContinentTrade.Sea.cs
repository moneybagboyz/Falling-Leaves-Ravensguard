using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Caravans;
using Ravensguard.Sim.Continental;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Naval;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Economy.Markets;

/// <summary>A sea trip a merchant weighs (harbours 3.4): the working harbour whose quay the carts run to, and the kilometres of sea to the neighbour.</summary>
public sealed record SeaTrip(SeaGate Gate, int Km);

public sealed partial class ContinentTrade
{
    private readonly Dictionary<(int From, int Quay), CaravanPath?> _legs = [];

    /// <summary>The world's harbours (null in a world with no naval host: no sea gates).</summary>
    private HarbourOps? Harbours => HarbourOps.For(_ew.World);

    /// <summary>
    /// The cart leg of a sea trip (harbours 3.4): the road from the merchant's market to the quay's settlement, or, where the market is that town, a path of no length (the carts stand at the quay). Null when no road joins them.
    /// Cached: a pure function of the region.
    /// </summary>
    private CaravanPath? LegTo(int market, int quay)
    {
        if (_legs.TryGetValue((market, quay), out var hit)) return hit;
        var region = _ew.World.Population.Region; CaravanPath? p = null;
        if (market == quay)
        {
            int node = (uint)market < (uint)region.Settlements.Count ? region.Settlements[market].RoadNode : -1;
            if (node >= 0 && node < region.RoadNodes.Count)
            {
                var home = RegionCoord.OfCell(region.CellX, region.CellY);
                p = CaravanPath.FromPoints([(home.OriginXM + region.RoadNodes[node].X, home.OriginYM + region.RoadNodes[node].Y, RoadClass.Road)]);
            }
        }
        else p = CaravanRoads.BuildBetween(region, market, quay, false);
        return _legs[(market, quay)] = p;
    }

    /// <summary>Days a ship sails the way (at least one) and what its crew costs both ways at the labourer's rate (the sea freight of harbours 3.4).</summary>
    private (int Days, long FreightMites) SeaFreight(HarbourOps ops, int km)
    {
        var d = ops.Rules.D; int days = Math.Max(1, (km + d.SailKmPerDay - 1) / d.SailKmPerDay);
        return (days, 2L * days * d.CallCrew * RecipeBook.WagePerDay(WageClass.Unskilled));
    }

    /// <summary>The owner of a sea call's store: 0 the hold, 1 the consignment, 2 the ship's own id (a logical ship, no vehicle row yet).</summary>
    private static EntityId SeaOwner(Caravan c, int k) => EntityId.MakeIn(IdKind.Other, c.Home, c.Id.Serial + 0x200_0000UL * (ulong)(k + 1));

    // ------------------------------------------------------------------ at the quay

    /// <summary>One hour of a caravan whose trip ends at a quay: a call is started on arrival and stepped each hour until the ship is gone, then the carts load the imports from the warehouse and go home.</summary>
    private void SeaGateHour(TickContext ctx, ContinentState st, Caravan c, long endSec, GameTime time)
    {
        var ops = Harbours; if (ops == null) return;
        var nb = ops.Book;
        if (!nb.Calls.TryGetValue((long)c.Id.Value, out var call))
        {
            if (endSec < c.WaitUntilSec) return;
            SeaCallStart(ctx, st, c, endSec, time, ops, nb);
            return;
        }
        if (ops.StepCall(call, endSec, 3600)) return;
        SeaCallEnd(ctx, c, call, ops, nb);
    }

    /// <summary>Home with the cart's cargo: the harbour is gone (its business closed), so nothing is traded (the trip's goods go back to the home books at settlement).</summary>
    private void SeaAbort(TickContext ctx, Caravan c)
    {
        c.Cargo.Clear(); c.SeaHarbour = 0; c.TradedAtGate = true;
        c.State = CaravanState.Inbound; c.Region = c.Home; c.WaitUntilSec = (ctx.Hour + 1) * 3600 + 2 * 3600L;
    }

    private void SeaCallStart(TickContext ctx, ContinentState st, Caravan c, long endSec, GameTime time, HarbourOps ops, NavalBook nb)
    {
        if (!nb.Harbours.Rows.TryGetValue(c.SeaHarbour, out var row) || ops.BusinessOf(row) is not { State: BusinessState.Open }) { SeaAbort(ctx, c); return; }
        var led = _econ.Ledger; var cat = _econ.Goods; var rl = Link.Mine; var et = rl.ForNeighbour(c.Neighbour);
        var cargo = _econ.OpenStore(StoreKind.Chest, c.Id, 0, 0, enforce: false);
        var hold = _econ.OpenStore(StoreKind.Chest, SeaOwner(c, 0), 0, 0, enforce: false);
        var consignment = _econ.OpenStore(StoreKind.Chest, SeaOwner(c, 1), 0, 0, enforce: false);
        var nbs = st.Summaries[c.Neighbour]; int spread = _econ.Money.SpreadHalfPermille;
        var book = _books().FirstOrDefault(b => b.SettlementIndex == c.Settlement);
        var (days, freight) = SeaFreight(ops, SeaKmOf(ops, c.Neighbour));
        var picks = new List<long>();
        if (et != null && book != null)
        {
            // what the ship takes: the carts' goods the neighbour can pay for this season (its coin is minted to the caravan's account now, the goods leave with the ship)
            foreach (var (g, q) in cargo.Rows().ToList())
            {
                if (_local[g]) continue;
                int k = Array.IndexOf(ContinentRules.TrackedGoods, cat.StringId(g)); int idx = k >= 0 ? nbs.PriceIdx[k] : 1000;
                long bid = book.Goods[g].RefMicro * idx / 1000 * (1000 - spread) / 1000;
                if (bid <= 0) continue;
                long budget = Math.Max(0, et.PayBudgetMites - et.CoinNetIn);
                long take = Math.Min(q, (long)((Int128)budget * 1_000_000 / bid)); if (take <= 0) continue;
                long pay = Price(bid, take, 1000); if (pay <= 0) continue;
                Store.Move(cargo, consignment, g, take);
                led.Mint(c.Account, new Coin(pay), SourceReason.Immigrate);
                et.CoinNetIn += pay; ExportedMites += pay; ExportedUnits[g] += take;
                if (k >= 0) et.StockNetOut[k] += cat.MassG(g, take);
            }
            // the back-haul, bought at the neighbour's ask with the account's coin (less the freight and the duty to come) and brought in the hold
            long capMass = 0, capVol = 0; foreach (var v in c.Vehicles) { capMass += Vehicles.CapKg(v) * 1000L; capVol += Vehicles.CapLitres(v) * 1000L; }
            long avail = Math.Max(0, led.Balance(c.Account).Mites - freight - 2000) * 90 / 100, spent = 0;       // a tenth of the coin stays for the duty and the fees
            foreach (var line in c.Cargo)
            {
                ushort g = line.Good; long massPerUnit = Math.Max(1, cat.MassG(g, 1)), volPerUnit = Math.Max(1, cat.VolumeMl(g, 1));
                int k = Array.IndexOf(ContinentRules.TrackedGoods, cat.StringId(g)); int idx = k >= 0 ? nbs.PriceIdx[k] : 1000;
                long ask = book.Goods[g].RefMicro * idx / 1000 * (1000 + spread) / 1000;
                if (ask <= 0) continue;
                long units = Math.Min(line.Units, Math.Min(capMass / massPerUnit, capVol / volPerUnit));
                if (k >= 0) units = Math.Min(units, (et.SpareG[k] + et.StockNetOut[k]) / massPerUnit);
                units = Math.Min(units, (long)((Int128)Math.Max(0, avail - spent) * 1_000_000 / ask));
                if (units <= 0) continue;
                long cost = Price(ask, units, 1000);
                if (cost <= 0 || !led.Sink(c.Account, new Coin(cost), SinkReason.Emigrate)) continue;
                spent += cost;
                hold.Create(g, units, CreateReason.Import); picks.Add(g); picks.Add(units);
                et.CoinNetIn -= cost; ImportedMites += cost; ImportedUnits[g] += units;
                if (k >= 0) et.StockNetOut[k] -= cat.MassG(g, units);
                capMass -= units * massPerUnit; capVol -= units * volPerUnit;
            }
        }
        // the crew's pay both ways leaves the region with them (a foreign crew: they go home with it)
        long paidFreight = Math.Min(freight, led.Balance(c.Account).Mites);
        if (paidFreight > 0 && led.Sink(c.Account, new Coin(paidFreight), SinkReason.Emigrate)) { if (et != null) et.CoinNetIn -= paidFreight; WagesMites += paidFreight; } else paidFreight = 0;
        var live = ops.Live(row, (int)(endSec / 3600 % 24));
        var mooring = row.Moorings[0];
        var call = ShipCall.Start((long)c.Id.Value, SeaOwner(c, 2), hold, consignment, c.Account, live, ops.Env(row), endSec + days * 86400L, mooring.XMm, mooring.YMm + 100_000, 100_000);
        call.Harbour = row.Id; call.HoldOwner = SeaOwner(c, 0); call.ConsignOwner = SeaOwner(c, 1); call.Picks = [.. picks]; call.FreightMites = paidFreight; call.Caravan = c.Id.Value;
        nb.Calls[call.Id] = call; nb.Touch();
        c.WaitUntilSec = endSec;
        _ = time;
    }

    private static int SeaKmOf(HarbourOps ops, int neighbour) => ops.SeaKm(neighbour) ?? 0;

    private void SeaCallEnd(TickContext ctx, Caravan c, ShipCall call, HarbourOps ops, NavalBook nb)
    {
        var cargo = _econ.OpenStore(StoreKind.Chest, c.Id, 0, 0, enforce: false);
        var hold = _econ.OpenStore(StoreKind.Chest, call.HoldOwner, 0, 0, enforce: false);
        var consignment = _econ.OpenStore(StoreKind.Chest, call.ConsignOwner, 0, 0, enforce: false);
        if (call.DutyPaid)
        {
            foreach (var (g, q) in hold.Rows().ToList()) hold.Destroy(g, q, DestroyReason.Export);                    // the ship sails with the exports
            if (nb.Harbours.Rows.TryGetValue(call.Harbour, out var row) && row.Warehouse != null)
                for (int i = 0; i + 1 < call.Picks.Length; i += 2) Store.MoveUpTo(row.Warehouse, cargo, (ushort)call.Picks[i], call.Picks[i + 1]);   // the carts take their imports from the warehouse
        }
        else
        {
            foreach (var (g, q) in consignment.Rows().ToList()) Store.Move(consignment, cargo, g, q);                    // an unpaid duty: nothing was landed or taken; the ship goes home with its hold
            foreach (var (g, q) in hold.Rows().ToList()) hold.Destroy(g, q, DestroyReason.Export);
        }
        nb.Calls.Remove(call.Id); nb.Touch();
        c.Cargo.Clear(); c.TradedAtGate = true;
        c.State = CaravanState.Inbound; c.Region = c.Home; c.WaitUntilSec = (ctx.Hour + 1) * 3600 + 2 * 3600L;
    }
}
