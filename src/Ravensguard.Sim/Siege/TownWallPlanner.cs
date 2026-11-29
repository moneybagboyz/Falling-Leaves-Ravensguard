using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Siege;

/// <summary>
/// P8-TW-1 (town walls 8): the lords' wall works. On a season's first day (hour 6) the lord of a fief with a walled town whose circuit stands below the tier it was generated at (a ruin or a breach to mend) or whose lord is rich enough to go up a tier
/// posts the missing units as civic contracts, a batch at a time: the units are the very grids the generator stamps (<see cref="TownWallGrids"/>) on the ring's own free cells (a tier is built beside the one below, never over it), the materials are bought at
/// the market into the sites' piles, and the labour is paid from the lord's purse into the contract's escrow. The money is the town's murage fund first (the toll the town's market has taken, <see cref="TownWallWalls.MurageOf"/>) and then the lord's
/// own purse (a third of it at most). A palisade is a season's work; a stone curtain is years of it, so a siege can catch it half built. Every day at hour 6 the open wall sites are topped up from the market while the fund and purse last. No draw: the fiefs
/// go in id order, the towns in index order, the units in unit order.
/// </summary>
public static class TownWallPlanner
{
    public const int MaxUnitsPerBatch = 8;
    /// <summary>A lord goes up a tier on his own only when his purse holds this many times the first unit's cost.</summary>
    public const int RichTimes = 40;

    /// <summary>The season's planning: returns the units posted.</summary>
    public static int Season(SimWorld w, SiegeWorld sw, TownWallWalls tww, ConstructionWorld cw, EconomyWorld ew, GameTime now)
    {
        var pop = w.Population; var region = pop.Region; if (region.TownWalls is not { } circuits) return 0;
        int posted = 0; long sec = now.Seconds; int day = (int)now.TotalDays;
        foreach (var tw in circuits)
        {
            var st = region.Settlements[tw.Settlement]; if (st.FiefIndex < 0) continue;
            int hh = st.FiefIndex < pop.FiefLordHousehold.Length ? pop.FiefLordHousehold[st.FiefIndex] : -1; if (hh < 0 || pop.Households.MemberCount[hh] == 0) continue;
            int lordRow = pop.FiefLord[st.FiefIndex]; if (lordRow >= 0 && sw.IsHero(pop.People.IdOf(lordRow).Value)) continue;     // the hero builds his own walls
            var owner = pop.Households.IdOf(hh);
            if (cw.Book.Sites.Values.Any(s => s.Open && s.Blueprint.StartsWith($"town_wall_{tw.Index}_", StringComparison.Ordinal))) continue;       // one batch at a time
            if (ew.Markets.BookForSettlement(tw.Settlement) is not { } book) continue;
            posted += TryBatch(w, cw, ew, tww, tw, hh, owner, book, sec, day);
        }
        return posted;
    }

    private static int TryBatch(SimWorld w, ConstructionWorld cw, EconomyWorld ew, TownWallWalls tww, PlacedTownWall tw, int hh, EntityId owner, Ravensguard.Sim.Economy.Markets.MarketBook book, long sec, int day)
    {
        var eco = w.Economy; var led = eco.Ledger; var purse = eco.HouseholdPurse[hh];
        var fund = led.Open(PurseKind.Settlement, w.Population.Region.Settlements[tw.Settlement].Id);
        tww.Prepare(tw.Settlement, true);                                                         // the ring's chunks must be in the store before anything is placed on them
        int tier = tww.TierOf(tw.Settlement);
        var standing = tww.Standing(tw);
        // what to build: the generated units that no longer stand (mending), else the next tier's ring
        bool mending = tier < tw.Tier;
        var want = (mending ? TownWallUnits.Generated(tw).Where(u => u.Kind != UnitKind.Ditch && !standing.Contains(u.Index))
                            : tier >= 4 ? [] : TownWallUnits.RingOf(tw, tier + 1).Where(u => u.Kind != UnitKind.Ditch && !standing.Contains(u.Index))).ToList();
        if (want.Count == 0) return 0;
        int goal = mending ? tw.Tier : tier + 1;
        var sites = new List<EntityId>();
        void Undo() { for (int i = 0; i < sites.Count; i++) cw.UndoLast(owner, hh, sec); sites.Clear(); }
        long budget = led.Balance(fund).Mites + led.Balance(purse).Mites / 3, cost = 0;
        for (int i = 0; i < want.Count && sites.Count < MaxUnitsPerBatch; i++)
        {
            var u = want[i];
            var grid = TownWallGrids.Grid(tw, u, goal); if (grid == null) continue;
            var box = TownWallUnits.BoxOf(tw, u);
            var pr = cw.PlacePlanGrid(owner, PurseKind.Household, hh, grid, TownWallWalls.SiteLabel(tw, u), box.X, box.Y, sec + i);
            if (!pr.Ok) continue;                                                                 // a building or a wall stands there: the unit waits
            var site = cw.Site(pr.Site)!;
            long c = cw.LabourMites(cw.LabourUnits(site)); foreach (var (g, grams) in cw.Needed(site)) c += book.QuoteBuy(g, grams);
            if (sites.Count > 0 && cost + c > budget) { cw.UndoLast(owner, hh, sec + i); continue; }
            if (!mending && sites.Count == 0 && led.Balance(purse).Mites < c * RichTimes) { cw.UndoLast(owner, hh, sec + i); return 0; }     // a lord goes up a tier only when he is rich
            sites.Add(pr.Site); cost += c;
        }
        if (sites.Count == 0) return 0;
        // the fund pays first: what the toll has taken moves to the lord's purse to meet the labour and the materials
        long fromFund = Math.Min(led.Balance(fund).Mites, cost);
        if (fromFund > 0) led.Transfer(fund, purse, new Coin(fromFund), TransferReason.Subsidy);
        Buy(w, ew, cw, sites, hh, book, purse, day, ew.Markets.HouseholdParty(hh));
        foreach (var id in sites) cw.Post(owner, PurseKind.Household, id, ContractKind.Civic, tw.Settlement, sec);
        return sites.Count;
    }

