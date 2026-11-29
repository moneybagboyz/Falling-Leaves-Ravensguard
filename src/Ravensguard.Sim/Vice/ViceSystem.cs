using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Disease;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Law;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.WorldGen.Region;
using RegionData = Ravensguard.Sim.WorldGen.Region.Region;

namespace Ravensguard.Sim.Vice;

/// <summary>
/// Gambling and the stews on the abstract tick (P8-LV-3, docs/specs/phase8/20-gambling-and-stews.md): at hour 0 of each day (the daily phase) the gaming houses and the baths take their patrons' coin, pay their upkeep, are licensed, taxed
/// or raided, and spread the flux; on a season's first day the lords' houses are licensed, innkeepers open new houses where the law allows and the towns hold cockfights; every hour the fairs' bouts and the pits are
/// bet on and settled. A no-op in a world with no <see cref="ViceBook"/> installed. Nothing here mints or burns: every stake, takings, upkeep, licence, fine and share is a ledger transfer between real purses.
/// </summary>
[AbstractSystem]
public sealed class ViceSystem : AbstractSystem
{
    public ViceSystem() : base("vice", TickPhase.H4DailySlice | TickPhase.H5DailyGlobals, SystemOrder.ViceDaily) { }

    public override void Step(TickContext ctx)
    {
        var book = ctx.World.Get<ViceBook>(); if (book == null) return;
        var ew = ctx.World.Get<EconomyWorld>(); if (ew == null) return;
        ViceEngine.Hour(ctx.World, ew, book, ctx.Hour, ctx.Outbox, ctx.Phase == TickPhase.H5DailyGlobals);
    }
}

/// <summary>The rules of the vice system (see <see cref="ViceSystem"/>); static so a test can run one day of a world.</summary>
public static class ViceEngine
{
    // ---- the gaming house: patrons a day by the town's people, a stake of a thirtieth of the household's coin, the house wins with 525 in 1000 (a 5 percent edge)
    public const int PatronPeople = 30, PatronsMax = 12, StakeMin = 10, StakeMax = 150, StakeDiv = 30, PatronWinsPm = 475, PatronMinCoin = 300;
    // ---- the baths: a patron in 120 people, at most 6 a day, a fee of 40 mites
    public const int BathPeople = 120, BathersMax = 6, BathFee = 40;
    /// <summary>A patron of the baths falls ill with the flux: 6 in 1000 a visit (3 with a physician in the town; <see cref="ViceBook.IllPm"/> may be set by a test); three cases in 30 days close the house by the lord's order.</summary>
    public const int IllPm = 6, IllPhysicianPm = 3, SickToClose = 3, SickWindowDays = 30;
    /// <summary>The share of a day's takings paid to the dealers and attendants (two households of the town), percent.</summary>
    public const int UpkeepPct = 25;
    /// <summary>What an innkeeper's house keeps in its box before the owner is paid the rest at the season's start, and the capital a new house opens with.</summary>
    public const long KeepBox = 3000, OpenCapital = 1500, OwnerMinCoin = 4000;
    /// <summary>The betting duty of a pool (percent, to the town's treasury) and the largest and smallest stake of the townsfolk.</summary>
    public const int DutyPct = 5, NpcStakeMin = 5, NpcStakeMax = 40, NpcBettors = 6;
    /// <summary>A season's chance of an innkeeper opening a house where it is free and where it is licensed (permille), and of a pit in a town (permille).</summary>
    public const int OpenFreePm = 200, OpenLicensedPm = 100, PitPm = 500;
    public const int PitHour = 18;

    public static int SeasonOf(int day) => day / TimeConst.DaysPerSeason;

    /// <summary>The hour's work: in the daily phase (hour 0 only) the day; in the slice phase (every hour, before the day's own at hour 0) the pools and the pits.</summary>
    public static void Hour(SimWorld w, EconomyWorld ew, ViceBook b, long hour, RegionOutbox ob, bool dailyPhase)
    {
        int day = (int)(hour / 24), hod = (int)(hour % 24); var now = GameTime.FromGameHours(hour);
        if (dailyPhase) { if (hod == 0 && b.LastDay != day) { Daily(w, ew, b, day, now, ob); b.LastDay = day; } return; }
        if (b.Pools.Count > 0 || b.Pits.Count > 0 || b.Contracts()?.Tournaments.Count > 0) PoolsHour(w, ew, b, day, hod, now, ob);
    }

