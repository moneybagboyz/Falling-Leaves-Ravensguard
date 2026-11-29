using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>Builds the <see cref="LeisureScreenView"/> from a desk (read only: nothing is changed, nothing is drawn from a stream).</summary>
public static class LeisureScreens
{
    public static LeisureScreenView Of(LeisureDesk d, int settlement, long coinMites)
    {
        var w = d.World; var book = d.Book; int day = d.Day, doy = day % TimeConst.DaysPerYear + 1, year = day / TimeConst.DaysPerYear;
        var hero = w.HeroId; int skill = w.Level(hero, Skill.Beekeeping);
        int toHarvest = doy <= BeeRules.HarvestDay ? BeeRules.HarvestDay - doy : TimeConst.DaysPerYear - doy + BeeRules.HarvestDay;
        var skeps = w.SkepCells();
        var hives = new List<HiveRow>();
        foreach (var h in book.Bees.LiveOf(hero.Value))
        {
            int gardens = h.HasCell ? Math.Min(BeeRules.MaxGardens, w.PiecesNear(h.X, h.Y, h.Z, "bee_garden", BeeRules.GardenReachCells)) : 0;
            long yield = BeeRules.YieldG(BeeRules.ForagePm(9, 9, 100, gardens), h.StrengthPm, skill);
            long take = Math.Max(0, h.StoresG + yield - BeeRules.WinterNeedG);
            hives.Add(new HiveRow(h.Id, h.Place, w.PlaceName(h.Place), h.StrengthPm, h.StoresG, h.HasCell, h.HarvestYear, yield, take, take * BeeRules.WaxPm / 1000, gardens));
        }
        var swarms = d.SwarmsAt(settlement).Select(s => new SwarmRow(s.Id, s.StrengthPm, Math.Max(0, s.LastDay - day))).ToList();
        var sellers = d.SwarmSellers(settlement).Select(s => new SellerRow(s.Keeper, w.NameOf(new EntityId(s.Keeper)), s.PriceMites)).ToList();
        int free = skeps.Count(c => !book.Bees.Live.Any(h => h.HasCell && h.X == c.X && h.Y == c.Y && h.Z == c.Z));
        var years = book.Bees.Years.OrderByDescending(y => y.Year).Take(3).Select(y => new YearRow(y.Year, y.ForagePm, y.Hives, y.HoneyG, y.WaxG, y.Wintered, y.Lost)).ToList();

        // contests: the open ones by fair day, then the last two finished
        string Name(ulong p) => p == Contests.NoOne || p == hero.Value ? "" : w.NameOf(new EntityId(p));
        var contests = new List<ContestRow>();
        var all = book.Contests.Contests.Values.OrderBy(c => c.Paid || c.Cancelled ? 1 : 0).ThenBy(c => c.Paid || c.Cancelled ? -c.FairDay : c.FairDay).ThenBy(c => c.Id).ToList();
        int finished = 0;
        foreach (var c in all)
        {
            bool done = c.Paid || c.Cancelled; if (done && ++finished > 2) continue;
            int hi = c.Entrants.IndexOf(hero.Value); bool entered = hi >= 0;
            var odds = Contests.OddsPm(w, c).ToDictionary(x => x.Person, x => x.Pm);
            var ents = c.Entrants.Select(p => new EntrantRow(Name(p), p == hero.Value, odds.GetValueOrDefault(p))).ToList();
            bool can = !done && !c.Drawn && day <= c.FairDay && !entered && c.Entrants.Count < Contests.MaxEntrants && coinMites >= c.Fee;
            bool shoot = c.Kind == ContestKind.Archery && c.Drawn && !done && day == c.FairDay && entered && hi < c.Scores.Count && c.Scores[hi] < 0;
            var bouts = c.Bouts.Select(b => new BoutRow(b.Round, b.Slot, Name(b.A), Name(b.B), b.Winner == Contests.NoOne ? "" : b.Winner == hero.Value ? "*" : Name(b.Winner))).ToList();
            ContestBetRow? bet = null;
            if (w.BetOf?.Invoke(c.Id) is { } info && info.Odds.Count == c.Entrants.Count)
                bet = new ContestBetRow(info.Pool, info.Open && !done && day <= c.FairDay, info.Staked.Sum(),
                    [.. c.Entrants.Select((p, i) => new RunnerRow(i, Name(p), p == hero.Value, info.Odds[i], info.Staked[i], info.HeroStaked[i], info.Weight[i]))]);
            string winner = c.Winner == Contests.NoOne ? "" : c.Winner == hero.Value ? "*" : Name(c.Winner);
            contests.Add(new ContestRow(c.Id, c.Kind, c.Settlement, w.PlaceName(c.Settlement), c.FairDay, Math.Max(0, c.FairDay - day), c.PurseMites, c.Fee, ents, entered, can, shoot, entered && hi < c.Scores.Count ? c.Scores[hi] : -1,
                c.Drawn, c.Paid, c.Cancelled, winner, c.PaidMites, c.Patron != 0, bouts, Contests.RatingOf(w, c.Kind, hero), bet));
        }

        // the minstrel
        book.Minstrels.Rows.TryGetValue(hero.Value, out var row);
        string? inst = Minstrels.InstrumentOf(w, book.Minstrels, hero);
        int mskill = w.Level(hero, Skill.Minstrelsy);
        int home = row?.Home ?? settlement;
        var circuit = new List<CircuitStopRow>();
        if (home >= 0)
        {
            var near = new List<(long D, int S)>();
            for (int s = 0; s < w.SettlementCount; s++) if (s != home && w.Taverns(s).Count > 0) near.Add((w.DistanceM(home, s), s));
            near.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.S.CompareTo(b.S));
            int k = Math.Min(Minstrels.CircuitSize, near.Count);
            for (int i = 0; i < k; i++) circuit.Add(new CircuitStopRow(near[i].S, w.PlaceName(near[i].S), (int)near[i].D, ((doy - 1) / TimeConst.DaysPerSeason) % k == i, near[i].S == settlement));
        }
        string keptName = row is { KeptBy: >= 0 } ? w.PlaceName(row.KeptBy) : "";
        int fief = w.FiefOf(settlement);
        var m = new MinstrelRow(inst != null, inst ?? "", mskill, row?.Played ?? 0, row?.EarnedMites ?? 0, row?.KeptBy ?? -1, keptName, row is not { KeptBy: >= 0 } && mskill >= Minstrels.HallMinSkill && fief >= 0 && w.FiefTreasury(fief) != null,
            settlement >= 0 && w.Taverns(settlement).Count > 0, w.NextFair?.Invoke(doy) is { DaysUntil: 0 }, row?.LastPlayedDay == day, Minstrels.PayOf(mskill), circuit);
        return new LeisureScreenView(day, doy, settlement, w.PlaceName(settlement), skill, toHarvest, Math.Max(0, BeeRules.WinterDay - doy), book.Bees.YearOf(year) != null, hives, swarms, sellers, free, Beekeeping.SwarmPriceMites(w), years, contests, m, coinMites);
    }
}
