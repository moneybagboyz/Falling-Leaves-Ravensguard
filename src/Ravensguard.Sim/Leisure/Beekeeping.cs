using System.Globalization;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>
/// The arithmetic of the bee yard (docs/specs/phase8/21-bees-contests-minstrels.md section 2), all integer, all pure: the forage a year's weather allowed, the honey a colony brings in, and the odds of a colony
/// seeing the spring. Nothing here reads the world, so the tests and the soak read the same numbers the runtime does.
/// </summary>
public static class BeeRules
{
    /// <summary>A flying day: mean temperature at or above this (degrees) and rain below this (tenths of a millimetre).</summary>
    public const int FlyMinC = 12, FlyRainTenths = 10;
    /// <summary>The weighted flying days (spring + 2 x summer, 0 to 45) of a usual year; the forage is 1,000 there.</summary>
    public const int UsualWeighted = 27;
    /// <summary>A summer with less rain than this (tenths of a millimetre, 5 mm) in all is a drought: the flowers fail and the forage falls to 600 in 1,000.</summary>
    public const int DroughtTenths = 50, DroughtPm = 600;
    /// <summary>What a full colony brings in a usual year, and what it must keep to see the winter out (grams).</summary>
    public const long BaseYieldG = 16_000, WinterNeedG = 7_000;
    /// <summary>The wax rendered from the comb of honey taken, per thousand by mass.</summary>
    public const int WaxPm = 100;
    /// <summary>A bee garden within reach lengthens the season by this (permille of the forage), at most <see cref="MaxGardens"/> counted, within this reach in cells.</summary>
    public const int GardenPm = 120, MaxGardens = 3, GardenReachCells = 20;
    /// <summary>The chance (pm) a colony survives a winter, before the cold and the hunger; the cold costs this much per day at or under <see cref="ColdC"/> degrees; hunger up to <see cref="HungerMaxPm"/>.</summary>
    public const int SurvivePm = 920, ColdDayPm = 15, ColdC = -5, HungerMaxPm = 600;
    /// <summary>A colony that comes through a winter gains strength; one that reaches <see cref="SwarmStrengthPm"/> may cast a swarm (this chance in a thousand), which takes <see cref="SwarmTakesPm"/> of its strength.</summary>
    public const int SpringGainPm = 200, SwarmStrengthPm = 800, SwarmChancePm = 400, SwarmTakesPm = 350, NewSwarmPm = 450;
    /// <summary>The days of the year the bees' calendar turns on (1 to 60): recruiting, swarming, catching, the end of the swarm's flight, the harvest, the sales, the chapel's candles and the winter check.</summary>
    public const int RecruitDay = 3, SwarmDay = 12, CatchDay = 13, SwarmEndDay = 17, HarvestDay = 31, SaleDay = 32, CandleDay = 46, WinterDay = 60;
    /// <summary>The price a household pays for honey is the base price times this, scaled by the year's forage (a poor year's honey is dear).</summary>
    public const int PriceMinPm = 600, PriceMaxPm = 1600;
    /// <summary>The honey a household buys at the keeper's door, and the coin it must hold to buy any (mites).</summary>
    public const long DoorBuyG = 400, DoorBuyerMinMites = 600;
    /// <summary>The honey a keeper's own household keeps back before it sells (grams); a chandler's batch of wax (grams) and what it makes of it (grams of candle).</summary>
    public const long KeeperKeepG = 1_500, CandleBatchWaxG = 10_000, CandleBatchOutG = 9_500;
    /// <summary>What the chapel buys in a winter, at most (grams of candle).</summary>
    public const long ChapelCandlesG = 20_000;
    /// <summary>A swarm sold or caught: skill chance (pm) = base + per x skill; the weight of a swarm in honey (kg) for its price.</summary>
    public const int CatchBasePm = 400, CatchPerSkillPm = 6, SwarmValueKg = 8;

    public static bool IsFlyingDay(int meanC, int rainTenths) => meanC >= FlyMinC && rainTenths < FlyRainTenths;