    // ================================================================= the day

    private sealed class Ctx
    {
        public required SimWorld W; public required EconomyWorld Ew; public required ViceBook B; public required int Day; public required GameTime Now; public required RegionOutbox Ob;
        public ProductionSystem Prod => Ew.Production; public Ledger Led => W.Economy.Ledger; public RegionData Region => W.Population.Region; public ulong Seed => W.Seed;
        public int Season => SeasonOf(Day);
        private List<int>[]? _hh; private int[]? _guards, _pop;
        public List<int> Households(int s) { Build(); return _hh![s]; }
        public int Pop(int s) { Build(); return _pop![s]; }
        public int Guards(int s) { Build(); return _guards![s]; }
        private void Build()
        {
            if (_hh != null) return;
            int n = Region.Settlements.Count; _hh = new List<int>[n]; _pop = new int[n]; _guards = new int[n];
            for (int i = 0; i < n; i++) _hh[i] = [];
            var hht = W.Households; var pt = W.People;
            for (int h = 0; h < hht.Count; h++) if (hht.MemberCount[h] > 0 && (uint)hht.Settlement[h] < (uint)n) { _hh[hht.Settlement[h]].Add(h); _pop[hht.Settlement[h]] += hht.MemberCount[h]; }
            for (int i = 0; i < pt.Count; i++) if (pt.Status[i] == PersonStatus.Alive && pt.Occupation[i] == Occupation.Guard && (uint)pt.HomeSettlement[i] < (uint)n) _guards[pt.HomeSettlement[i]]++;
        }
        public PurseId? Treasury(int s)
        {
            int f = Region.Settlements[s].FiefIndex;
            return f >= 0 && f < Region.Fiefs.Count && Led.TryFind(PurseKind.Treasury, Region.Fiefs[f].Id, out var t) ? t : null;
        }
    }

    private static void Daily(SimWorld w, EconomyWorld ew, ViceBook b, int day, GameTime now, RegionOutbox ob)
    {
        var c = new Ctx { W = w, Ew = ew, B = b, Day = day, Now = now, Ob = ob };
        var prod = ew.Production;
        // every house of a vice kind gets its row (a hero's, or an innkeeper's opened by Found)
        foreach (var bz in prod.Businesses)
        {
            if (bz.State != BusinessState.Open || ViceLaw.KindOf(prod.KindOf(bz).Vice) is not { } k || b.Houses.ContainsKey(bz.Id.Value)) continue;
            b.Houses[bz.Id.Value] = new HouseRow { Business = bz.Id.Value, Kind = k, Settlement = bz.Settlement, OpenedDay = day, Hero = b.HeroOwns(bz.Id.Value) };
        }
        bool seasonStart = day % TimeConst.DaysPerSeason == 0 && day > 0;
        foreach (var row in b.Houses.Values.ToList())
        {
            if (prod.ById(new EntityId(row.Business)) is not { State: BusinessState.Open } bz) continue;
            DayOfHouse(c, row, bz, seasonStart);
        }
        if (seasonStart && b.Npc) { OpenHouses(c); HoldPits(c); }
        if (b.Pools.Count > 0) foreach (int id in b.Pools.Where(p => p.Value.Settled && p.Value.OpenedDay < day - 10).Select(p => p.Key).ToList()) b.Pools.Remove(id);
    }

