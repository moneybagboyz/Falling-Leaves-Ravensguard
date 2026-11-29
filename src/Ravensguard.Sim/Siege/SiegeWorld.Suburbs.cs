using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Burning;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Unrest;
using Ravensguard.Sim.WarSupply;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Siege;

/// <summary>The suburbs outside a circuit (town walls 8): who lives in the huts and what a besieger takes or burns there. Numbers in one place.</summary>
public static class SuburbConfig
{
    /// <summary>Of a suburb household's coin and of its goods, the shares a plunder takes (per cent): nothing stands between the huts and the host.</summary>
    public const int PlunderCoinPct = 60, PlunderGoodsPct = 60;
    /// <summary>Of the goods of a burnt hut's household, the share that burns with it (per cent).</summary>
    public const int BurnLossPct = 50;
    /// <summary>A suburb house is one in three of a town's households at the most, one for each plot.</summary>
    public const int HouseholdsDiv = 3;
    /// <summary>A lord's host plunders the suburbs when its baggage holds under this many days of food.</summary>
    public const int ForageBelowDays = 10;
    /// <summary>What the besieger has done to the suburbs of a siege (<see cref="SiegeRow.Suburbs"/> bits).</summary>
    public const int Plundered = 1, Burned = 2;
}

public sealed partial class SiegeWorld
{
    /// <summary>The suburbs of a place: its town circuit's plots (none for a place with no circuit, a castle seat or an older world).</summary>
    public IReadOnlyList<SuburbPlot> SuburbsOf(int place) => Armies.Region.TownWalls?.FirstOrDefault(t => t.Settlement == place)?.Suburbs ?? [];

    /// <summary>
    /// The households that live in a place's suburbs: one household for each plot, the town's households of the highest ids first (the newest and the poorest settle outside), at most a third of the town's. A pure function of the plots and the household
    /// table, so every reader names the same ones.
    /// </summary>
    public List<int> SuburbHouseholds(int place)
    {
        var plots = SuburbsOf(place); var ht = Armies.Households; var res = new List<int>(); if (plots.Count == 0) return res;
        var town = new List<int>();
        for (int h = 0; h < ht.Count; h++) if (ht.MemberCount[h] > 0 && ht.Settlement[h] == place) town.Add(h);
        int n = Math.Min(plots.Count, town.Count / SuburbConfig.HouseholdsDiv);
        for (int k = 0; k < n; k++) res.Add(town[town.Count - 1 - k]);
        return res;
    }

    /// <summary>
    /// The besieger plunders the suburbs (town walls 8): from each suburb household 60 per cent of its coin goes to the host's soldiers (a ledger transfer, <see cref="TransferReason.Plunder"/>) and 60 per cent of its goods to the host's baggage (store moves, mass
    /// kept); each such household bears <c>plundered</c>; <c>suburb_plundered</c> goes on the siege's chain. Once a siege. The hero's order and the AI's forage are the same call.
    /// </summary>
    public HeroAnswer Plunder(ArmyEnv e, SiegeRow s)
    {
        _lastHour = e.Hour; _env = e;
        var hs = Hs; var econ = W.Economy; if (hs == null || econ == null) return new(false, "ars_no_suburbs", s.Place);
        if (!s.Open) return new(false, "ars_no_siege", s.Place);
        if (s.State == SiegeState.Assault) return new(false, "ars_assault_on", s.Place);
        var homes = SuburbHouseholds(s.Place); if (homes.Count == 0) return new(false, "ars_no_suburbs", s.Place);
        if ((s.Suburbs & SuburbConfig.Plundered) != 0) return new(false, "ars_done_plunder", s.Place);
        var hid = new HostId(s.Supply); if (!hs.Exists(hid)) return new(false, "ars_no_siege", s.Place);
        var purse = hs.SoldiersPurse(hid); var bag = hs.BaggageOf(hid); var led = econ.Ledger; var cat = econ.Goods; var ht = Armies.Households; var ub = W.Get<UnrestBook>();
        long coin = 0, grams = 0; int houses = 0;
        foreach (int h in homes)
        {
            long take = led.Balance(econ.HouseholdPurse[h]).Mites * SuburbConfig.PlunderCoinPct / 100, before = coin + grams;
            if (take > 0 && led.Transfer(econ.HouseholdPurse[h], purse, new Coin(take), TransferReason.Plunder)) coin += take;
            var store = econ.HouseholdStore[h];
            foreach (var (g, q) in store.Rows()) { long mv = q * SuburbConfig.PlunderGoodsPct / 100; if (mv > 0) grams += Store.MoveUpTo(store, bag, g, mv) * Math.Max(1, cat.MassG(g, 1)); }
            if (coin + grams > before) houses++;
        }
        Armies.Book.Hosts.TryGetValue(s.Host, out var host);
        var cause = OnSiege(s, "ch_note_sg_suburb_plunder");
        var entry = Chron(e, "suburb_plundered", "ch_sg_suburb_plundered", [ChronParam.Person("besieger", new EntityId(host?.Commander ?? 0)), ChronParam.Place("place", PlaceId(s.Place)), ChronParam.Count("houses", houses), ChronParam.Count("kg", (int)(grams / 1000)), ChronParam.Mites("taken", coin)],
            host?.Commander is { } c and not 0 ? [PlaceId(s.Place), new EntityId(c)] : [PlaceId(s.Place)], cause);
        s.Suburbs |= SuburbConfig.Plundered; s.SuburbMites += coin; s.SuburbG += grams;
        if (ub != null) foreach (int h in homes) if (ht.MemberCount[h] > 0) ub.Add(ht.IdOf(h).Value, "plundered", (int)e.Day, entry.Value);
        return new(true, "ars_plundered", s.Place, houses);
    }

