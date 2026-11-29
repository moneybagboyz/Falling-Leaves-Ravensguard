using System.Globalization;
using Ravensguard.Sim.Abstract;
using Ravensguard.Sim.Characters;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Disease;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Law;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Production;
using Ravensguard.Sim.Trade;

namespace Ravensguard.Sim.Vice;

/// <summary>An open pool as the hero sees it: the two sides, what each holds, the town's stakes and his own.</summary>
public sealed record PoolView(int Id, PoolKind Kind, int Settlement, int Round, int Slot, ulong SideA, ulong SideB, int RatingA, int RatingB, long StakedA, long StakedB, long HeroA, long HeroB, bool Settled);

/// <summary>What the gaming and the baths look like to the hero at a barrier: the law where he stands, the pools, his counters.</summary>
public sealed record ViceSummary(ViceStance Gaming, ViceStance Stews, IReadOnlyList<PoolView> Pools, int Games, long Won, long Lost, int Cheats, int Caught);

/// <summary>
/// The hero's gambling and the baths at the barrier (P8-LV-3, tag prefix <c>vc:</c>, recorded and replayed like every hero command): <c>dice|stake|cheat</c> and <c>tables|stake|cheat</c> against the townsman named in
/// <c>Person</c> (<c>Settlement</c> is the town; a cheat is the loaded dice or a palmed piece), <c>bet|pool|side|stake</c> into a betting pool, <c>law|kind|stance</c> (a lord's order for his fief), <c>licence</c> (the season's
/// licence of the house in <c>Item</c>, paid from its box) and <c>visit</c> (the baths of the house in <c>Item</c>: the fee, a draw for the flux, what the faith says; one line of text, nothing shown). Coin moves only
/// through the ledger (<see cref="TransferReason.Wager"/>); nothing is made or burned.
/// </summary>
public static class ViceDesk
{
    public const string Prefix = "vc:";
    public const long MaxStake = 500;
    /// <summary>The odds in permille: even, a skilled player's swing per point of skill (capped), and what loaded dice or a palmed piece add.</summary>
    public const int EvenPm = 500, SkillSwingPm = 4, SkillSwingMax = 150, LoadedDicePm = 150, PalmedPiecePm = 100;
    /// <summary>A cheat is seen at this chance (permille) plus eight a point of the opponent's Perception over the hero's Stealth, within 50 to 950.</summary>
    public const int SeenBasePm = 450, SeenPerPoint = 8;