    private static void DayOfHouse(Ctx c, HouseRow row, Business bz, bool seasonStart)
    {
        var b = c.B; var led = c.Led; int s = row.Settlement; int season = c.Season;
        var stance = ViceLaw.StanceAt(b, c.Seed, c.Region, s, row.Kind);
        // the licence: paid from the house's box at the season's start (or by the hero's own command)
        if (stance == ViceStance.Licensed && row.LicenceSeason != season && (seasonStart || row.LicenceSeason < 0 && !row.Hero)) PayLicence(c, row, bz);
        // takings
        long before = led.Balance(bz.Purse).Mites;
        if (row.Kind == ViceKind.Gaming) Gamble(c, row, bz); else Bathe(c, row, bz);
        long gain = led.Balance(bz.Purse).Mites - before;
        row.TakingsSeason += gain; row.TakingsTotal += gain;
        if (gain > 0) Upkeep(c, row, bz, gain * UpkeepPct / 100);
        if (bz.State != BusinessState.Open) return;                                         // the flux closed it
        // raids
        if (!ViceLaw.Legal(stance, row, season)) Raid(c, row, bz, stance);
        if (bz.State != BusinessState.Open) return;
        // the owner is paid what the box holds above its keep, at the season's start (the hero takes his own)
        if (seasonStart)
        {
            row.TakingsSeason = 0;
            long extra = led.Balance(bz.Purse).Mites - KeepBox;
            if (!row.Hero && extra > 0 && bz.OwnerHousehold >= 0 && led.Transfer(bz.Purse, c.W.Economy.HouseholdPurse[bz.OwnerHousehold], new Coin(extra), TransferReason.Dividend)) { bz.Dividends += extra; }
        }
    }

    /// <summary>Pays the season's licence from the box to the fief's treasury (true when paid).</summary>
    public static bool PayLicence(SimWorld w, EconomyWorld ew, ViceBook b, HouseRow row, int day)
    {
        var c = new Ctx { W = w, Ew = ew, B = b, Day = day, Now = new GameTime(day * 86_400L), Ob = new RegionOutbox(w.Ids) };
        return ew.Production.ById(new EntityId(row.Business)) is { } bz && PayLicence(c, row, bz);
    }

    private static bool PayLicence(Ctx c, HouseRow row, Business bz)
    {
        long fee = ViceLaw.LicenceOf(row.Kind);
        if (c.Treasury(row.Settlement) is not { } t || c.Led.Balance(bz.Purse).Mites < fee || !c.Led.Transfer(bz.Purse, t, new Coin(fee), TransferReason.Fee)) return false;
        row.LicenceSeason = c.Season; c.B.LicenceTotal += fee;
        return true;
    }

    private static int Draw(Ctx c, ulong key, uint stream, uint draw, int max) => DetRng.Range(c.Seed, c.Day, key, stream, draw, 0, max);

    private static void Gamble(Ctx c, HouseRow row, Business bz)
    {
        var hh = c.Households(row.Settlement); if (hh.Count == 0) return;
        int n = Math.Clamp(c.Pop(row.Settlement) / PatronPeople, 1, PatronsMax); var led = c.Led; var econ = c.W.Economy;
        for (int k = 0; k < n; k++)
        {
            int h = hh[Draw(c, bz.Id.Value, RngStreams.GameRoll, (uint)(8 + 2 * k), hh.Count)]; if (h == bz.OwnerHousehold) continue;
            long coin = led.Balance(econ.HouseholdPurse[h]).Mites; if (coin < PatronMinCoin) continue;
            long stake = Math.Clamp(coin / StakeDiv, StakeMin, StakeMax);
            bool patronWins = Draw(c, bz.Id.Value, RngStreams.GameRoll, (uint)(9 + 2 * k), 1000) < PatronWinsPm;
            if (patronWins) { long pay = Math.Min(stake, led.Balance(bz.Purse).Mites); if (pay > 0) led.Transfer(bz.Purse, econ.HouseholdPurse[h], new Coin(pay), TransferReason.Wager); }
            else led.Transfer(econ.HouseholdPurse[h], bz.Purse, new Coin(stake), TransferReason.Wager);
        }
    }