    private static void Buy(SimWorld w, EconomyWorld ew, ConstructionWorld cw, List<EntityId> sites, int hh, Ravensguard.Sim.Economy.Markets.MarketBook book, PurseId purse, int day, Ravensguard.Sim.Economy.Markets.MarketParty party)
    {
        var eco = w.Economy; var led = eco.Ledger; long labour = 0;
        foreach (var id in sites) labour += cw.LabourMites(cw.LabourUnits(cw.Site(id)!));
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
    }

    /// <summary>The day's top-up: the open wall sites of every town buy what their piles still lack at the market, while the lord's purse (the fund moved to it) lasts. Returns the sites topped up.</summary>
    public static int Daily(SimWorld w, SiegeWorld sw, ConstructionWorld cw, EconomyWorld ew, int day)
    {
        var pop = w.Population; var region = pop.Region; if (region.TownWalls is not { } circuits) return 0;
        int n = 0;
        foreach (var tw in circuits)
        {
            var st = region.Settlements[tw.Settlement]; if (st.FiefIndex < 0) continue;
            int hh = st.FiefIndex < pop.FiefLordHousehold.Length ? pop.FiefLordHousehold[st.FiefIndex] : -1; if (hh < 0 || pop.Households.MemberCount[hh] == 0) continue;
            var owner = pop.Households.IdOf(hh);
            var open = cw.Book.Sites.Values.Where(s => s.Open && s.Owner == owner && s.Blueprint.StartsWith($"town_wall_{tw.Index}_", StringComparison.Ordinal)).Select(s => s.Id).ToList();
            if (open.Count == 0 || ew.Markets.BookForSettlement(tw.Settlement) is not { } book) continue;
            var eco = w.Economy; var led = eco.Ledger; var purse = eco.HouseholdPurse[hh];
            var fund = led.Open(PurseKind.Settlement, st.Id);
            long toMove = led.Balance(fund).Mites; if (toMove > 0) led.Transfer(fund, purse, new Coin(toMove), TransferReason.Subsidy);
            Buy(w, ew, cw, open, hh, book, purse, day, ew.Markets.HouseholdParty(hh)); n += open.Count;
        }
        return n;
    }
}

/// <summary>The lords' wall works (H5 hour 6, the planning on a season's first day), after the sieges' day. A no-op in a world without generated circuits or a construction world.</summary>
[AbstractSystem]
public sealed class TownWallPlannerSystem : AbstractSystem
{
    public TownWallPlannerSystem() : base("town_wall_planner", TickPhase.H5DailyGlobals, SystemOrder.SiegesDaily + 7) { }

    public override void Step(TickContext ctx)
    {
        if (ctx.HourOfDay != 6) return;
        var sw = ctx.World.Get<SiegeWorld>(); if (sw?.TownWalls is not { } tww) return;
        var cw = ctx.World.Get<ConstructionWorld>(); var ew = ctx.World.Get<EconomyWorld>(); if (cw == null || ew == null) return;
        if (ctx.IsSeasonStartDay) TownWallPlanner.Season(ctx.World, sw, tww, cw, ew, ctx.Time);
        TownWallPlanner.Daily(ctx.World, sw, cw, ew, (int)ctx.Day);
    }
}
