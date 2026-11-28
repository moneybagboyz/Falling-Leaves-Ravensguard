using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Naval;

/// <summary>
/// P8-LW-5b (harbours 3.6, R3): the lords' harbour planner. On a season's first day (hour 6) a lord whose fief has a coastal settlement with no harbour row, a household purse holding one and a half times the plan's cost
/// (the materials at the market's ask and the contract's labour), and the right to build on the shore there, places two <c>harbour_quay</c> modules and a <c>warehouse_timber</c> where the placer would have put a generated harbour
/// (<see cref="HarbourPlacer.PlaceOne"/>: the shore tile nearest the settlement's centre), buys the materials at the market into the sites' piles, and posts each site as a civic contract (<see cref="ContractKind.Civic"/>); the hero may take it,
/// else a builder of the region does. One harbour a fief a year, and one fief's plan at a time. Every day at hour 6 a finished quay with a warehouse beside it that no row knows is opened as a harbour with the lord's business
/// (<see cref="HarbourOps.FoundBuilt"/>). No draw: the fiefs go in id order and the placement is the placer's own.
/// </summary>
public static class HarbourPlanner
{
    public const string Quay = "harbour_quay", Warehouse = "warehouse_timber";
    /// <summary>The naval book's trade key (kind, fief) that holds the year of a fief's last plan.</summary>
    public const byte PlanKind = 5;

    /// <summary>The season's planning; returns the harbours posted (each a quay pair and a warehouse as three sites).</summary>
    public static int Season(SimWorld w, HarbourOps ops, ConstructionWorld cw, GameTime now)
    {
        var pop = w.Population; var region = pop.Region; var eco = w.Economy; var led = eco.Ledger; var ew = ops.Economy;
        int posted = 0; long sec = now.Seconds; int day = (int)now.TotalDays; int year = now.Year;
        for (int f = 0; f < region.Fiefs.Count; f++)
        {
            int hh = f < pop.FiefLordHousehold.Length ? pop.FiefLordHousehold[f] : -1; if (hh < 0 || pop.Households.MemberCount[hh] == 0) continue;
            var owner = pop.Households.IdOf(hh);
            if (cw.Book.Sites.Values.Any(s => s.Open && s.Owner == owner && s.Blueprint is Quay or Warehouse)) continue;                          // one plan at a time
            var nbk = ops.Peek;
            if (nbk != null && nbk.Trade.GetValueOrDefault((PlanKind, f), -1) == year) continue;                                                // one a year
            if (nbk != null && nbk.Harbours.Rows.Values.Any(r => (uint)r.Settlement < (uint)region.Settlements.Count && region.Settlements[r.Settlement].FiefIndex == f)) continue;
            // the fief's settlements, the largest first (ties by index), the first that has a shore the placer takes
            foreach (int s in region.Fiefs[f].Settlements.OrderByDescending(x => region.Settlements[x].TargetPop).ThenBy(x => x))
            {
                if (HarbourPlacer.PlaceOne(region, s) is not { } h || ew.Markets.BookForSettlement(s) is not { } book) continue;
                if (!TryPlan(w, ops, cw, hh, owner, f, s, h, book, sec, day, year)) continue;
                posted++; break;
            }
        }
        return posted;
    }

    private static bool TryPlan(SimWorld w, HarbourOps ops, ConstructionWorld cw, int hh, EntityId owner, int fief, int settlement, PlacedHarbour h, Ravensguard.Sim.Economy.Markets.MarketBook book, long sec, int day, int year)
    {
        var eco = w.Economy; var led = eco.Ledger; var purse = eco.HouseholdPurse[hh];
        var sites = new List<EntityId>();
        void Undo() { for (int i = 0; i < sites.Count; i++) cw.UndoLast(owner, hh, sec); }
        // the sites: two quay modules along the shore and the warehouse inland (the placer's own cells, turned as it turned them)
        int modules = Math.Min(2, h.Modules);
        for (int m = 0; m < modules; m++)
        {
            var (mx, my) = h.ModuleAt(m);
            var pr = cw.PlacePlan(owner, PurseKind.Household, hh, h.PlanOf(m), mx, my, h.Turns, false, sec + m);
            if (!pr.Ok) { Undo(); return false; }
            sites.Add(pr.Site);
        }
        var wr = cw.PlacePlan(owner, PurseKind.Household, hh, Warehouse, h.WarehouseX, h.WarehouseY, h.Turns, false, sec + modules);
        if (!wr.Ok) { Undo(); return false; }
        sites.Add(wr.Site);
        // the cost: the materials at the market's ask and the contracts' labour; the lord must hold one and a half times it
        long materials = 0, labour = 0;
        foreach (var id in sites)
        {
            var s = cw.Site(id)!; labour += cw.LabourMites(cw.LabourUnits(s));
            foreach (var (g, grams) in cw.Needed(s)) materials += book.QuoteBuy(g, grams);
        }
        if (led.Balance(purse).Mites * 2 < (materials + labour) * 3) { Undo(); return false; }
        // buy what the market has into the piles, then post each site (the escrow takes the labour)
        var party = ops.Economy.Markets.HouseholdParty(hh);
        foreach (var id in sites)
        {
            var s = cw.Site(id)!; var pile = cw.PileOf(s);
            foreach (var (g, grams) in cw.Needed(s).ToList())
            {
                long need = grams - pile.Qty(g); if (need <= 0) continue;
                var res = book.Buy(party, g, need, 3000, day, Math.Max(0, led.Balance(purse).Mites - labour));
                if (res.Qty > 0) Store.Move(eco.HouseholdStore[hh], pile, g, res.Qty);
            }
            cw.Refresh(s);
        }
        foreach (var id in sites) cw.Post(owner, PurseKind.Household, id, ContractKind.Civic, settlement, sec);
        var nb = ops.Book; nb.Trade[(PlanKind, fief)] = year; nb.Touch();
        return true;
    }

    /// <summary>The day's handover: a finished quay with a warehouse beside it is opened as a harbour with the lord's business. Returns the rows made.</summary>
    public static List<HarbourRow> Daily(HarbourOps ops, ConstructionWorld cw) => ops.FoundBuilt(cw.Rooms);
}

/// <summary>The lords' harbour planner and the day's handover (H5 hour 6; the planning on a season's first day), after the sieges' day. A no-op without a construction world, a naval host or a coast.</summary>
[AbstractSystem]
public sealed class HarbourPlannerSystem : AbstractSystem
{
    public HarbourPlannerSystem() : base("harbour_planner", TickPhase.H5DailyGlobals, SystemOrder.SiegesDaily + 6) { }

    public override void Step(TickContext ctx)
    {
        if (ctx.HourOfDay != 6) return;
        var ops = HarbourOps.For(ctx.World); var cw = ctx.World.Get<ConstructionWorld>(); if (ops == null || cw == null) return;
        if (ctx.IsSeasonStartDay) HarbourPlanner.Season(ctx.World, ops, cw, ctx.Time);
        var region = ctx.World.Population.Region;
        foreach (var row in HarbourPlanner.Daily(ops, cw))
        {
            var place = region.Settlements[row.Settlement].Id;
            var lord = ctx.World.Population.People.IdOf(ops.Economy.Production.ById(new EntityId(row.Business))!.Owner);
            ctx.Outbox.Chronicle(ctx.Time, "harbour_opened", "ch_hb_opened", [ChronParam.Place("place", place), ChronParam.Person("lord", lord), ChronParam.Count("moorings", row.Moorings.Count)],
                [place, lord], [Why.Of(CauseKind.Trade, "ch_note_hb_opened")], ("harbour", row.Id.ToString()));
        }
    }
}