    private static void Bathe(Ctx c, HouseRow row, Business bz)
    {
        var hh = c.Households(row.Settlement); if (hh.Count == 0) return;
        int n = Math.Clamp(c.Pop(row.Settlement) / BathPeople, 0, BathersMax); var led = c.Led; var econ = c.W.Economy; var pt = c.W.People;
        var disease = c.W.Get<DiseaseBook>(); bool physician = disease != null && DiseaseEngine.PhysicianIn(c.W, row.Settlement) != null;
        for (int k = 0; k < n; k++)
        {
            int h = hh[Draw(c, bz.Id.Value, RngStreams.StewsIllness, (uint)(8 + 2 * k), hh.Count)];
            if (led.Balance(econ.HouseholdPurse[h]).Mites < PatronMinCoin) continue;
            int man = -1; foreach (int m in c.W.Households.Members(h)) if (pt.Status[m] == PersonStatus.Alive && pt.Sex[m] == Sex.Male && pt.AgeYears(m, c.Day) is >= 16 and < 60) { man = m; break; }
            if (man < 0 || !led.Transfer(econ.HouseholdPurse[h], bz.Purse, new Coin(BathFee), TransferReason.Wager)) continue;
            if (disease == null || Draw(c, bz.Id.Value, RngStreams.StewsIllness, (uint)(9 + 2 * k), 1000) >= (physician ? c.B.IllPhysicianPm : c.B.IllPm)) continue;
            var ill = DiseaseEngine.Begin(c.W, disease, pt.IdOf(man).Value, man, IllnessKind.Flux, "ch_note_ill_stews", c.Day, c.Now, c.Ob);
            if (ill == null) continue;
            if (row.SickSince < 0 || c.Day - row.SickSince > SickWindowDays) { row.SickSince = c.Day; row.Sick = 0; }
            if (++row.Sick >= SickToClose && bz.State == BusinessState.Open) CloseSick(c, row, bz, ill);
        }
    }

    private static void CloseSick(Ctx c, HouseRow row, Business bz, Illness first)
    {
        c.Prod.Close(bz);
        var place = c.Region.Settlements[row.Settlement].Id;
        var cause = first.Entry != 0 ? Why.After(CauseKind.Illness, new EntityId(first.Entry), "ch_why_stews_sickness", ChronParam.Place("place", place)) : Why.Of(CauseKind.Illness, "ch_why_stews_sickness", ChronParam.Place("place", place));
        c.Ob.Chronicle(c.Now, "stews_sickness", "ch_p8_stews_sickness", [ChronParam.Place("place", place), ChronParam.Count("cases", row.Sick)], [place, bz.Id], [cause], ("settlement", c.Region.Settlements[row.Settlement].Name));
        c.Ob.Count("stews_closed_sick");
    }

    /// <summary>A quarter of the day's takings goes to the dealers and attendants: up to two households of the town, drawn (Wage).</summary>
    private static void Upkeep(Ctx c, HouseRow row, Business bz, long pay)
    {
        var hh = c.Households(row.Settlement); if (hh.Count == 0 || pay < 2) return;
        var econ = c.W.Economy; long half = pay / 2;
        for (int k = 0; k < 2; k++)
        {
            int h = hh[Draw(c, bz.Id.Value, RngStreams.GameRoll, (uint)(100 + k), hh.Count)]; if (h == bz.OwnerHousehold) continue;
            c.Led.Transfer(bz.Purse, econ.HouseholdPurse[h], new Coin(half), TransferReason.Wage);
        }
    }

    // ================================================================= raids

    private static void Raid(Ctx c, HouseRow row, Business bz, ViceStance stance)
    {
        int s = row.Settlement; int g = c.Guards(s);
        int pm = Math.Min(150, 10 + 10 * g);
        if (Draw(c, bz.Id.Value, RngStreams.ViceRaid, 0, 1000) >= pm) return;
        long fine = Math.Min(ViceLaw.RaidFine, c.Led.Balance(bz.Purse).Mites);
        if (fine > 0 && c.Treasury(s) is { } t) c.Led.Transfer(bz.Purse, t, new Coin(fine), TransferReason.Fine); else fine = 0;
        row.Raids++;
        bool close = row.Raids >= ViceLaw.RaidsToClose;
        var place = c.Region.Settlements[s].Id; var pt = c.W.People;
        EntityId owner = bz.Owner >= 0 ? pt.IdOf(bz.Owner) : EntityId.None;
        string type = row.Kind == ViceKind.Gaming ? "den_raided" : "stews_raided";
        var cause = Why.Of(CauseKind.Law, stance == ViceStance.Banned ? "ch_why_vice_banned" : "ch_why_vice_unlicensed", ChronParam.Place("place", place));
        var ps = new List<ChronParam> { ChronParam.Place("place", place), ChronParam.Mites("fine", fine) };
        var subj = new List<EntityId> { place, bz.Id };
        if (owner != EntityId.None) { ps.Insert(0, ChronParam.Person("person", owner)); subj.Insert(0, owner); }
        var data = new (string, string)[] { ("settlement", c.Region.Settlements[s].Name), ("closed", close ? "1" : "0"), ("fine", fine.ToString()) };
        if (row.Kind == ViceKind.Gaming) c.Ob.Chronicle(c.Now, "den_raided", "ch_p8_den_raided", ps, subj, [cause], data);
        else c.Ob.Chronicle(c.Now, "stews_raided", "ch_p8_stews_raided", ps, subj, [cause], data);
        c.Ob.Count(type);
        // the crime of keeping the house, with a guard to swear to it, goes through the law's own machinery (report, arrest, trial)
        if (owner != EntityId.None && c.B.LawFactory() is { } law && c.B.Crimes() is { } crimes && FirstGuard(c, s) is { } guard)
            CrimeSystem.Commit(law, crimes, new ActSpec(ViceLaw.CrimeOf(row.Kind), owner, EntityId.None, s, c.Day * 86_400L + 10 * 3600, fine, 0, "ch_note_crime_greed"), [new WitnessRow(guard.Value, WitnessRow.KnewIt)], ActorLook.None);
        if (close) c.Prod.Close(bz);
    }

