using Ravensguard.Content;
using Ravensguard.Sim.Combat;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Construction;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Rumours;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Travel;
using Ravensguard.Sim.Weather;
using Ravensguard.Sim.WorldGen;
using Ravensguard.Sim.WorldGen.Region;

namespace Ravensguard.Sim.Leisure;

/// <summary>
/// The leisure systems on the running world: builds the <see cref="LeisureWorld"/> from the world state (the contracts' pattern: what the bees, contests and minstrels read), and the hour (<see cref="OnHour"/>) that
/// <see cref="LeisureLink"/> runs on the tick worker after the hour's own passes. The world is built only when something is due: at hour 0 for the day's work, and in the fair day's hours while a contest of the day is open.
/// </summary>
public static class LeisureWiring
{
    /// <summary>The world as the leisure systems read it at a barrier. <paramref name="weather"/> and <paramref name="construction"/> may be null (a world without them has the temperate year and no standing pieces).</summary>
    public static LeisureWorld From(WorldState st, ContentDatabase? db, RegionWeather? weather, ConstructionWorld? construction, int nowDay)
    {
        var pop = st.Population; var region = pop.Region; var e = st.Economy!; var people = pop.People;
        var hero = st.Party?.Hero ?? EntityId.None; var cs = st.Crafting ??= new CraftState();
        cs.Book.Base ??= (p, s) => { if (p == hero) return st.Hero?.Skill(Ravensguard.Sim.Characters.HeroRecord.SkillId(s)) ?? 0; int i = people.IndexOf(p); return i >= 0 ? people.SkillLevelOf(i, s) : 0; };
        var fairs = db != null ? FairBook.From(db) : null;
        int cell = weather != null ? (st.EmbarkCellY + 8) * Continent.Size + st.EmbarkCellX + 8 : 0;
        // who lives where, once per world view (the adults of a settlement and its head count)
        int[][]? adults = null; int[]? counts = null;
        void Residents()
        {
            if (adults != null) return;
            int n = Math.Max(1, region.Settlements.Count); var lists = new List<int>[n]; counts = new int[n];
            for (int i = 0; i < n; i++) lists[i] = [];
            int day = nowDay;                                                                            // the hour's own day: the live clock is the game's, and a resumed world's may stand elsewhere
            for (int i = 0; i < people.Count; i++)
            {
                int s = people.HomeSettlement[i];
                if (s < 0 || s >= n || !people.IsAlive(i)) continue;
                counts[s]++;
                if (people.AgeYears(i, day) >= 16) lists[s].Add(i);
            }
            adults = [.. lists.Select(l => l.ToArray())];
        }
        PurseId? Treasury(int fief) => fief >= 0 && fief < region.Fiefs.Count && e.Ledger.TryFind(PurseKind.Treasury, region.Fiefs[fief].Id, out var tp) ? tp : null;
        IReadOnlyList<Shop> Shops(int s, Func<BusinessKind, bool> pick)
        {
            var prod = st.Production; var list = new List<Shop>(); if (prod == null) return list;
            foreach (var b in prod.Businesses) if (b.State == BusinessState.Open && b.Settlement == s && b.Store != null && pick(prod.KindOf(b))) list.Add(new Shop(b.Id, b.Purse, b.Store, b.Staff.Count));
            return list;
        }
        LeisureWorld? self = null;
        self = new LeisureWorld
        {
            Chronicle = st.Chronicle, Ids = st.Ids, Ledger = e.Ledger, People = people, Goods = e.Goods, Skills = cs.Book, Seed = st.Seed, HeroId = hero,
            SettlementNames = [.. region.Settlements.Select(s => s.Name)], SettlementIds = [.. region.Settlements.Select(s => s.Id)],
            PurseOf = p =>
            {
                if (p == hero) return e.Ledger.TryFind(PurseKind.Person, EconomyState.HeroOwner, out var hp) ? hp : null;
                int row = people.IndexOf(p), hh = row >= 0 ? people.Household[row] : -1;
                return hh >= 0 && hh < e.HouseholdCount ? e.HouseholdPurse[hh] : null;
            },
            StoreOf = p =>
            {
                if (p == hero) return st.Party?.Carried.Pack(e);
                int row = people.IndexOf(p), hh = row >= 0 ? people.Household[row] : -1;
                return hh >= 0 && hh < e.HouseholdCount ? e.HouseholdStore[hh] : null;
            },
            TreasuryOf = s => s >= 0 && s < region.Settlements.Count ? Treasury(region.Settlements[s].FiefIndex) : null,
            FiefOf = s => s >= 0 && s < region.Settlements.Count ? region.Settlements[s].FiefIndex : -1,
            FiefTreasury = Treasury,
            Adults = s => { Residents(); return s >= 0 && s < adults!.Length ? [.. adults[s].Select(i => people.IdOf(i))] : []; },
            PopulationOf = s => { Residents(); return s >= 0 && s < counts!.Length ? counts[s] : 0; },
            PlaceOf = p => { int r = people.IndexOf(p); return r >= 0 ? people.HomeSettlement[r] : -1; },
            AgeOf = (p, day) => { int r = people.IndexOf(p); return r >= 0 ? people.AgeYears(r, day) : 30; },
            Chandlers = s => Shops(s, k => k.Stations.Any(x => x.Kind == "candle_table")),
            Taverns = s => Shops(s, k => k.Id == "tavern"),
            DistanceM = (a, b) => a < 0 || b < 0 || a >= region.Settlements.Count || b >= region.Settlements.Count ? 0
                : IntMath.Isqrt((long)(region.Settlements[a].CenterX - region.Settlements[b].CenterX) * (region.Settlements[a].CenterX - region.Settlements[b].CenterX) + (long)(region.Settlements[a].CenterY - region.Settlements[b].CenterY) * (region.Settlements[a].CenterY - region.Settlements[b].CenterY)),
            MeanC = d => weather == null ? 12 : weather.DailyMeanTemp(cell, d).Floor(),
            RainTenthsMm = d => weather == null ? 0 : (int)((long)weather.DailyRainMm(cell, d).Raw * 10 >> Fixed.FracBits),
            PieceAt = (x, y, z) => { if (construction == null) return null; foreach (var b in construction.Book.Built.Values) if (b.X == x && b.Y == y && b.Z == z) return b.Piece; return null; },
            PiecesNear = (x, y, z, piece, reach) => { int n = 0; if (construction != null) foreach (var b in construction.Book.Built.Values) if (b.Piece == piece && Math.Abs(b.X - x) <= reach && Math.Abs(b.Y - y) <= reach) n++; return n; },
            SkepCells = () => construction == null ? [] : [.. construction.Book.Built.Values.Where(b => b.Piece == "skep").Select(b => (b.X, b.Y, b.Z)).OrderBy(c => c.Z).ThenBy(c => c.Y).ThenBy(c => c.X)],
            NextFair = doy => fairs?.Next(doy) is { } nx ? new NextFairInfo(nx.Fair.Id, nx.DaysUntil, nx.Fair.Contests) : null,
            HoldsFair = (id, s) =>
            {
                var def = fairs?.Defs.FirstOrDefault(d => d.Id == id); if (def == null || s < 0 || s >= region.Settlements.Count) return false;
                var cls = region.Settlements[s].Class;
                return FairBook.Holds(def, cls == SettlementClass.Town ? FairHolder.CharterTown : cls == SettlementClass.Village ? FairHolder.Village : FairHolder.Other);
            },
            PurseMites = (s, fairDay, kind) => fairs == null ? 0 : 100L * fairs.ContestPurse(st.Seed, (ulong)(s + 1), fairDay, (int)(fairDay % TimeConst.DaysPerYear) + 1, kind),
            Tell = (crew, settlement, hour) => Tell(st, db, crew, settlement, hour),
            FightBout = db == null ? null : (a, b, day) => HeroBout(st, db, cs.Book, a, b, day),
            // P8-CL-2: the fair's contests and the vice book's betting pools (nothing happens in a world with no vice book)
            ContestOpened = c => Vice.ContestBets.Opened(st, c, nowDay),
            ContestDrawn = c => Vice.ContestBets.Drawn(st, c, Contests.OddsPm(self!, c), nowDay),
            ContestSettled = c => Vice.ContestBets.Settled(st, c, nowDay),
            ContestCancelled = c => Vice.ContestBets.Cancelled(st, c, nowDay),
            BetOf = id => Vice.ContestBets.Info(st, id),
        };
        return self;
    }

