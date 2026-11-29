using System.Globalization;
using Ravensguard.Content;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>
/// The archery of a fair (docs/specs/phase8/21-bees-contests-minstrels.md section 3): the butts at 20 m, rings of 100 mm, an arrow's miss drawn from the one aim rule of the fight (<see cref="FightWorld.AimSigmaFor"/> and
/// <see cref="FightWorld.AimOffsetMm"/>, with the shooter's Archery skill at full aim) on stream 0x8E3, so a better archer groups tighter exactly as he does on the field.
/// </summary>
public static class ArcheryButts
{
    /// <summary>The butts' distance (mm), the arrows of an end, the ends of a round, and the radii of the rings 5 down to 1 (mm).</summary>
    public const int DistanceMm = 20_000, ArrowsPerEnd = 3, Ends = 3;
    public static readonly int[] RingMm = [100, 200, 300, 400, 500];
    private static readonly MeleeTuningDef Tuning = new() { Id = "butts" };

    /// <summary>The aim cone (millidegrees) of a shooter at full aim.</summary>
    public static int SigmaMdeg(int skill) => FightWorld.AimSigmaFor(Tuning, skill, early: false, aimedTicks: Tuning.AimFullTicks, moving: false, oneEye: false);

    /// <summary>The score of one arrow, 5 to 0: the miss on both axes is drawn (key the contest and the person; draw the arrow index and axis) and the ring read from its square.</summary>
    public static int Arrow(ulong seed, int contest, ulong person, int arrowIndex, int skill)
    {
        int sigma = SigmaMdeg(skill);
        int dx = FightWorld.AimOffsetMm(DistanceMm, sigma, DetRng.Range(seed, contest, person, RngStreams.ArcheryMiss, (uint)arrowIndex * 2, 0, 256));
        int dy = FightWorld.AimOffsetMm(DistanceMm, sigma, DetRng.Range(seed, contest, person, RngStreams.ArcheryMiss, (uint)arrowIndex * 2 + 1, 0, 256));
        long r2 = (long)dx * dx + (long)dy * dy;
        for (int ring = 0; ring < RingMm.Length; ring++) if (r2 <= (long)RingMm[ring] * RingMm[ring]) return 5 - ring;
        return 0;
    }

    /// <summary>A round: three ends of three arrows; the total (0 to 45).</summary>
    public static int Round(ulong seed, int contest, ulong person, int skill, int firstArrow = 0)
    {
        int t = 0; for (int i = 0; i < Ends * ArrowsPerEnd; i++) t += Arrow(seed, contest, person, firstArrow + i, skill);
        return t;
    }
}

/// <summary>
/// The fair's contests (spec 3), on the pattern of the tournaments: the purse leaves a treasury (or a patron's purse) for an escrow chest on the announcement day, a week before the fair; entry fees go into the same
/// chest; the field is drawn on the fair day; the pot is paid to the winner as the records name him. Archery is shot at the butts (<see cref="ArcheryButts"/>); wrestling is a bracket whose bouts are fought through the fight
/// resolver at practice rules (<see cref="FightSetup.Wrestling"/>) where the world supplies a fight, else by the rating draw. Coin only moves: no purse is made. Streams: 0x8E3 (the arrow), 0x8E4 (the bracket, the draws).
/// </summary>
public static class Contests
{
    public static EntityId EscrowId(int id) => EntityId.Make(IdKind.Other, 0x4D_0000_0000_0000UL | (uint)id);
    private static string N(long v) => v.ToString(CultureInfo.InvariantCulture);
    public const int MaxEntrants = 8, AnnounceDays = 7, ShootOffs = 4;
    /// <summary>The id that stands for nobody (a bye, a bout not yet fought, no winner): the hero is person 0, so zero cannot be it.</summary>
    public const ulong NoOne = ulong.MaxValue;
    /// <summary>The entry fee is this share of the purse, per thousand; a patron must hold this many times the purse.</summary>
    public const int FeePm = 50, PatronTimes = 10;
    /// <summary>A fighter's least skill to be asked to make up the field; the least head count of a place that holds a contest; the treasury keeps this many times the purse in hand after paying it.</summary>
    public const int FieldMinSkill = 20, MinPopulation = 80, TreasuryReserveTimes = 20;

    public static string KindName(ContestKind k) => k == ContestKind.Archery ? "archery" : "wrestling";
    private static Skill SkillOf(ContestKind k) => k == ContestKind.Archery ? Skill.Archery : Skill.Melee;