    private static EntityId? FirstGuard(Ctx c, int s)
    {
        var pt = c.W.People;
        for (int i = 0; i < pt.Count; i++) if (pt.Status[i] == PersonStatus.Alive && pt.Occupation[i] == Occupation.Guard && pt.HomeSettlement[i] == s) return pt.IdOf(i);
        return null;
    }

    // ================================================================= the season

    /// <summary>Innkeepers open houses where the law allows: per town and vice, no house open there, a draw (stream 0x8D7), the owner an innkeeper of the town with the coin; half as likely where a licence is wanted.</summary>
    private static void OpenHouses(Ctx c)
    {
        var prod = c.Prod; var pt = c.W.People; var econ = c.W.Economy;
        for (int s = 0; s < c.Region.Settlements.Count; s++)
        {
            if (c.Region.Settlements[s].Class != SettlementClass.Town) continue;
            foreach (var kind in new[] { ViceKind.Gaming, ViceKind.Stews })
            {
                var stance = ViceLaw.StanceAt(c.B, c.Seed, c.Region, s, kind); if (stance == ViceStance.Banned) continue;
                if (c.B.Houses.Values.Any(r => r.Settlement == s && r.Kind == kind && prod.ById(new EntityId(r.Business)) is { State: BusinessState.Open })) continue;
                int pm = stance == ViceStance.Free ? OpenFreePm : OpenLicensedPm;
                if (DetRng.Range(c.Seed, c.Season, (ulong)s * 2UL + (ulong)kind, RngStreams.ViceOpening, 0, 0, 1000) >= pm) continue;
                var def = prod.Content.Kinds.FirstOrDefault(k => k.Vice == ViceLaw.Id(kind)); if (def == null) continue;
                int owner = -1;
                for (int i = 0; i < pt.Count && owner < 0; i++)
                    if (pt.Status[i] == PersonStatus.Alive && pt.Occupation[i] == Occupation.Innkeeper && pt.HomeSettlement[i] == s && pt.AgeYears(i, c.Day) >= 18 && pt.Household[i] >= 0
                        && c.Led.Balance(econ.HouseholdPurse[pt.Household[i]]).Mites >= OwnerMinCoin) owner = i;
                if (owner < 0) continue;
                var bz = prod.NewBusiness(def, s, -1, owner); bz.OwnerWorks = false;
                c.Led.Transfer(econ.HouseholdPurse[bz.OwnerHousehold], bz.Purse, new Coin(OpenCapital), TransferReason.Gift);
                bz.Capital = OpenCapital; bz.CashStart = OpenCapital;
                var row = new HouseRow { Business = bz.Id.Value, Kind = kind, Settlement = s, OpenedDay = c.Day };
                c.B.Houses[bz.Id.Value] = row;
                if (stance == ViceStance.Licensed) PayLicence(c, row, bz);
                var place = c.Region.Settlements[s].Id; var who = pt.IdOf(owner); string type = kind == ViceKind.Gaming ? "den_opened" : "stews_opened";
                var why = Why.Of(CauseKind.Trade, stance == ViceStance.Free ? "ch_why_vice_free" : "ch_why_vice_licensed", ChronParam.Place("place", place));
                var ps = new[] { ChronParam.Person("person", who), ChronParam.Place("place", place) }; var subj = new[] { who, place, bz.Id };
                if (kind == ViceKind.Gaming) c.Ob.Chronicle(c.Now, "den_opened", "ch_p8_den_opened", ps, subj, [why], ("settlement", c.Region.Settlements[s].Name));
                else c.Ob.Chronicle(c.Now, "stews_opened", "ch_p8_stews_opened", ps, subj, [why], ("settlement", c.Region.Settlements[s].Name));
                c.Ob.Count(type);
            }
        }
    }