    /// <summary>The minstrel tells what he holds to the hearers of the place (the rumour carriers' call, in the home region): the people of the place, innkeepers and merchants first.</summary>
    private static int Tell(WorldState st, ContentDatabase? db, IReadOnlyList<EntityId> crew, int settlement, long hour)
    {
        if (st.Talk is not { } ts || db == null) return 0;
        var tw = TalkWorld.From(st); var set = db.TryGet<Ravensguard.Content.TalkSettingsDef>("default", out var ts0) ? ts0 : Ravensguard.Sim.Dialogue.LineBook.Default.Settings;
        var rows = crew.Select(c => tw.People.IndexOf(c)).Where(i => i >= 0).ToList();
        return rows.Count == 0 ? 0 : RumourCarriers.Deliver(tw, ts, tw, ts, rows, settlement, hour, set);
    }

    /// <summary>The fight a wrestling bout between two people is fought through (the practice rules, bare hands, both under the fight's own brain): the winner, or null when it ended in a draw. Needs the fight content of the world.</summary>
    public static Func<EntityId, EntityId, int, EntityId?> WrestlingFight(FightContent fc, Func<EntityId, FighterKit> kit, ulong seed)
        => (a, b, day) =>
        {
            var setup = FightSetup.Wrestling(fc, kit(a) with { Person = a.Value }, kit(b) with { Person = b.Value }, seed, day * 86_400L + 11 * 3600, (ulong)(a.Value ^ b.Value));
            var w = setup.Start(fc, null);
            for (int t = 0; t < 20 * 180 && !w.IsOver; t++) w.StepWithAi();
            int win = w.HitsWinner();
            if (win < 0) return null;
            return w.Fighters[win].Team == 0 ? a : b;
        };

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentDatabase, FightContent> Fights = new();

