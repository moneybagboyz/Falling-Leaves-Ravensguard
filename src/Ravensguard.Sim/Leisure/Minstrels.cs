using System.Globalization;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>What a night's playing came to (spec 4): the pay from the tavern's purse, the audience's gifts, the meal, the hearings the tales made, and why nothing was played (when it was not).</summary>
public readonly record struct PlayResult(bool Played, long PayMites, long GiftMites, bool Meal, int Tales, string Why);

/// <summary>
/// The minstrels (docs/specs/phase8/21-bees-contests-minstrels.md section 4). A person who plays for his living, the hero or an NPC, with the Minstrelsy skill and an instrument (a lute, harp or fiddle: goods; the
/// hero's is read from his pack). A night in a tavern is paid by its keeper from the tavern's purse and with a meal from its store; the audience adds gifts; a lord's hall may keep a minstrel on a stipend. What a minstrel
/// holds of the news he tells his hearers (<see cref="LeisureWorld.Tell"/>, the rumour system's carriers), so a minstrel on his circuit carries news from town to town. Every coin is a transfer; streams: 0x8E2.
/// </summary>
public static class Minstrels
{
    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);
    private static int Doy(int day) => day % TimeConst.DaysPerYear + 1;
    public static readonly string[] Instruments = ["fiddle", "lute", "harp"];

    /// <summary>A night's pay at a tavern is the unskilled day (150 mites) x (50 + skill) / 100, and at most a third of the tavern's purse; a meal of 400 g of bread; up to 6 households give 1 to 7 mites by how well he played.</summary>
    public const long DayMites = 150, MealBreadG = 400;
    public const int PayBasePct = 50, MaxGivers = 6, GiverMinMites = 100, StipendDays = 3, HallMinSkill = 30, TavernMinPop = 150;
    /// <summary>How often a minstrel plays at home (every this many days, offset by his id) and how many nearby settlements are on his circuit, one a season.</summary>
    public const int PlayEveryDays = 5, CircuitSize = 3;

    /// <summary>How well he plays, 0 to 140: his skill, and 10 more with an instrument in hand.</summary>
    public static int Quality(int skill, bool instrument) => Math.Clamp(skill, 0, 100) + (instrument ? 10 : 0);

    public static long PayOf(int skill) => DayMites * (PayBasePct + Math.Clamp(skill, 0, 100)) / 100;

    /// <summary>Whether a person has an instrument: the hero must carry one (a lute, harp or fiddle); an NPC's is on his row.</summary>
    public static string? InstrumentOf(LeisureWorld w, MinstrelBook book, EntityId p)
    {
        if (p != w.HeroId) return book.Rows.TryGetValue(p.Value, out var r) ? r.Instrument : null;
        var store = w.StoreOf(p); if (store == null) return null;
        foreach (var name in Instruments) if (w.GoodId(name) is { } g && store.Qty(g) > 0) return name;
        return null;
    }

    // ------------------------------------------------------------------ taking up the lute

    /// <summary>
    /// Day 3: a settlement of 150 or more people with a tavern and no minstrel may find one (150 in 1,000, stream 0x8E2, key the year and the settlement): an adult of 16 to 45 who is not the hero, with a fiddle (50 in 100), a lute
    /// (35) or a harp (15) and a skill of 20 to 44.
    /// </summary>
    public static void Recruit(LeisureWorld w, MinstrelBook book, int year, int day)
    {
        if (book.RecruitedYear >= year) return;
        book.RecruitedYear = year;
        for (int s = 0; s < w.SettlementCount; s++)
        {
            if (w.PopulationOf(s) < TavernMinPop || w.Taverns(s).Count == 0 || book.Rows.Values.Any(m => m.Home == s && m.Person != w.HeroId.Value)) continue;
            if (DetRng.Range(w.Seed, year, (ulong)s, RngStreams.MinstrelRecruit, 0, 0, 1000) >= 150) continue;
            var cands = new List<EntityId>();
            foreach (var p in w.Adults(s)) { if (p == w.HeroId || book.Rows.ContainsKey(p.Value)) continue; int a = w.AgeOf(p, day); if (a >= 16 && a <= 45) cands.Add(p); }
            if (cands.Count == 0) continue;
            var who = cands[DetRng.Range(w.Seed, year, (ulong)s, RngStreams.MinstrelRecruit, 1, 0, cands.Count)];
            int roll = DetRng.Range(w.Seed, year, who.Value, RngStreams.MinstrelRecruit, 2, 0, 100);
            book.Rows[who.Value] = new Minstrel { Person = who.Value, Home = s, Instrument = roll < 50 ? "fiddle" : roll < 85 ? "lute" : "harp" };
            w.Skills.Set(who, Skill.Minstrelsy, (long)DetRng.Range(w.Seed, year, who.Value, RngStreams.MinstrelRecruit, 3, 20, 45) * CraftMath.MicroPerLevel);
        }
    }

    /// <summary>The hero takes up the trade (his row is made the first time he plays); false when he has no instrument.</summary>
    public static Minstrel? TakeUp(LeisureWorld w, MinstrelBook book, EntityId person)
    {
        if (book.Rows.TryGetValue(person.Value, out var have)) return have;
        if (InstrumentOf(w, book, person) is not { } inst) return null;
        var row = new Minstrel { Person = person.Value, Home = Math.Max(0, w.PlaceOf(person)), Instrument = inst };
        book.Rows[person.Value] = row;
        return row;
    }

    // ------------------------------------------------------------------ playing

    /// <summary>
    /// A minstrel plays in a tavern of <paramref name="settlement"/> (spec 4): the tavern's keeper pays from the tavern's purse (at most a third of it), gives a meal from its store, up to six households of the place give
    /// small gifts, and he tells what he holds to the hearers. The skill is used once. Nothing is played without an instrument, a tavern that can pay or an audience.
    /// </summary>
    public static PlayResult PlayTavern(LeisureWorld w, MinstrelBook book, EntityId person, int settlement, int day, int hour = 20)
    {
        var row = TakeUp(w, book, person); if (row == null) return new(false, 0, 0, false, 0, "no_instrument");
        var shops = w.Taverns(settlement); if (shops.Count == 0) return new(false, 0, 0, false, 0, "no_tavern");
        if (w.PurseOf(person) is not { } mine) return new(false, 0, 0, false, 0, "no_purse");
        int skill = w.Level(person, Skill.Minstrelsy); long pay = PayOf(skill), paid = 0; bool meal = false;
        Shop? host = null;
        foreach (var sh in shops) if (w.Ledger.Balance(sh.Purse).Mites >= 3 * pay) { host = sh; break; }
        if (host is { } h)
        {
            if (w.Ledger.Transfer(h.Purse, mine, new Coin(pay), TransferReason.Wage)) paid = pay;
            if (paid > 0 && w.GoodId("bread") is { } bread && w.StoreOf(person) is { } ms && h.Store.Qty(bread) >= MealBreadG) meal = Store.Move(h.Store, ms, bread, MealBreadG);
        }
        long gifts = Gifts(w, person, settlement, Quality(skill, true), mine);
        int tales = Tell(w, person, settlement, day, hour);
        w.Use(person, Skill.Minstrelsy, 40, day * 86_400 + hour * 3600);
        row.Played++; row.LastPlayedDay = day; row.EarnedMites += paid + gifts;
        return new(true, paid, gifts, meal, tales, host == null ? "no_pay" : "");
    }

    /// <summary>A fair: the minstrel plays to the crowd (twelve households), for gifts only, and tells his tales.</summary>
    public static PlayResult PlayFair(LeisureWorld w, MinstrelBook book, EntityId person, int settlement, int day)
    {
        var row = TakeUp(w, book, person); if (row == null) return new(false, 0, 0, false, 0, "no_instrument");
        if (w.PurseOf(person) is not { } mine) return new(false, 0, 0, false, 0, "no_purse");
        int skill = w.Level(person, Skill.Minstrelsy);
        long gifts = Gifts(w, person, settlement, Quality(skill, true), mine, givers: 2 * MaxGivers);
        int tales = Tell(w, person, settlement, day, 15);
        w.Use(person, Skill.Minstrelsy, 40, day * 86_400 + 15 * 3600);
        row.Played++; row.LastPlayedDay = day; row.EarnedMites += gifts;
        return new(true, 0, gifts, false, tales, "");
    }

    private static long Gifts(LeisureWorld w, EntityId person, int settlement, int quality, PurseId mine, int givers = MaxGivers)
    {
        long total = 0; int n = 0; var seen = new HashSet<int> { mine.Index };
        long each = 1 + quality / 20;
        foreach (var a in w.Adults(settlement))
        {
            if (n >= givers) break;
            if (a == person || w.PurseOf(a) is not { } ap || !seen.Add(ap.Index) || w.Ledger.Balance(ap).Mites < GiverMinMites) continue;
            if (w.Ledger.Transfer(ap, mine, new Coin(each), TransferReason.Gift)) { total += each; n++; }
        }
        return total;
    }

    private static int Tell(LeisureWorld w, EntityId person, int settlement, int day, int hour)
        => w.Tell?.Invoke([person], settlement, day * 24L + hour) ?? 0;

    // ------------------------------------------------------------------ a lord's hall

    /// <summary>A lord's hall keeps a minstrel (skill 30 or more, a fief with a treasury): from now a stipend each season's first day. False when he cannot be kept.</summary>
    public static bool Keep(LeisureWorld w, MinstrelBook book, EntityId person, int fief, int day)
    {
        if (!book.Rows.TryGetValue(person.Value, out var row) || w.FiefTreasury(fief) == null || w.Level(person, Skill.Minstrelsy) < HallMinSkill || row.KeptBy >= 0) return false;
        row.KeptBy = fief; row.KeptSinceDay = day;
        w.Note(day * 86_400L + 20 * 3600, "minstrel_kept", "ch_p8_minstrel_kept", "ch_note_minstrel_hall", CauseKind.Trade, [person],
            new Dictionary<string, string> { ["person"] = N((long)person.Value), ["fief"] = N(fief), ["hero"] = person == w.HeroId ? "1" : "0" }, [ChronParam.Person("person", person)]);
        return true;
    }

    private static void Stipends(LeisureWorld w, MinstrelBook book, int day)
    {
        foreach (var m in book.Rows.Values)
        {
            if (m.KeptBy < 0 || w.FiefTreasury(m.KeptBy) is not { } treasury || w.PurseOf(new EntityId(m.Person)) is not { } mine) continue;
            var who = new EntityId(m.Person);
            long pay = PayOf(w.Level(who, Skill.Minstrelsy)) * StipendDays;
            if (w.Ledger.Balance(treasury).Mites >= 4 * pay && w.Ledger.Transfer(treasury, mine, new Coin(pay), TransferReason.Stipend)) m.EarnedMites += pay;
            if (w.Level(who, Skill.Minstrelsy) < HallMinSkill / 2) m.KeptBy = -1;                      // a hall lets go a minstrel who has lost his hand
        }
    }

    // ------------------------------------------------------------------ the day

    /// <summary>
    /// One day (hour 0): the recruiting (day 3), a stipend on each season's first day, and the NPC minstrels' playing: at home every five days (offset by id), on a fair day to the fair's crowd, and on the fifth day of a season
    /// at the next of the three nearest settlements on his circuit. The hero plays only when he asks.
    /// </summary>
    public static void OnDay(LeisureWorld w, MinstrelBook book, int day)
    {
        int doy = Doy(day), year = day / TimeConst.DaysPerYear;
        if (doy == BeeRules.RecruitDay) Recruit(w, book, year, day);
        if ((doy - 1) % TimeConst.DaysPerSeason == 0) Stipends(w, book, day);
        bool fairToday = w.NextFair?.Invoke(doy) is { DaysUntil: 0 };
        foreach (var m in book.Rows.Values.ToList())
        {
            var who = new EntityId(m.Person);
            if (who == w.HeroId) continue;
            if (m.LastPlayedDay == day) continue;
            if (fairToday) { PlayFair(w, book, who, m.Home, day); continue; }
            if ((doy - 1) % TimeConst.DaysPerSeason == 4) { var dest = CircuitStop(w, m, doy); if (dest >= 0) { PlayTavern(w, book, who, dest, day); continue; } }
            if ((day + (int)(m.Person % PlayEveryDays)) % PlayEveryDays == 0) PlayTavern(w, book, who, m.Home, day);
        }
    }

    /// <summary>The stop of the season on a minstrel's circuit: the three nearest settlements to his home that have a tavern, nearest first, one a season in turn; -1 when there are none.</summary>
    public static int CircuitStop(LeisureWorld w, Minstrel m, int doy)
    {
        var near = new List<(long D, int S)>();
        for (int s = 0; s < w.SettlementCount; s++) if (s != m.Home && w.Taverns(s).Count > 0) near.Add((w.DistanceM(m.Home, s), s));
        near.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : a.S.CompareTo(b.S));
        if (near.Count == 0) return -1;
        int k = Math.Min(CircuitSize, near.Count);
        return near[((doy - 1) / TimeConst.DaysPerSeason) % k].S;
    }
}