    /// <summary>
    /// The besieger burns the suburbs (town walls 8): a torch to each hut through the fire rules (<see cref="FireWorld.Ignite"/>, the cause the siege: the huts burn, spread and are fought as any fire), half the goods of each burnt hut's household burn with it
    /// (destroyed as burned), the household bears <c>burned_out</c>, and <c>suburb_burned</c> goes on the siege's chain. Once a siege; a world with no fire rules, or whose huts the weather will not light, burns none and says so.
    /// </summary>
    public HeroAnswer Burn(ArmyEnv e, SiegeRow s)
    {
        _lastHour = e.Hour; _env = e;
        var econ = W.Economy; var fw = W.Get<FireWorld>(); if (econ == null || fw == null) return new(false, "ars_no_fire", s.Place);
        if (!s.Open) return new(false, "ars_no_siege", s.Place);
        if (s.State == SiegeState.Assault) return new(false, "ars_assault_on", s.Place);
        var plots = SuburbsOf(s.Place); var homes = SuburbHouseholds(s.Place); if (plots.Count == 0 || homes.Count == 0) return new(false, "ars_no_suburbs", s.Place);
        if ((s.Suburbs & SuburbConfig.Burned) != 0) return new(false, "ars_done_burn", s.Place);
        Armies.Book.Hosts.TryGetValue(s.Host, out var host); var commander = new EntityId(host?.Commander ?? 0);
        TownWalls?.PrepareSuburbs(s.Place);                                                              // the huts' chunks go in the store, so the fire world can adopt them
        var prev = fw.Chronicle;
        fw.Chronicle = (when, type, key, ps, subjects, causes, data) => e.Chronicler.Chron(when, type, key, ps, subjects, causes, data);
        int huts = 0; var burnt = new List<int>(); long sec = e.Hour * 3600;
        try
        {
            var cause = FireCause.Siege(new EntityId(s.Entry), commander);
            for (int k = 0; k < plots.Count; k++)
                if (LightHut(fw, plots[k], sec, cause)) { huts++; if (k < homes.Count) burnt.Add(homes[k]); }
        }
        finally { fw.Chronicle = prev; }
        if (huts == 0) return new(false, "ars_no_fire", s.Place);
        var ht = Armies.Households; var ub = W.Get<UnrestBook>();
        foreach (int h in burnt) { var store = econ.HouseholdStore[h]; foreach (var (g, q) in store.Rows()) store.DestroyUpTo(g, q * SuburbConfig.BurnLossPct / 100, DestroyReason.Burned); }
        var entry = Chron(e, "suburb_burned", "ch_sg_suburb_burned", [ChronParam.Person("besieger", commander), ChronParam.Place("place", PlaceId(s.Place)), ChronParam.Count("huts", huts), ChronParam.Count("houses", burnt.Count)],
            commander.Value != 0 ? [PlaceId(s.Place), commander] : [PlaceId(s.Place)], OnSiege(s, "ch_note_sg_suburb_burn"));
        s.Suburbs |= SuburbConfig.Burned; s.SuburbBurned += huts;
        if (ub != null) foreach (int h in burnt) if (ht.MemberCount[h] > 0) ub.Add(ht.IdOf(h).Value, "burned_out", (int)e.Day, entry.Value);
        return new(true, "ars_burned", s.Place, huts);
    }

    /// <summary>A torch to one hut: the first cell of its 6 x 5 box, roof first, that holds fuel and takes the flame. False when none does (the hut is stone or nobody's chunk holds it).</summary>
    private static bool LightHut(FireWorld fw, SuburbPlot p, long sec, FireCause cause)
    {
        fw.EnsureAdopted(p.X + 3, p.Y + 2);
        for (int z = 2; z >= 0; z--)
            for (int y = p.Y; y < p.Y + 5; y++)
                for (int x = p.X; x < p.X + 6; x++)
                    if (fw.FuelAt(x, y, z).Burns && fw.Ignite(x, y, z, sec, cause)) return true;
        return false;
    }
}