    /// <summary>A person's rating in a contest: archery is the Archery skill; wrestling the bare-handed Melee skill and half the Athletics, over a base of 20.</summary>
    public static int RatingOf(LeisureWorld w, ContestKind k, EntityId p)
        => k == ContestKind.Archery ? 10 + w.Level(p, Skill.Archery) : 20 + w.Level(p, Skill.Melee) + w.Level(p, Skill.Athletics) / 2;

    /// <summary>The chance of each entrant to win, permille by rating over the field's: what a bet's odds are read from (the betting pool's price, P8-CL-2).</summary>
    public static IReadOnlyList<(ulong Person, int Pm)> OddsPm(LeisureWorld w, Contest c)
    {
        long total = 0; foreach (ulong p in c.Entrants) total += Math.Max(1, RatingOf(w, c.Kind, new EntityId(p)));
        return [.. c.Entrants.Select(p => (p, (int)(Math.Max(1, RatingOf(w, c.Kind, new EntityId(p))) * 1000 / Math.Max(1, total))))];
    }

    // ------------------------------------------------------------------ announcing

    /// <summary>
    /// The announcement (hour 0 of the day a fair with contests is <see cref="AnnounceDays"/> off): for each contest the fair holds and each settlement that holds the fair, in order, the purse (<c>PurseMites</c>) goes from the
    /// fief's treasury into an escrow chest; a treasury that cannot pay leaves it to a patron, the richest household of the place holding ten times the purse. Returns the contests made.
    /// </summary>
    public static List<Contest> Announce(LeisureWorld w, ContestBook book, int day)
    {
        var made = new List<Contest>();
        if (w.NextFair?.Invoke(day % TimeConst.DaysPerYear + 1) is not { } next || next.DaysUntil != AnnounceDays || book.AnnouncedDay == day) return made;
        int fairDay = day + AnnounceDays;
        foreach (var kind in new[] { ContestKind.Archery, ContestKind.Wrestling })
        {
            if (!next.Contests.Contains(KindName(kind))) continue;
            for (int s = 0; s < w.SettlementCount; s++)
            {
                if (!w.HoldsFair(next.Fair, s) || book.Contests.Values.Any(c => c.Settlement == s && c.Kind == kind && c.FairDay == fairDay)) continue;
                if (w.PopulationOf(s) < MinPopulation) continue;
                long purse = w.PurseMites(s, fairDay, KindName(kind)); if (purse <= 0) continue;
                if (Field(w, kind, s) < 2) continue;                                     // nobody to fill a bracket or a line at the butts: no contest is called
                PurseId? source = w.TreasuryOf(s); ulong patron = NoOne;
                if (source is not { } tp || w.Ledger.Balance(tp).Mites < purse * TreasuryReserveTimes)
                {
                    source = null; long best = 0;
                    foreach (var p in w.Adults(s))
                        if (p != w.HeroId && w.PurseOf(p) is { } pp && w.Ledger.Balance(pp).Mites is var bal && bal >= purse * PatronTimes && bal > best) { best = bal; source = pp; patron = p.Value; }
                }
                if (source is not { } from) continue;
                int id = book.NextId++;
                var escrow = w.Ledger.Open(PurseKind.Chest, EscrowId(id));
                if (!w.Ledger.Transfer(from, escrow, new Coin(purse), TransferReason.ContractEscrow)) { book.NextId--; continue; }
                var c = new Contest { Id = id, Kind = kind, Settlement = s, Fair = next.Fair, FairDay = fairDay, Escrow = escrow.Index, SourcePurse = from.Index, Patron = patron == NoOne ? 0 : patron, PurseMites = purse, Fee = Math.Max(1, purse * FeePm / 1000) };
                if (patron == NoOne) c.Patron = 0;
                book.Contests[id] = c;
                var subjects = patron == NoOne ? new List<EntityId>() : [new EntityId(patron)];
                var ps = new List<ChronParam> { ChronParam.TextKey("kind", "contest_kind_" + KindName(kind)), ChronParam.Mites("purse", purse), ChronParam.Count("fair", fairDay), ChronParam.Place("place", w.PlaceId(s)) };
                w.Note(day * 86_400L + 3600, "contest_announced", "ch_p8_contest_announced", patron == NoOne ? "ch_note_contest_treasury" : "ch_note_contest_patron", CauseKind.Trade, subjects,
                    new Dictionary<string, string> { ["contest"] = N(id), ["kind"] = KindName(kind), ["settlement"] = w.PlaceName(s), ["purse"] = N(purse), ["fair_day"] = N(fairDay) }, ps);
                w.ContestOpened?.Invoke(c);
                made.Add(c);
            }
        }
        if (made.Count > 0) book.AnnouncedDay = day;
        return made;
    }