    /// <summary>The hero's wrestling bout, fought through the fight resolver (bare hands, practice rules, both fighters under the fight's own brain): the winner by the fight's own count of clean falls, null when it ended in a draw.</summary>
    private static EntityId? HeroBout(WorldState st, ContentDatabase db, SkillBook book, EntityId a, EntityId b, int day)
    {
        var fc = Fights.GetValue(db, d => new FightContent(new CombatTables(d), d));
        FighterKit Kit(EntityId p) => new() { Name = p == st.Party?.Hero ? st.Hero?.Name ?? "Hero" : "Wrestler", Person = p.Value, Skill = Math.Max(10, book.Level(p, Skill.Melee)), Worn = [new WornItem("tunic", "linen")] };
        return WrestlingFight(fc, Kit, st.Seed)(a, b, day);
    }

    /// <summary>The hour (hour 0: the day's work of the bees and minstrels; every hour of a fair day: its contests).</summary>
    public static void OnHour(WorldState st, ContentDatabase? db, RegionWeather? weather, ConstructionWorld? construction, long hour)
    {
        if (st.Economy == null || st.Population.People.Count == 0) return;
        int hod = (int)(hour % 24), day = (int)(hour / 24);
        var book = st.Leisure;
        bool contestToday = book != null && book.Contests.Contests.Values.Any(c => !c.Paid && !c.Cancelled && c.FairDay == day);
        if (hod != 0 && !contestToday) return;
        var w = From(st, db, weather, construction, day);
        book ??= new LeisureBook();
        LeisureSystem.OnHour(w, book, hour);
        if (!book.IsEmpty) st.Leisure = book;
    }
}

/// <summary>The leisure systems' hour: the bees' and the minstrels' day at hour 0, the contests' every hour.</summary>
public static class LeisureSystem
{
    public static void OnHour(LeisureWorld w, LeisureBook book, long hour)
    {
        int day = (int)(hour / 24);
        if (hour % 24 == 0)
        {
            Beekeeping.OnDay(w, book.Bees, day);
            Minstrels.OnDay(w, book.Minstrels, day);
        }
        Contests.OnHour(w, book.Contests, hour);
    }
}