    /// <summary>A pit in a town where gaming is not banned, drawn each season (stream 0x8D6): two birds of 40 to 99, and the pool the town bets in.</summary>
    private static void HoldPits(Ctx c)
    {
        for (int s = 0; s < c.Region.Settlements.Count; s++)
        {
            if (c.Region.Settlements[s].Class != SettlementClass.Town || ViceLaw.StanceAt(c.B, c.Seed, c.Region, s, ViceKind.Gaming) == ViceStance.Banned) continue;
            if (DetRng.Range(c.Seed, c.Season, (ulong)s, RngStreams.Cockfight, 0, 0, 1000) >= PitPm) continue;
            var pit = new Pit { Id = c.B.NextPit++, Settlement = s, Day = c.Day, StrengthA = DetRng.Range(c.Seed, c.Season, (ulong)s, RngStreams.Cockfight, 1, 40, 100), StrengthB = DetRng.Range(c.Seed, c.Season, (ulong)s, RngStreams.Cockfight, 2, 40, 100) };
            c.B.Pits[pit.Id] = pit;
            pit.PoolId = MakePool(c, PoolKind.Pit, pit.Id, 0, 0, s, (ulong)pit.Id * 2, (ulong)pit.Id * 2 + 1, pit.StrengthA, pit.StrengthB).Id;
        }
    }

    // ================================================================= pools

    private static void PoolsHour(SimWorld w, EconomyWorld ew, ViceBook b, int day, int hod, GameTime now, RegionOutbox ob)
    {
        var c = new Ctx { W = w, Ew = ew, B = b, Day = day, Now = now, Ob = ob };
        var cb = b.Contracts();
        // the day's fair: every undecided bout of a drawn bracket becomes a pool the townsfolk bet in (the bracket is drawn at 8)
        if (cb != null && hod >= 9)
            foreach (var t in cb.Tournaments.Values)
            {
                if (!t.Drawn || t.Cancelled || t.Paid || t.FairDay != day) continue;
                foreach (var bout in t.Bouts)
                {
                    if (bout.Winner != 0 || bout.A == 0 || bout.B == 0 || FindPool(b, PoolKind.Bout, t.Id, bout.Round, bout.Slot) != null) continue;
                    MakePool(c, PoolKind.Bout, t.Id, bout.Round, bout.Slot, t.Settlement, bout.A, bout.B, Math.Max(1, b.RatingOf(bout.A)), Math.Max(1, b.RatingOf(bout.B)));
                }
            }
        // the pits are fought at hour 18
        if (hod == PitHour)
            foreach (var pit in b.Pits.Values)
                if (!pit.Done && pit.Day == day)
                {
                    pit.Done = true;
                    pit.Winner = DetRng.Range(w.Seed, pit.Day, (ulong)pit.Id, RngStreams.Cockfight, 3, 0, pit.StrengthA + pit.StrengthB) < pit.StrengthA ? 0 : 1;
                }
        // settle what is decided
        foreach (var p in b.Pools.Values.ToList())
        {
            if (p.Settled) continue;
            int side = -2;                                                                    // -2 still open, -1 called off, 0 or 1 the winning side
            switch (p.Kind)
            {
                case PoolKind.Bout:
                {
                    var t = cb?.Tournaments.GetValueOrDefault(p.Ref);
                    if (t == null || t.Cancelled) { side = -1; break; }
                    int i = t.Bouts.FindIndex(x => x.Round == p.Round && x.Slot == p.Slot);
                    if (i >= 0 && t.Bouts[i].Winner != 0) side = t.Bouts[i].Winner == p.SideA ? 0 : t.Bouts[i].Winner == p.SideB ? 1 : -1;
                    else if (day > t.FairDay) side = -1;                                      // the fair is over and the bout never fought
                    break;
                }
                case PoolKind.Pit: if (b.Pits.TryGetValue(p.Ref, out var pit) && pit.Done) side = pit.Winner; break;
                case PoolKind.Contest: if (day > p.OpenedDay + ContestBets.StaleDays) side = -1; break;   // the contest's own hooks settle it (ContestBets); a pool they never reached is given back
            }
            if (side != -2) Settle(c, p, side);
        }
    }