    private static HeroCommand C(string tag, long sec, EntityId person = default, int settlement = -1, EntityId item = default) =>
        new() { Kind = HeroCommandKind.Vice, IssuedSec = sec, Origin = CommandOrigin.Human, Person = person, Settlement = settlement, Item = item, Tag = Prefix + tag };
    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);
    public static HeroCommand Dice(EntityId opponent, int settlement, long stake, bool cheat, long sec) => C("dice|" + N(stake) + "|" + (cheat ? 1 : 0), sec, opponent, settlement);
    public static HeroCommand Tables(EntityId opponent, int settlement, long stake, bool cheat, long sec) => C("tables|" + N(stake) + "|" + (cheat ? 1 : 0), sec, opponent, settlement);
    public static HeroCommand Bet(int pool, int side, long stake, long sec) => C("bet|" + N(pool) + "|" + N(side) + "|" + N(stake), sec);
    public static HeroCommand SetLaw(int settlement, ViceKind kind, ViceStance stance, long sec) => C("law|" + (int)kind + "|" + (int)stance, sec, settlement: settlement);
    public static HeroCommand Licence(EntityId business, long sec) => C("licence", sec, item: business);
    public static HeroCommand Visit(EntityId business, long sec) => C("visit", sec, item: business);

    private static HeroResult R(HeroCommand c, HeroResultCode code, string key, long mites = 0, params object[] args) => new(c.Seq, c.Kind, code, HeroText.Of(key, args), mites, 0, c.IssuedSec);

    public static HeroResult Apply(HeroContext ctx, HeroCommand c)
    {
        if (!c.Tag.StartsWith(Prefix, StringComparison.Ordinal)) return R(c, HeroResultCode.Invalid, "HERO_UNKNOWN_COMMAND");
        var f = c.Tag[Prefix.Length..].Split('|'); var st = ctx.State;
        var book = st.Vice ??= new ViceBook();
        try
        {
            return f[0] switch
            {
                "dice" or "tables" when f.Length > 2 && long.TryParse(f[1], out long stake) => Play(ctx, c, book, f[0] == "tables", stake, f[2] == "1"),
                "bet" when f.Length > 3 && int.TryParse(f[1], out int pool) && int.TryParse(f[2], out int side) && long.TryParse(f[3], out long bs) => PlaceBet(ctx, c, book, pool, side, bs),
                "law" when f.Length > 2 && int.TryParse(f[1], out int k) && int.TryParse(f[2], out int sn) && k is 0 or 1 && sn is >= 0 and <= 2 => SetLaw(ctx, c, book, (ViceKind)k, (ViceStance)sn),
                "licence" => Licence(ctx, c, book),
                "visit" => Visit(ctx, c, book),
                _ => R(c, HeroResultCode.Invalid, "HERO_MAKES_NO_SENSE"),
            };
        }
        finally { if (st.Vice is { IsEmpty: true }) st.Vice = null; }
    }

    // ------------------------------------------------------------------ dice and tables

    private static HeroResult Play(HeroContext ctx, HeroCommand c, ViceBook book, bool tables, long stake, bool cheat)
    {
        var st = ctx.State; var pt = st.Population.People; var led = ctx.Econ.Ledger; var hero = ctx.Party.Hero; int day = (int)(c.IssuedSec / 86_400);
        if (stake < 1 || stake > MaxStake) return R(c, HeroResultCode.Invalid, "vc_bad_stake", 0, MaxStake);
        var region = st.Population.Region; if ((uint)c.Settlement >= (uint)region.Settlements.Count) return R(c, HeroResultCode.Invalid, "vc_no_place");
        if (ViceLaw.StanceAt(book, ctx.Seed, region, c.Settlement, ViceKind.Gaming) == ViceStance.Banned) return R(c, HeroResultCode.Refused, "vc_banned_here");
        int opp = pt.IndexOf(c.Person);
        if (opp < 0 || pt.Status[opp] != PersonStatus.Alive || pt.AgeYears(opp, day) < 16 || pt.Household[opp] < 0 || c.Person == hero) return R(c, HeroResultCode.Refused, "vc_no_opponent");
        var theirs = ctx.Econ.HouseholdPurse[pt.Household[opp]];
        if (led.Balance(ctx.Purse).Mites < stake) return R(c, HeroResultCode.CannotAfford, "vc_cannot_afford", stake);
        if (led.Balance(theirs).Mites < stake) return R(c, HeroResultCode.TheyCannotAfford, "vc_they_poor", stake);
        int heroSkill = tables ? HeroSkill(ctx, Skill.Tactics) : 0, oppSkill = tables ? pt.SkillLevelOf(opp, Skill.Tactics) : 0;
        int pm = EvenPm + Math.Clamp((heroSkill - oppSkill) * SkillSwingPm, -SkillSwingMax, SkillSwingMax);
        uint game = (uint)book.HeroGames;
        if (cheat)
        {
            book.HeroCheats++;
            int seenPm = Math.Clamp(SeenBasePm + SeenPerPoint * (pt.Attribute(opp, PersonTable.PerceptionIdx) - HeroSkill(ctx, Skill.Stealth)), 50, 950);
            if (DetRng.Range(ctx.Seed, day, hero.Value ^ c.Person.Value, RngStreams.CheatSeen, game, 0, 1000) < seenPm)
            {
                book.HeroCaught++; book.HeroGames++;
                led.Transfer(ctx.Purse, theirs, new Coin(stake), TransferReason.Wager);        // the stake is forfeit
                book.HeroLost += stake;
                CommitCheat(ctx, c, book, opp, stake, day);
                return R(c, HeroResultCode.Ok, "vc_cheat_caught", stake);
            }
            pm += tables ? PalmedPiecePm : LoadedDicePm;
        }
        bool won = DetRng.Range(ctx.Seed, c.IssuedSec, hero.Value, RngStreams.GameRoll, game, 0, 1000) < pm;
        book.HeroGames++;
        if (won) { led.Transfer(theirs, ctx.Purse, new Coin(stake), TransferReason.Wager); book.HeroWon += stake; }
        else { led.Transfer(ctx.Purse, theirs, new Coin(stake), TransferReason.Wager); book.HeroLost += stake; }
        return R(c, HeroResultCode.Ok, won ? "vc_won" : "vc_lost", stake);
    }

    private static int HeroSkill(HeroContext ctx, Skill s) => ctx.State.Hero?.Skill(HeroRecord.SkillId(s)) ?? 0;

    /// <summary>A seen cheat: the opponent and up to two grown kin at the table are the witnesses, and the act goes through the crime book like any other (report, bounty, arrest, trial).</summary>
    private static void CommitCheat(HeroContext ctx, HeroCommand c, ViceBook book, int opp, long stake, int day)
    {
        var st = ctx.State; var pt = st.Population.People; var hht = st.Population.Households;
        var rows = new List<WitnessRow> { new(c.Person.Value, WitnessRow.KnewIt) };
        foreach (int m in hht.Members(pt.Household[opp]))
            if (rows.Count < 3 && m != opp && pt.Status[m] == PersonStatus.Alive && pt.AgeYears(m, day) >= 16) rows.Add(new WitnessRow(pt.IdOf(m).Value, WitnessRow.KnewIt));
        var law = LawWorld.From(st, ctx.Content); var crimes = st.Law ??= new CrimeBook();
        CrimeSystem.Commit(law, crimes, new ActSpec("cheating", ctx.Party.Hero, c.Person, c.Settlement, c.IssuedSec, stake, 0, "ch_note_crime_greed"), rows, ActorLook.None);
        if (crimes.IsEmpty) st.Law = null;
    }

    // ------------------------------------------------------------------ bets

    private static HeroResult PlaceBet(HeroContext ctx, HeroCommand c, ViceBook book, int poolId, int side, long stake)
    {
        var led = ctx.Econ.Ledger;
        if (!book.Pools.TryGetValue(poolId, out var p) || p.Settled) return R(c, HeroResultCode.Refused, "vc_no_pool");
        if (stake < 1 || stake > MaxStake) return R(c, HeroResultCode.Invalid, "vc_bad_stake", 0, MaxStake);
        if (p.Kind == PoolKind.Contest)
        {
            // a contest's pool takes bets from the draw (the odds are fixed) to the hour the play begins; a side is an entrant's index
            if (p.Odds.Count == 0 || ctx.State.Leisure?.Contests.Contests.GetValueOrDefault(p.Ref) is not { Drawn: true, Paid: false, Cancelled: false } k
                || c.IssuedSec >= (k.FairDay * 24L + ContestBets.CloseHour) * 3600) return R(c, HeroResultCode.Refused, "vc_contest_closed");
            if (side < 0 || side >= p.Odds.Count) return R(c, HeroResultCode.Invalid, "HERO_MAKES_NO_SENSE");
        }
        else if (side is not (0 or 1)) return R(c, HeroResultCode.Invalid, "vc_bad_stake", 0, MaxStake);
        if (p.Kind == PoolKind.Bout && book.Contracts()?.Tournaments.GetValueOrDefault(p.Ref) is { } t && t.Bouts.FirstOrDefault(x => x.Round == p.Round && x.Slot == p.Slot) is { } bout && bout.Winner != 0) return R(c, HeroResultCode.Refused, "vc_pool_closed");
        if (p.Kind == PoolKind.Pit && book.Pits.GetValueOrDefault(p.Ref) is { Done: true }) return R(c, HeroResultCode.Refused, "vc_pool_closed");
        if (led.Balance(ctx.Purse).Mites < stake) return R(c, HeroResultCode.CannotAfford, "vc_cannot_afford", stake);
        if (!led.Transfer(ctx.Purse, new PurseId(p.PurseIndex), new Coin(stake), TransferReason.Wager)) return R(c, HeroResultCode.Refused, "vc_no_pool");
        p.Stakes.Add(new Stake((byte)PurseKind.Person, ctx.Party.Hero.Value, (byte)side, stake));
        return R(c, HeroResultCode.Ok, "vc_bet_placed", stake);
    }

    // ------------------------------------------------------------------ a lord's law, a licence, the baths

    private static HeroResult SetLaw(HeroContext ctx, HeroCommand c, ViceBook book, ViceKind kind, ViceStance stance)
    {
        var region = ctx.State.Population.Region;
        if ((uint)c.Settlement >= (uint)region.Settlements.Count || region.Settlements[c.Settlement].FiefIndex is not (>= 0 and var fief)) return R(c, HeroResultCode.Invalid, "vc_no_place");
        if (!LawWorld.From(ctx.State, ctx.Content).HeroLordOf(fief)) return R(c, HeroResultCode.Refused, "vc_not_lord");
        book.Stances[(fief, (byte)kind)] = (byte)stance;
        return R(c, HeroResultCode.Ok, "vc_law_set");
    }

    private static (Business? B, HouseRow? Row) HouseOf(HeroContext ctx, ViceBook book, HeroCommand c)
    {
        var rec = ctx.State.HomeRecords; var bz = rec?.Economy.Production.ById(c.Item);
        if (bz == null || bz.State != BusinessState.Open || ViceLaw.KindOf(rec!.Economy.Production.KindOf(bz).Vice) is not { } kind) return (null, null);
        if (!book.Houses.TryGetValue(bz.Id.Value, out var row)) book.Houses[bz.Id.Value] = row = new HouseRow { Business = bz.Id.Value, Kind = kind, Settlement = bz.Settlement, OpenedDay = (int)(c.IssuedSec / 86_400), Hero = book.HeroOwns(bz.Id.Value) };
        return (bz, row);
    }

    private static HeroResult Licence(HeroContext ctx, HeroCommand c, ViceBook book)
    {
        var (bz, row) = HouseOf(ctx, book, c); if (bz == null || row == null) return R(c, HeroResultCode.Refused, "vc_no_house");
        if (!book.HeroOwns(bz.Id.Value)) return R(c, HeroResultCode.Refused, "vc_not_yours");
        var rec = ctx.State.HomeRecords!; int day = (int)(c.IssuedSec / 86_400);
        if (ViceLaw.StanceAt(book, ctx.Seed, ctx.State.Population.Region, row.Settlement, row.Kind) != ViceStance.Licensed) return R(c, HeroResultCode.Refused, "vc_no_licence_needed");
        if (row.LicenceSeason == ViceEngine.SeasonOf(day)) return R(c, HeroResultCode.Refused, "vc_licence_held");
        return ViceEngine.PayLicence(rec.Sim, rec.Economy, book, row, day) ? R(c, HeroResultCode.Ok, "vc_licensed", ViceLaw.LicenceOf(row.Kind)) : R(c, HeroResultCode.CannotAfford, "vc_licence_short", ViceLaw.LicenceOf(row.Kind));
    }

    /// <summary>The baths: the fee to the house's box, a draw for the flux (stream 0x8D5), the faith's view of it (piety and the standing deed), and one entry the town may talk of. Nothing more is said or shown.</summary>
    private static HeroResult Visit(HeroContext ctx, HeroCommand c, ViceBook book)
    {
        var (bz, row) = HouseOf(ctx, book, c); if (bz == null || row == null || row.Kind != ViceKind.Stews) return R(c, HeroResultCode.Refused, "vc_no_house");
        var st = ctx.State; var led = ctx.Econ.Ledger; var hero = ctx.Party.Hero; int day = (int)(c.IssuedSec / 86_400); var region = st.Population.Region;
        if (led.Balance(ctx.Purse).Mites < ViceEngine.BathFee) return R(c, HeroResultCode.CannotAfford, "vc_cannot_afford", ViceEngine.BathFee);
        led.Transfer(ctx.Purse, bz.Purse, new Coin(ViceEngine.BathFee), TransferReason.Wager);
        var place = region.Settlements[row.Settlement].Id;
        var e = new ChronicleEntry(st.Ids.Allocate(IdKind.Event), new GameTime(c.IssuedSec), "vice_patron", [hero, place], [Why.Of(CauseKind.Trade, "ch_why_vice_patron", ChronParam.Place("place", place))],
            new Dictionary<string, string> { ["settlement"] = region.Settlements[row.Settlement].Name, ["doer"] = ctx.Hero?.Name ?? "" }, TextKey: "ch_p8_vice_patron", Params: [ChronParam.Person("person", hero), ChronParam.Place("place", place)]);
        st.Chronicle.Add(e);
        var view = ViceLaw.ViewAt(book, region.Settlements[row.Settlement].Culture);
        if (view != ViceView.Accept && st.Content != null) Ravensguard.Sim.Faith.FaithStanding.Record(st, st.Content, hero, "vice_patron", e.Id, row.Settlement, view == ViceView.Condemn ? 2 : 1, 0, false, day);
        // the flux: an NPC's draw, with the hero's own row and the disease book of the home region
        var rec = st.HomeRecords; int hr = Ravensguard.Sim.Succession.HeroPerson.RowOf(st.Population.People, st.Hero, hero);
        bool ill = false;
        if (rec != null && st.Disease is { } disease && hr >= 0 && DetRng.Range(ctx.Seed, c.IssuedSec, hero.Value, RngStreams.StewsIllness, 0, 0, 1000) < book.IllPm)
        {
            var ob = new RegionOutbox(st.Ids);
            ill = DiseaseEngine.Begin(rec.Sim, disease, hero.Value, hr, IllnessKind.Flux, "ch_note_ill_stews", day, new GameTime(c.IssuedSec), ob) != null;
            foreach (var p in ob.Entries) st.Chronicle.Add(new ChronicleEntry(p.Id, p.When, p.TypeId, [.. p.Subjects], [.. p.Causes], new Dictionary<string, string>(p.Data), TextKey: p.TextKey, Params: p.Params == null ? null : [.. p.Params]));
        }
        row.TakingsTotal += ViceEngine.BathFee;
        return R(c, HeroResultCode.Ok, ill ? "vc_visited_ill" : "vc_visited", ViceEngine.BathFee);
    }

    // ------------------------------------------------------------------ the view

    /// <summary>What the hero's screen reads at a barrier: the law of his town and the pools of the day.</summary>
    public static ViceSummary Summary(Save.WorldState st, int settlement)
    {
        var book = st.Vice; var region = st.Population.Region;
        if (book == null) return new ViceSummary(ViceStance.Licensed, ViceStance.Banned, [], 0, 0, 0, 0, 0);
        var hero = st.Party?.Hero ?? EntityId.None; var pools = new List<PoolView>();
        foreach (var p in book.Pools.Values)
        {
            long a = 0, b = 0, ha = 0, hb = 0;
            if (p.Kind == PoolKind.Contest) continue;                                                    // a contest's book has a runner for each entrant: the leisure screen shows it
            foreach (var s in p.Stakes) { if (s.Side == 0) { a += s.Mites; if (s.PurseKind == (byte)PurseKind.Person && s.Bettor == hero.Value) ha += s.Mites; } else { b += s.Mites; if (s.PurseKind == (byte)PurseKind.Person && s.Bettor == hero.Value) hb += s.Mites; } }
            pools.Add(new PoolView(p.Id, p.Kind, p.Settlement, p.Round, p.Slot, p.SideA, p.SideB, p.RatingA, p.RatingB, a, b, ha, hb, p.Settled));
        }
        ulong seed = st.Seed;
        return new ViceSummary(ViceLaw.StanceAt(book, seed, region, settlement, ViceKind.Gaming), ViceLaw.StanceAt(book, seed, region, settlement, ViceKind.Stews), pools, book.HeroGames, book.HeroWon, book.HeroLost, book.HeroCheats, book.HeroCaught);
    }
}