    /// <summary>The year's forage in permille (1,000 a usual year): the weighted flying days of spring and summer over the usual, halved to 600 by a drought, and a garden's 120 each.</summary>
    public static int ForagePm(int springFlyingDays, int summerFlyingDays, int summerRainTenths, int gardens)
    {
        int weighted = Math.Clamp(springFlyingDays, 0, 15) + 2 * Math.Clamp(summerFlyingDays, 0, 15);
        long f = (long)weighted * 1000 / UsualWeighted;
        if (summerRainTenths < DroughtTenths) f = f * DroughtPm / 1000;
        f += GardenPm * Math.Clamp(gardens, 0, MaxGardens);
        return (int)Math.Clamp(f, 0, 1500);
    }

    /// <summary>What a colony of the given strength (pm) gathers in a year of the given forage (pm), grams: a keeper's skill (0 to 100) earns up to 30 in 100 more than the novice's 90.</summary>
    public static long YieldG(int foragePm, int strengthPm, int skill)
        => BaseYieldG * Math.Clamp(foragePm, 0, 1500) / 1000 * Math.Clamp(strengthPm, 0, 1000) / 1000 * (900 + 4 * Math.Clamp(skill, 0, 100)) / 1000;

    /// <summary>The chance (pm) a colony sees the spring: <see cref="SurvivePm"/>, less the cold days and the hunger (the shortfall of its stores against <see cref="WinterNeedG"/>).</summary>
    public static int WinterSurvivePm(int coldDays, long storesG)
    {
        long hunger = storesG >= WinterNeedG ? 0 : Math.Min(HungerMaxPm, (WinterNeedG - Math.Max(0, storesG)) * HungerMaxPm / WinterNeedG);
        return (int)Math.Clamp(SurvivePm - ColdDayPm * Math.Max(0, coldDays) - hunger, 0, 1000);
    }

    /// <summary>The price per kilogram a household pays at the door: the base price times 600 to 1,600 pm by the year's forage (2,000 less the forage, so a poor year's honey is dear and a rich year's cheap).</summary>
    public static long DoorPriceMitesPerKg(long basePerKg, int foragePm) => basePerKg * Math.Clamp(2000 - foragePm, PriceMinPm, PriceMaxPm) / 1000;
}