    public static Pool? FindPool(ViceBook b, PoolKind kind, int r, int round, int slot)
    {
        foreach (var p in b.Pools.Values) if (p.Kind == kind && p.Ref == r && p.Round == round && p.Slot == slot) return p;
        return null;
    }

    /// <summary>Opens a pool with its own purse and the townsfolk's stakes (stream 0x8D3, key the pool): up to six households of the town, each a fortieth of its coin, on the side the ratings favour.</summary>
    private static Pool MakePool(Ctx c, PoolKind kind, int r, int round, int slot, int settlement, ulong a, ulong bSide, int ra, int rb)
    {
        var b = c.B; int id = b.NextPool++;
        var purse = c.Led.Open(PurseKind.Chest, PoolOwner(id));
        var p = new Pool { Id = id, Kind = kind, Ref = r, Round = round, Slot = slot, Settlement = settlement, SideA = a, SideB = bSide, RatingA = Math.Max(1, ra), RatingB = Math.Max(1, rb), PurseIndex = purse.Index, OpenedDay = c.Day };
        b.Pools[id] = p;
        var hh = (uint)settlement < (uint)c.Region.Settlements.Count ? c.Households(settlement) : [];
        var econ = c.W.Economy; var hht = c.W.Households;
        for (int k = 0; k < NpcBettors && hh.Count > 0; k++)
        {
            int h = hh[DetRng.Range(c.Seed, id, 0, RngStreams.PoolStakes, (uint)(2 * k), 0, hh.Count)];
            long coin = c.Led.Balance(econ.HouseholdPurse[h]).Mites; if (coin < PatronMinCoin) continue;
            long stake = Math.Clamp(coin / 40, NpcStakeMin, NpcStakeMax);
            byte side = (byte)(DetRng.Range(c.Seed, id, 0, RngStreams.PoolStakes, (uint)(2 * k + 1), 0, p.RatingA + p.RatingB) < p.RatingA ? 0 : 1);
            if (c.Led.Transfer(econ.HouseholdPurse[h], purse, new Coin(stake), TransferReason.Wager)) p.Stakes.Add(new Stake((byte)PurseKind.Household, hht.IdOf(h).Value, side, stake));
        }
        return p;
    }

    /// <summary>A contest's pool is opened when the fair announces it: its own purse and no stakes yet (the entrants are not fixed, so there is nothing to bet on). The id of the contest is the pool's <c>Ref</c>.</summary>
    public static Pool OpenContestPool(SimWorld w, ViceBook b, int contest, int settlement, int day)
    {
        if (FindPool(b, PoolKind.Contest, contest, 0, 0) is { } have) return have;
        int id = b.NextPool++; var purse = w.Economy.Ledger.Open(PurseKind.Chest, PoolOwner(id));
        var p = new Pool { Id = id, Kind = PoolKind.Contest, Ref = contest, Settlement = settlement, PurseIndex = purse.Index, OpenedDay = day };
        b.Pools[id] = p;
        return p;
    }