    /// <summary>How many people of a settlement could make up the field of a contest (skill 20 and over).</summary>
    public static int Field(LeisureWorld w, ContestKind kind, int settlement) => w.Adults(settlement).Count(p => p != w.HeroId && w.Level(p, SkillOf(kind)) >= FieldMinSkill);

    // ------------------------------------------------------------------ entering and drawing

    /// <summary>A person enters: the fee moves from his purse into the contest's escrow (a transfer). False when the fair has begun, he is in already, the field is full or he cannot pay.</summary>
    public static bool Enter(LeisureWorld w, ContestBook book, int id, EntityId person, int day)
    {
        if (!book.Contests.TryGetValue(id, out var c) || c.Drawn || c.Cancelled || day > c.FairDay) return false;          // up to the morning's draw
        return Admit(w, c, person);
    }

    private static bool Admit(LeisureWorld w, Contest c, EntityId person)
    {
        if (c.Entrants.Contains(person.Value) || c.Entrants.Count >= MaxEntrants) return false;
        if (w.PurseOf(person) is not { } purse || w.Ledger.Balance(purse).Mites < c.Fee) return false;
        if (c.Fee > 0 && !w.Ledger.Transfer(purse, new PurseId(c.Escrow), new Coin(c.Fee), TransferReason.ContractEscrow)) return false;
        c.Entrants.Add(person.Value); c.Entrants.Sort();
        return true;
    }