/// <summary>
/// The bee yard (spec 2): keepers take up bees, colonies swarm, are caught and bought, the honey and wax are taken in the autumn and sold, and the winter takes the weak. Every coin that moves is a ledger
/// transfer between two real purses; honey and wax come into the world through <see cref="CreateReason.Harvest"/>. Streams: 0x8E0 (swarming, catching, the winter), 0x8E1 (who takes up bees).
/// </summary>
public static class Beekeeping
{
    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);
    private static int Doy(int day) => day % TimeConst.DaysPerYear + 1;
    private static long Sec(int day, int hour = 0) => day * 86_400L + hour * 3600L;

    // ------------------------------------------------------------------ the year's forage

    /// <summary>The forage of the year that day <paramref name="day"/> (any day of it) belongs to, from the weather of days 1 to 30; gardens counted by the caller.</summary>
    public static (int ForagePm, int SpringFly, int SummerFly, int SummerRainTenths) Forage(LeisureWorld w, int day, int gardens)
    {
        long start = (long)(day / TimeConst.DaysPerYear) * TimeConst.DaysPerYear;
        int spring = 0, summer = 0, rain = 0;
        for (int d = 0; d < 30; d++)
        {
            int r = w.RainTenthsMm(start + d);
            if (BeeRules.IsFlyingDay(w.MeanC(start + d), r)) { if (d < 15) spring++; else summer++; }
            if (d >= 15) rain += r;
        }
        return (BeeRules.ForagePm(spring, summer, rain, gardens), spring, summer, rain);
    }

    private static int GardensOf(LeisureWorld w, Hive h) => h.HasCell ? Math.Min(BeeRules.MaxGardens, w.PiecesNear(h.X, h.Y, h.Z, "bee_garden", BeeRules.GardenReachCells)) : 0;

    // ------------------------------------------------------------------ the days

    /// <summary>One day of the bees' year (hour 0): the lost skeps, then whatever the calendar turns on.</summary>
    public static void OnDay(LeisureWorld w, BeeBook book, int day)
    {
        int doy = Doy(day), year = day / TimeConst.DaysPerYear;
        ReapLost(w, book, day);
        if (doy == BeeRules.RecruitDay) Recruit(w, book, year, day);
        else if (doy == BeeRules.SwarmDay) Swarming(w, book, year, day);
        else if (doy == BeeRules.CatchDay) NeighboursCatch(w, book, year, day);
        else if (doy == BeeRules.SwarmEndDay) EndSwarms(book, day);
        else if (doy == BeeRules.HarvestDay) Harvest(w, book, year, day);
        else if (doy == BeeRules.SaleDay) Sell(w, book, year, day);
        else if (doy == BeeRules.CandleDay) Chapel(w, book, day);
        else if (doy == BeeRules.WinterDay) Winter(w, book, year, day);
    }

    /// <summary>A hive whose skep no longer stands (burnt, pulled down, fallen) is lost with it.</summary>
    public static int ReapLost(LeisureWorld w, BeeBook book, int day)
    {
        int n = 0;
        foreach (var h in book.Hives.Values)
            if (h.State == HiveState.Active && h.HasCell && w.PieceAt(h.X, h.Y, h.Z) != "skep") { h.State = HiveState.Dead; h.DiedYear = day / TimeConst.DaysPerYear; n++; }
        return n;
    }

    // ------------------------------------------------------------------ keepers and swarms

    /// <summary>Day 3: each settlement of 60 or more people holds one keeper to every 200 (at most 3); one short may take up bees (stream 0x8E1, key the year and the settlement). The keeper is a household's adult of 18 to 64 who is not the hero; he starts with 2 to 4 skeps and a skill of 15 to 35.</summary>
    public static void Recruit(LeisureWorld w, BeeBook book, int year, int day)
    {
        if (book.RecruitedYear >= year) return;
        book.RecruitedYear = year;
        for (int s = 0; s < w.SettlementCount; s++)
        {
            int pop = w.PopulationOf(s); if (pop < 60) continue;
            int want = Math.Min(3, 1 + pop / 200), have = book.Keepers.Values.Count(k => k.Place == s);
            if (have >= want) continue;
            if (DetRng.Range(w.Seed, year, (ulong)s, RngStreams.BeeKeeping, 0, 0, 1000) >= 400) continue;
            var cands = new List<EntityId>();
            foreach (var p in w.Adults(s)) { if (p == w.HeroId || book.Keepers.ContainsKey(p.Value)) continue; int a = w.AgeOf(p, day); if (a >= 18 && a <= 64) cands.Add(p); }
            if (cands.Count == 0) continue;
            var who = cands[DetRng.Range(w.Seed, year, (ulong)s, RngStreams.BeeKeeping, 1, 0, cands.Count)];
            book.Keepers[who.Value] = new Keeper { Person = who.Value, Place = s, SinceYear = year };
            int skill = DetRng.Range(w.Seed, year, who.Value, RngStreams.BeeKeeping, 2, 15, 36);
            w.Skills.Set(who, Skill.Beekeeping, (long)skill * CraftMath.MicroPerLevel);
            int hives = DetRng.Range(w.Seed, year, who.Value, RngStreams.BeeKeeping, 3, 2, 5);
            for (int k = 0; k < hives; k++)
                AddHive(book, who.Value, s, year, DetRng.Range(w.Seed, year, who.Value, RngStreams.BeeKeeping, (uint)(4 + k), 500, 801), HiveOrigin.Seeded);
        }
    }

    public static Hive AddHive(BeeBook book, ulong keeper, int place, int year, int strengthPm, HiveOrigin origin, (int X, int Y, int Z)? cell = null)
    {
        var h = new Hive { Id = book.NextHive++, Keeper = keeper, Place = place, StrengthPm = strengthPm, BornYear = year, Origin = origin };
        if (cell is { } c) { h.HasCell = true; h.X = c.X; h.Y = c.Y; h.Z = c.Z; }
        book.Hives[h.Id] = h;
        return h;
    }

    /// <summary>Day 12: each live colony at 800 pm or more may cast a swarm (400 in 1,000, stream 0x8E0, key the year and the hive); the colony loses 350 pm of strength and the swarm hangs in a tree for five days.</summary>
    public static void Swarming(LeisureWorld w, BeeBook book, int year, int day)
    {
        foreach (var h in book.Hives.Values.ToList())
        {
            if (h.State != HiveState.Active || h.StrengthPm < BeeRules.SwarmStrengthPm) continue;
            if (DetRng.Range(w.Seed, year, (ulong)h.Id, RngStreams.BeeWinter, 1, 0, 1000) >= BeeRules.SwarmChancePm) continue;
            h.StrengthPm -= BeeRules.SwarmTakesPm;
            var s = new Swarm { Id = book.NextSwarm++, Place = h.Place, FromHive = h.Id, Day = day, LastDay = day + (BeeRules.SwarmEndDay - BeeRules.SwarmDay), StrengthPm = BeeRules.NewSwarmPm };
            book.Swarms[s.Id] = s;
        }
    }

    /// <summary>Day 13: the keepers of a place go out to the swarms hanging in it, in id order; each tries once (the skill chance, stream 0x8E0); the first to succeed takes the swarm into a new skep.</summary>
    public static void NeighboursCatch(LeisureWorld w, BeeBook book, int year, int day)
    {
        foreach (var s in book.Swarms.Values.Where(x => x.State == 0).ToList())
        {
            foreach (var k in book.Keepers.Values.Where(k => k.Place == s.Place))
            {
                int skill = w.Level(new EntityId(k.Person), Skill.Beekeeping);
                if (DetRng.Range(w.Seed, year, (ulong)s.Id, RngStreams.BeeWinter, 100 + (uint)(k.Person & 0xFFFF), 0, 1000) >= BeeRules.CatchBasePm + BeeRules.CatchPerSkillPm * skill) continue;
                Take(w, book, s, new EntityId(k.Person), null, HiveOrigin.Caught, year, day);
                break;
            }
        }
    }

    /// <summary>Day 17: a swarm nobody caught flies off to the woods and is lost.</summary>
    public static void EndSwarms(BeeBook book, int day) { foreach (var s in book.Swarms.Values) if (s.State == 0 && day >= s.LastDay) s.State = 2; }

    private static Hive Take(LeisureWorld w, BeeBook book, Swarm s, EntityId keeper, (int, int, int)? cell, HiveOrigin how, int year, int day)
    {
        s.State = 1;
        var h = AddHive(book, keeper.Value, s.Place, year, s.StrengthPm, how, cell);
        w.Use(keeper, Skill.Beekeeping, 40, (int)Sec(day));
        w.Note(Sec(day, 9), "swarm_taken", "ch_p8_swarm_taken", "ch_note_bees_swarm", CauseKind.Weather, [keeper], new Dictionary<string, string> { ["hive"] = N(h.Id), ["settlement"] = w.PlaceName(s.Place), ["hero"] = keeper == w.HeroId ? "1" : "0" },
            [ChronParam.Person("person", keeper), ChronParam.Place("place", w.PlaceId(s.Place))]);
        return h;
    }

    /// <summary>
    /// The hero (or anyone) catches a swarm hanging in his settlement into a skep that stands at a cell (<c>PieceAt</c> says skep, no live hive in it): the skill chance of <see cref="BeeRules.CatchBasePm"/> +
    /// <see cref="BeeRules.CatchPerSkillPm"/> x skill, drawn on stream 0x8E0 keyed on the year, the swarm and the day. A try uses the skill. Returns the new hive, or null when he could not or failed.
    /// </summary>
    public static Hive? CatchSwarm(LeisureWorld w, BeeBook book, int swarmId, EntityId who, (int X, int Y, int Z) cell, int day)
    {
        if (!book.Swarms.TryGetValue(swarmId, out var s) || s.State != 0 || day > s.LastDay) return null;
        if (w.PieceAt(cell.X, cell.Y, cell.Z) != "skep" || book.Live.Any(h => h.HasCell && h.X == cell.X && h.Y == cell.Y && h.Z == cell.Z)) return null;
        int year = day / TimeConst.DaysPerYear, skill = w.Level(who, Skill.Beekeeping);
        w.Use(who, Skill.Beekeeping, 40, (int)Sec(day));
        if (DetRng.Range(w.Seed, year, (ulong)s.Id, RngStreams.BeeWinter, 1000 + (uint)(day & 0xFFFF), 0, 1000) >= BeeRules.CatchBasePm + BeeRules.CatchPerSkillPm * skill) return null;
        return Take(w, book, s, who, cell, HiveOrigin.Caught, year, day);
    }

    /// <summary>The price of a swarm: eight kilograms of honey at the base price.</summary>
    public static long SwarmPriceMites(LeisureWorld w) => w.GoodId("honey") is { } g ? (long)Math.Round(w.Goods.Def(g).BasePriceMitesPerKg * BeeRules.SwarmValueKg, MidpointRounding.AwayFromZero) : 300;

    /// <summary>
    /// A buyer buys a swarm from a keeper who has two or more live colonies and one of 700 pm or more: the price moves from the buyer's purse to the keeper's (a transfer), the keeper's strongest colony loses 300 pm and the
    /// new colony starts in a skep at the cell. False when he cannot pay, the keeper has none to spare or the cell is not a free skep.
    /// </summary>
    public static bool BuySwarm(LeisureWorld w, BeeBook book, EntityId buyer, ulong seller, (int X, int Y, int Z) cell, int day)
    {
        if (w.PieceAt(cell.X, cell.Y, cell.Z) != "skep" || book.Live.Any(h => h.HasCell && h.X == cell.X && h.Y == cell.Y && h.Z == cell.Z)) return false;
        var hives = book.LiveOf(seller).ToList();
        var from = hives.Where(h => h.StrengthPm >= 700).OrderByDescending(h => h.StrengthPm).ThenBy(h => h.Id).FirstOrDefault();
        if (hives.Count < 2 || from == null || w.PurseOf(buyer) is not { } from_ || w.PurseOf(new EntityId(seller)) is not { } to) return false;
        long price = SwarmPriceMites(w);
        if (w.Ledger.Balance(from_).Mites < price || !w.Ledger.Transfer(from_, to, new Coin(price), TransferReason.Trade)) return false;
        from.StrengthPm -= 300;
        AddHive(book, buyer.Value, from.Place, day / TimeConst.DaysPerYear, BeeRules.NewSwarmPm, HiveOrigin.Bought, cell);
        w.Use(buyer, Skill.Beekeeping, 30, (int)Sec(day));
        return true;
    }

    // ------------------------------------------------------------------ the harvest

    /// <summary>
    /// Day 31, the harvest: each live colony gathers its year (<see cref="BeeRules.YieldG"/>) and what stands above the winter need is taken, with its wax; a year too poor for that takes nothing. The honey and wax come
    /// into the keeper's store (<see cref="CreateReason.Harvest"/>); the year is told to the chronicle once, with the weather as its cause.
    /// </summary>
    public static HoneyYear Harvest(LeisureWorld w, BeeBook book, int year, int day)
    {
        if (book.YearOf(year) is { } done) return done;
        var rec = new HoneyYear { Year = year };
        var honey = w.GoodId("honey"); var wax = w.GoodId("beeswax");
        var (forageNoGarden, springFly, summerFly, summerRain) = Forage(w, day, 0); int forageSum = 0, counted = 0;
        var perKeeper = new SortedDictionary<ulong, (long Honey, long Wax)>();
        foreach (var h in book.Hives.Values)
        {
            if (h.State != HiveState.Active || h.HarvestYear >= year) continue;
            int forage = BeeRules.ForagePm(springFly, summerFly, summerRain, GardensOf(w, h)); forageSum += forage; counted++;
            var keeper = new EntityId(h.Keeper);
            long yield = BeeRules.YieldG(forage, h.StrengthPm, w.Level(keeper, Skill.Beekeeping));
            h.StoresG += yield; h.HarvestYear = year; rec.Hives++;
            long take = Math.Max(0, h.StoresG - BeeRules.WinterNeedG);
            if (take > 0)
            {
                h.StoresG -= take;
                long waxG = take * BeeRules.WaxPm / 1000;
                perKeeper[h.Keeper] = perKeeper.TryGetValue(h.Keeper, out var t) ? (t.Honey + take, t.Wax + waxG) : (take, waxG);
            }
            w.Use(keeper, Skill.Beekeeping, 40, (int)Sec(day));
        }
        foreach (var (k, (hg, wg)) in perKeeper)
        {
            var store = w.StoreOf(new EntityId(k)); if (store == null) continue;
            if (honey is { } hid) rec.HoneyG += store.CreateUpTo(hid, hg, CreateReason.Harvest);
            if (wax is { } wid) rec.WaxG += store.CreateUpTo(wid, wg, CreateReason.Harvest);
        }
        rec.ForagePm = counted > 0 ? forageSum / counted : forageNoGarden;
        book.Years.Add(rec);
        if (counted > 0)
        {
            string tier = rec.ForagePm < 700 ? "poor" : rec.ForagePm > 1200 ? "good" : "fair";
            w.Note(Sec(day, 10), "honey_year", "ch_p8_honey_year", "ch_note_bees_" + tier, CauseKind.Weather, [],
                new Dictionary<string, string> { ["year"] = N(year), ["kg"] = N(rec.HoneyG / 1000), ["forage"] = N(rec.ForagePm), ["tier"] = tier, ["hives"] = N(rec.Hives) },
                [ChronParam.Count("kg", rec.HoneyG / 1000), ChronParam.Count("hives", rec.Hives), ChronParam.TextKey("year_kind", "bees_year_" + tier)]);
        }
        return rec;
    }

    // ------------------------------------------------------------------ the sales

    /// <summary>
    /// Day 32, the sales of the keepers of the book (not the hero's: he sells his own): a household buys up to 400 g of honey at the door at the year's price when it holds 600 mites or more (a transfer of coin, a move of
    /// goods), until the keeper's household is down to 1,500 g; a chandler of the place buys the wax with half its cash at the base price, and dips what it holds into candles.
    /// </summary>
    public static void Sell(LeisureWorld w, BeeBook book, int year, int day)
    {
        var honey = w.GoodId("honey"); var wax = w.GoodId("beeswax"); var candles = w.GoodId("wax_candles");
        int forage = book.YearOf(year)?.ForagePm ?? 1000;
        foreach (var k in book.Keepers.Values)
        {
            var kid = new EntityId(k.Person); var store = w.StoreOf(kid); var purse = w.PurseOf(kid);
            if (store == null || purse is not { } kp) continue;
            if (honey is { } hid)
            {
                long per = BeeRules.DoorPriceMitesPerKg((long)Math.Round(w.Goods.Def(hid).BasePriceMitesPerKg, MidpointRounding.AwayFromZero), forage);
                var seen = new HashSet<int> { kp.Index };
                foreach (var b in w.Adults(k.Place))
                {
                    if (store.Qty(hid) <= BeeRules.KeeperKeepG) break;
                    if (b == w.HeroId || w.PurseOf(b) is not { } bp || !seen.Add(bp.Index) || w.StoreOf(b) is not { } bs) continue;
                    long g = Math.Min(BeeRules.DoorBuyG, store.Qty(hid) - BeeRules.KeeperKeepG), cost = (g * per + 500) / 1000;
                    if (g <= 0 || cost <= 0 || w.Ledger.Balance(bp).Mites < Math.Max(BeeRules.DoorBuyerMinMites, cost)) continue;
                    if (!w.Ledger.Transfer(bp, kp, new Coin(cost), TransferReason.Trade)) continue;
                    if (!Store.Move(store, bs, hid, g)) w.Ledger.Transfer(kp, bp, new Coin(cost), TransferReason.Trade);
                }
            }
            if (wax is { } wid)
                foreach (var shop in w.Chandlers(k.Place))
                {
                    long have = store.Qty(wid); if (have <= 0) break;
                    long perKg = (long)Math.Round(w.Goods.Def(wid).BasePriceMitesPerKg, MidpointRounding.AwayFromZero);
                    long afford = w.Ledger.Balance(shop.Purse).Mites / 2 * 1000 / Math.Max(1, perKg);
                    long g = Math.Min(have, afford), cost = (g * perKg + 500) / 1000;
                    if (g <= 0 || cost <= 0 || !w.Ledger.Transfer(shop.Purse, kp, new Coin(cost), TransferReason.Trade)) continue;
                    if (!Store.Move(store, shop.Store, wid, g)) w.Ledger.Transfer(kp, shop.Purse, new Coin(cost), TransferReason.Trade);
                }
        }
        if (wax is { } wx && candles is { } cd)
        {
            var settled = new HashSet<int>();
            foreach (var k in book.Keepers.Values.OrderBy(x => x.Place))
            {
                if (!settled.Add(k.Place)) continue;
                foreach (var shop in w.Chandlers(k.Place))
                {
                    if (shop.Staff < 1) continue;
                    long batches = Math.Min(4, shop.Store.Qty(wx) / BeeRules.CandleBatchWaxG);
                    for (long b = 0; b < batches; b++)
                        if (shop.Store.Destroy(wx, BeeRules.CandleBatchWaxG, DestroyReason.Consumed)) shop.Store.CreateUpTo(cd, BeeRules.CandleBatchOutG, CreateReason.Crafted);
                }
            }
        }
    }

    /// <summary>Day 46, the winter's first: a chandler holding wax candles sells up to 20 kg of them to the lord's chapel, which pays from its fief's treasury (a transfer) and burns them through the winter.</summary>
    public static void Chapel(LeisureWorld w, BeeBook book, int day)
    {
        if (w.GoodId("wax_candles") is not { } cd) return;
        var settled = new HashSet<int>();
        for (int s = 0; s < w.SettlementCount; s++)
        {
            if (w.FiefTreasury(w.FiefOf(s)) is not { } treasury || !settled.Add(s)) continue;
            long perKg = (long)Math.Round(w.Goods.Def(cd).BasePriceMitesPerKg, MidpointRounding.AwayFromZero);
            foreach (var shop in w.Chandlers(s))
            {
                long g = Math.Min(BeeRules.ChapelCandlesG, shop.Store.Qty(cd)), cost = (g * perKg + 500) / 1000;
                if (g <= 0 || w.Ledger.Balance(treasury).Mites < 4 * cost) continue;
                if (!w.Ledger.Transfer(treasury, shop.Purse, new Coin(cost), TransferReason.Trade)) continue;
                shop.Store.Destroy(cd, g, DestroyReason.Burned);
            }
        }
    }

    // ------------------------------------------------------------------ the winter

    /// <summary>The honey a household eats over a winter as sweetener, at most (grams).</summary>
    public const long HouseholdUseG = 600;

    /// <summary>The winter's sweetening: each household of a place with a keeper eats up to <see cref="HouseholdUseG"/> of the honey in its store (<see cref="DestroyReason.Eaten"/>), so what was bought at the door is used and not hoarded for ever.</summary>
    public static void Larder(LeisureWorld w, BeeBook book)
    {
        if (w.GoodId("honey") is not { } honey) return;
        var seen = new HashSet<Store>(ReferenceEqualityComparer.Instance);
        foreach (int place in book.Keepers.Values.Select(k => k.Place).Distinct().Order())
            foreach (var p in w.Adults(place))
                if (p != w.HeroId && w.StoreOf(p) is { } s && seen.Add(s) && s.Qty(honey) > 0) s.DestroyUpTo(honey, HouseholdUseG, DestroyReason.Eaten);
    }

    /// <summary>
    /// Day 60, the winter check: the cold days of days 46 to 60 (mean at or under -5) and each colony's stores give its chance of seeing the spring (<see cref="BeeRules.WinterSurvivePm"/>), drawn on stream 0x8E0 keyed on the
    /// year and the hive. A survivor eats its winter's stores and gains 200 pm of strength; the rest are lost, and the year's chronicle entry says how many and why.
    /// </summary>
    public static (int Wintered, int Lost) Winter(LeisureWorld w, BeeBook book, int year, int day)
    {
        long start = (long)year * TimeConst.DaysPerYear; int cold = 0;
        for (int d = 45; d < 60; d++) if (w.MeanC(start + d) <= BeeRules.ColdC) cold++;
        int wintered = 0, lost = 0, starved = 0;
        foreach (var h in book.Hives.Values)
        {
            if (h.State != HiveState.Active) continue;
            int p = BeeRules.WinterSurvivePm(cold, h.StoresG);
            if (DetRng.Range(w.Seed, year, (ulong)h.Id, RngStreams.BeeWinter, 2, 0, 1000) < p)
            {
                h.StoresG = Math.Max(0, h.StoresG - BeeRules.WinterNeedG); h.StrengthPm = Math.Min(1000, h.StrengthPm + BeeRules.SpringGainPm); wintered++;
            }
            else { h.State = HiveState.Dead; h.DiedYear = year; lost++; if (h.StoresG < BeeRules.WinterNeedG) starved++; }
        }
        if (book.YearOf(year) is { } y) { y.Wintered = wintered; y.Lost = lost; }
        Larder(w, book);
        if (lost > 0)
        {
            bool hunger = starved * 2 >= lost;
            w.Note(Sec(day, 12), "hive_lost", "ch_p8_hive_lost", hunger ? "ch_note_bees_starved" : "ch_note_bees_cold", hunger ? CauseKind.Famine : CauseKind.Weather, [],
                new Dictionary<string, string> { ["year"] = N(year), ["lost"] = N(lost), ["cold_days"] = N(cold) }, [ChronParam.Count("lost", lost), ChronParam.Count("cold_days", cold)]);
        }
        return (wintered, lost);
    }
}