    /// <summary>
    /// The field is drawn: the odds are fixed from <see cref="Leisure.Contests.OddsPm"/> and the townsfolk lay their stakes, up to six households of the place, each a fortieth of its coin, on the runner a draw on the odds names
    /// (stream 0x8D3, the pool's id as key), so the town's money lies where the field's ratings say it should. From here the hero may bet until the play begins (<see cref="ContestBets.CloseHour"/> of the fair day).
    /// </summary>
    public static void DrawContestPool(SimWorld w, EconomyWorld ew, ViceBook b, Pool p, IReadOnlyList<int> odds, int day)
    {
        var c = new Ctx { W = w, Ew = ew, B = b, Day = day, Now = new GameTime(day * 86_400L), Ob = new RegionOutbox(w.Ids) };
        p.Odds = [.. odds.Select(o => Math.Max(1, o))];
        int sum = p.Odds.Sum(); if (sum <= 0) return;
        var purse = new PurseId(p.PurseIndex); var econ = w.Economy; var hht = w.Households;
        var hh = (uint)p.Settlement < (uint)c.Region.Settlements.Count ? c.Households(p.Settlement) : [];
        for (int k = 0; k < NpcBettors && hh.Count > 0; k++)
        {
            int h = hh[DetRng.Range(c.Seed, p.Id, 0, RngStreams.PoolStakes, (uint)(2 * k), 0, hh.Count)];
            long coin = c.Led.Balance(econ.HouseholdPurse[h]).Mites; if (coin < PatronMinCoin) continue;
            long stake = Math.Clamp(coin / 40, NpcStakeMin, NpcStakeMax);
            int pick = DetRng.Range(c.Seed, p.Id, 0, RngStreams.PoolStakes, (uint)(2 * k + 1), 0, sum), side = 0;
            while (side < p.Odds.Count - 1 && pick >= p.Odds[side]) { pick -= p.Odds[side]; side++; }
            if (c.Led.Transfer(econ.HouseholdPurse[h], purse, new Coin(stake), TransferReason.Wager)) p.Stakes.Add(new Stake((byte)PurseKind.Household, hht.IdOf(h).Value, (byte)side, stake));
        }
    }

    public static EntityId PoolOwner(int id) => EntityId.Make(IdKind.Other, 0x59_0000_0000_0000UL | (uint)id);

    private static PurseId? PurseOf(Ledger led, Stake s) => led.TryFind((PurseKind)s.PurseKind, new EntityId(s.Bettor), out var p) ? p : null;

    /// <summary>
    /// Pays a decided pool: the betting duty to the town's treasury, the rest shared among the winning stakes by size (the last takes the remainder, so the purse empties exactly); a pool nobody won, or one called off
    /// (<paramref name="side"/> -1), gives every stake back. A stake whose purse is gone goes to the treasury.
    /// </summary>
    public static void Settle(SimWorld w, EconomyWorld ew, ViceBook b, Pool p, int side, int day)
        => Settle(new Ctx { W = w, Ew = ew, B = b, Day = day, Now = new GameTime(day * 86_400L), Ob = new RegionOutbox(w.Ids) }, p, side);

    private static void Settle(Ctx c, Pool p, int side)
    {
        var led = c.Led; var purse = new PurseId(p.PurseIndex); p.Settled = true;
        long total = led.Balance(purse).Mites; if (total <= 0) return;
        PurseId? treasury = (uint)p.Settlement < (uint)c.Region.Settlements.Count ? c.Treasury(p.Settlement) : null;
        long winSum = 0; foreach (var s in p.Stakes) if (s.Side == side) winSum += p.WeightOf(s);
        if (side < 0 || winSum == 0)
        {
            foreach (var s in p.Stakes) { if (PurseOf(led, s) is { } to) led.Transfer(purse, to, new Coin(Math.Min(s.Mites, led.Balance(purse).Mites)), TransferReason.Wager); }
        }
        else
        {
            long duty = total * DutyPct / 100; if (treasury is { } t && duty > 0 && led.Transfer(purse, t, new Coin(duty), TransferReason.Fee)) c.B.RakeTotal += duty; else duty = 0;
            long share = total - duty, paid = 0; int last = -1;
            for (int i = 0; i < p.Stakes.Count; i++) if (p.Stakes[i].Side == side) last = i;
            for (int i = 0; i < p.Stakes.Count; i++)
            {
                var s = p.Stakes[i]; if (s.Side != side) continue;
                long pay = i == last ? share - paid : share * p.WeightOf(s) / winSum; paid += pay;
                if (pay > 0 && PurseOf(led, s) is { } to) led.Transfer(purse, to, new Coin(pay), TransferReason.Wager);
            }
        }
        long left = led.Balance(purse).Mites;                                                 // a stake whose purse is gone, or a rounding: to the treasury, so the pool's box is empty
        if (left > 0 && treasury is { } tr) led.Transfer(purse, tr, new Coin(left), TransferReason.Fee);
    }
}