    /// <summary>The fair day's morning (hour 8): the place's best archers or wrestlers (skill 20 and over, best first, then by id) fill the empty places, each paying the fee; a field of fewer than two is called off and everything goes back.</summary>
    public static void Draw(LeisureWorld w, ContestBook book, int id, int day)
    {
        if (!book.Contests.TryGetValue(id, out var c) || c.Drawn || c.Cancelled || day < c.FairDay) return;
        var skill = SkillOf(c.Kind);
        foreach (var p in w.Adults(c.Settlement).Select(p => (P: p, L: w.Level(p, skill))).Where(x => x.L >= FieldMinSkill).OrderByDescending(x => x.L).ThenBy(x => x.P.Value).Select(x => x.P))
        {
            if (c.Entrants.Count >= MaxEntrants) break;
            Admit(w, c, p);
        }
        if (c.Entrants.Count < 2) { Cancel(w, c, day); return; }
        if (c.Kind == ContestKind.Archery) { foreach (var _ in c.Entrants) c.Scores.Add(-1); c.Drawn = true; w.ContestDrawn?.Invoke(c); return; }
        var order = c.Entrants.ToList();
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = DetRng.Range(w.Seed, 0, (ulong)id, RngStreams.ContestBracket, (uint)i, 0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        int size = 1; while (size < order.Count) size <<= 1;
        while (order.Count < size) order.Add(NoOne);
        for (int i = 0; i < size; i += 2) c.Bouts.Add(Bout(0, i / 2, order[i], order[i + 1]));
        c.Drawn = true;
        w.ContestDrawn?.Invoke(c);
    }

    private static ContestBout Bout(int round, int slot, ulong a, ulong b)
    {
        var bout = new ContestBout { Round = round, Slot = slot, A = a, B = b, Winner = NoOne };
        if (b == NoOne && a != NoOne) bout.Winner = a; else if (a == NoOne && b != NoOne) bout.Winner = b;
        return bout;
    }

    private static void Cancel(LeisureWorld w, Contest c, int day)
    {
        var esc = new PurseId(c.Escrow);
        foreach (ulong p in c.Entrants) if (c.Fee > 0 && w.PurseOf(new EntityId(p)) is { } to && w.Ledger.Balance(esc).Mites >= c.Fee) w.Ledger.Transfer(esc, to, new Coin(c.Fee), TransferReason.ContractRefund);
        long left = w.Ledger.Balance(esc).Mites;
        if (left > 0) w.Ledger.Transfer(esc, new PurseId(c.SourcePurse), new Coin(left), TransferReason.ContractRefund);
        c.Cancelled = true;
        w.ContestCancelled?.Invoke(c);
    }

    // ------------------------------------------------------------------ the day

    /// <summary>The hero (or any entrant) shoots his round at the butts now: the skill used by each arrow. False when the contest is not an archery contest in progress, he is not entered or has shot.</summary>
    public static bool Shoot(LeisureWorld w, ContestBook book, int id, EntityId person, int day)
    {
        if (!book.Contests.TryGetValue(id, out var c) || c.Kind != ContestKind.Archery || !c.Drawn || c.Cancelled || c.Paid || day != c.FairDay) return false;
        int i = c.Entrants.IndexOf(person.Value); if (i < 0 || c.Scores[i] >= 0) return false;
        c.Scores[i] = ArcheryButts.Round(w.Seed, c.Id, person.Value, w.Level(person, Skill.Archery));
        for (int a = 0; a < ArcheryButts.Ends * ArcheryButts.ArrowsPerEnd; a++) w.Use(person, Skill.Archery, 45, day * 86_400 + 10 * 3600 + a);
        return true;
    }

    /// <summary>A bout's result as a fight reports it: taken only for a scheduled bout between the two named, not yet decided, and only when the sim's own fight record names the same winner. A forged result changes nothing.</summary>
    public static bool ReportBout(LeisureWorld w, ContestBook book, int id, int round, int slot, EntityId winner, int day)
    {
        if (!book.Contests.TryGetValue(id, out var c) || c.Kind != ContestKind.Wrestling || !c.Drawn || c.Cancelled) return false;
        int i = c.Bouts.FindIndex(b => b.Round == round && b.Slot == slot); if (i < 0) return false;
        var bout = c.Bouts[i];
        if (bout.Winner != NoOne || bout.A == NoOne || bout.B == NoOne || winner.Value != bout.A && winner.Value != bout.B) return false;
        if (w.BoutRecord?.Invoke(new EntityId(bout.A), new EntityId(bout.B), c.FairDay) is not { } rec || rec.Value != winner.Value) return false;
        bout.Winner = winner.Value; c.Bouts[i] = bout;
        return true;
    }

    /// <summary>
    /// Plays the day: archery shoots every NPC's round (the hero's own is shot by him, or for him when <paramref name="forfeit"/>, the day's end) and pays when all are in; wrestling decides each bout of the round (the fight record
    /// first, then the world's fight, then the rating draw on stream 0x8E4), keeps the hero's own bouts for him until the day's end, and pays the final's winner.
    /// </summary>
    public static void Play(LeisureWorld w, ContestBook book, int id, int day, bool forfeit)
    {
        if (!book.Contests.TryGetValue(id, out var c) || !c.Drawn || c.Cancelled || c.Paid) return;
        if (c.Kind == ContestKind.Archery) { PlayArchery(w, c, day, forfeit); if (c.Scores.All(s => s >= 0)) PayArchery(w, c, day); }
        else PlayBouts(w, c, day, forfeit);
        if (c.Paid) w.ContestSettled?.Invoke(c);
    }

    private static void PlayArchery(LeisureWorld w, Contest c, int day, bool forfeit)
    {
        for (int i = 0; i < c.Entrants.Count; i++)
        {
            if (c.Scores[i] >= 0) continue;
            var p = new EntityId(c.Entrants[i]);
            if (p == w.HeroId && !forfeit) continue;                                // the hero shoots his own round
            Shoot(w, ContestBookView(c), c.Id, p, day);
        }
    }

    private static void PayArchery(LeisureWorld w, Contest c, int day)
    {
        int best = c.Scores.Max();
        var tied = Enumerable.Range(0, c.Entrants.Count).Where(i => c.Scores[i] == best).ToList();
        for (int off = 0; tied.Count > 1 && off < ShootOffs; off++)
        {
            var sc = tied.ToDictionary(i => i, i => ArcheryButts.Round(w.Seed, c.Id, c.Entrants[i], w.Level(new EntityId(c.Entrants[i]), Skill.Archery), 100 + 9 * off));
            int top = sc.Values.Max(); tied = [.. tied.Where(i => sc[i] == top)];
        }
        Pay(w, c, c.Entrants[tied.OrderBy(i => c.Entrants[i]).First()], day);
    }

    private static void PlayBouts(LeisureWorld w, Contest c, int day, bool forfeit)
    {
        for (int guard = 0; guard < 8; guard++)
        {
            int round = c.Bouts.Max(b => b.Round);
            for (int k = 0; k < c.Bouts.Count; k++)
            {
                var b = c.Bouts[k]; if (b.Round != round || b.Winner != NoOne) continue;
                var A = new EntityId(b.A); var B = new EntityId(b.B);
                if (w.BoutRecord?.Invoke(A, B, c.FairDay) is { } rec && (rec.Value == b.A || rec.Value == b.B)) { b.Winner = rec.Value; c.Bouts[k] = b; continue; }
                bool heroIn = A == w.HeroId || B == w.HeroId;
                if (heroIn && !forfeit) continue;                                       // the hero fights his own bouts; the sim waits for the record
                if (heroIn && w.FightBout?.Invoke(A, B, day) is { } fought && (fought.Value == b.A || fought.Value == b.B)) b.Winner = fought.Value;     // the hero's bout is fought through the fight (practice rules); the rest by the rating draw
                else
                {
                    int ra = Math.Max(1, RatingOf(w, ContestKind.Wrestling, A)), rb = Math.Max(1, RatingOf(w, ContestKind.Wrestling, B));
                    b.Winner = DetRng.Range(w.Seed, round, (ulong)c.Id, RngStreams.ContestBracket, 1000 + (uint)b.Slot, 0, ra + rb) < ra ? b.A : b.B;
                }
                c.Bouts[k] = b;
                w.Use(A, Skill.Melee, 45, day * 86_400 + 11 * 3600); w.Use(B, Skill.Melee, 45, day * 86_400 + 11 * 3600);
            }
            var cur = c.Bouts.Where(b => b.Round == round).OrderBy(b => b.Slot).ToList();
            if (cur.Any(b => b.Winner == NoOne)) return;
            if (cur.Count == 1) { Pay(w, c, cur[0].Winner, day); return; }
            for (int i = 0; i < cur.Count; i += 2) c.Bouts.Add(Bout(round + 1, i / 2, cur[i].Winner, cur[i + 1].Winner));
        }
    }

    /// <summary>The pot (the purse and the fees) from the escrow to the winner, a transfer; the entry says who and how much, and carries a rumour and (for the hero) a deed.</summary>
    private static void Pay(LeisureWorld w, Contest c, ulong winner, int day)
    {
        if (winner == NoOne || c.Paid) return;
        var esc = new PurseId(c.Escrow); long pot = w.Ledger.Balance(esc).Mites, paid = 0;
        c.Winner = winner;
        if (w.PurseOf(new EntityId(winner)) is { } to && pot > 0 && w.Ledger.Transfer(esc, to, new Coin(pot), TransferReason.ContractPay)) paid = pot;
        else if (pot > 0) w.Ledger.Transfer(esc, new PurseId(c.SourcePurse), new Coin(pot), TransferReason.ContractRefund);
        c.Paid = true; c.PaidMites = paid;
        w.Note(day * 86_400L + 18 * 3600, "contest_won", "ch_p8_contest_won", "ch_note_contest_final", CauseKind.Trade, [new EntityId(winner)],
            new Dictionary<string, string> { ["contest"] = N(c.Id), ["kind"] = KindName(c.Kind), ["settlement"] = w.PlaceName(c.Settlement), ["paid"] = N(paid), ["who"] = w.NameOf(new EntityId(winner)), ["hero"] = new EntityId(winner) == w.HeroId ? "1" : "0" },
            [ChronParam.Person("winner", new EntityId(winner)), ChronParam.TextKey("kind", "contest_kind_" + KindName(c.Kind)), ChronParam.Mites("purse", paid), ChronParam.Place("place", w.PlaceId(c.Settlement))]);
    }

    /// <summary>The fair day's hours: the announcement at hour 0, the draw at 8, the NPCs' play from 10, and the day's end at 20 (the hero's unfought rounds and bouts are settled for him).</summary>
    public static void OnHour(LeisureWorld w, ContestBook book, long hour)
    {
        int day = (int)(hour / 24), hod = (int)(hour % 24);
        if (hod == 0) Announce(w, book, day);
        foreach (var c in book.Contests.Values.Where(x => !x.Paid && !x.Cancelled && x.FairDay == day).OrderBy(x => x.Id).ToList())
        {
            if (hod == 8) Draw(w, book, c.Id, day);
            else if (hod is >= 10 and < 20) Play(w, book, c.Id, day, forfeit: false);
            else if (hod == 20) Play(w, book, c.Id, day, forfeit: true);
        }
    }

    /// <summary>A one-contest view of a book, so <see cref="Shoot"/> reads the same code for the hero's call and the NPCs' round.</summary>
    private static ContestBook ContestBookView(Contest c) { var b = new ContestBook(); b.Contests[c.Id] = c; return b; }
}
