using System.Security.Cryptography;
using System.Text;
using Ravensguard.Content;
using Ravensguard.Sim.Armies;
using Ravensguard.Sim.Battle;
using Ravensguard.Sim.Combat.Abstract;
using Ravensguard.Sim.Combat.Morale;
using Ravensguard.Sim.Combat.Watch;
using Ravensguard.Sim.Combat.Melee2;
using Ravensguard.Sim.Combat.Wounds;
using Ravensguard.Sim.Contracts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Lighting;
using Ravensguard.Sim.Save;
using Ravensguard.Sim.Soldiers;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>
/// P8-CL-4: the three scenes of OV-8's war trail that P8-PF-3 left out of <see cref="Phase7Trail"/>, built from production code only (no test rig). <b>The mercenary contract</b> (<see cref="Hire"/>): the hero hires one of the world's seeded
/// companies for <see cref="ContractDays"/> days through <see cref="MercCompanies.Hire"/>, the advance leaves his purse for the contract's escrow, the runtime's own daily pass pays the company and its men and settles the service. <b>The night attack</b>
/// (<see cref="OpenNight"/>): at <see cref="NightHour"/> of day <see cref="NightDay"/> raiders come on the company's camp; <see cref="LightModel"/> says it is night (the scene fails if it is not), <see cref="CampAlarm"/> wakes the camp by the night's 60 m
/// sight, and the company's men, as they wake, fight the raiders in a live <see cref="BattleBubble"/> that opens after dusk (the wounds are the world ledger's, as in a real fight). <b>The mid-battle save</b> is the trail's own (<see cref="Phase7Trail.Run"/>
/// with <c>saveMidBattle</c>): the world is saved with the battle in its sections, loaded into a fresh runtime, and the battle goes on from the loaded copy; the trail hash must equal the straight run's.
/// </summary>
public static class Phase7War
{
    public const int ContractDays = 15, NightDay = 3, NightHour = 22, MidSteps = 300, MaxSteps = 40_000, LatitudeTenths = 480;

    /// <summary>Hires the lowest-numbered idle company of the world's book for <see cref="ContractDays"/> days at the hero's cost; the line says how it went. Null when no company was free to hire.</summary>
    public static MercCompany? Hire(WorldState st, ContentDatabase db, PurseId heroPurse, long hour, List<string> lines)
    {
        var sw = SoldierWiring.For(st, db);
        var co = sw.Book.Companies.Values.OrderBy(c => c.Id).FirstOrDefault(c => !c.Hired && c.Members.Count >= MercCompanies.MinMen);
        if (co == null) { lines.Add("mercenary: no company"); return null; }
        var w = ContractWiring.From(st, db); var book = st.Contracts ?? new ContractBook();
        var hero = st.Party!.Hero;
        var r = MercCompanies.Hire(w, book, sw, co.Id, hero, (long)hero.Value, heroPurse, co.Settlement, ContractDays, false, (int)(hour / 24));
        if (r == HireResult.Hired) st.Contracts = book;
        lines.Add($"mercenary: {r} {co.Members.Count} men for {ContractDays} days, advance {(book.Get(co.ContractId)?.PayMites ?? 0)}");
        return r == HireResult.Hired ? co : null;
    }

    /// <summary>The company's contract and purse as the trail ends: the state of its contract, its escrow and how often it has kept a service.</summary>
    public static string Settled(WorldState st, MercCompany co, int contractId)
    {
        var k = st.Contracts?.Get(contractId);
        long escrow = k != null && k.Escrow >= 0 ? st.Economy!.Ledger.Balance(new PurseId(k.Escrow)).Mites : -1;
        return $"mercenary settled: contract {(k == null ? "none" : k.State.ToString())} escrow {escrow} hired {co.Hired} kept {co.Kept} reputation {co.Reputation} conserved {st.Economy!.Ledger.Audit().IsConserved}";
    }

    /// <summary>One live step of the battle with the world's wound books at the fight's second (the live tier's step).</summary>
    public static void Step(WoundLedger l, BattleBubble b) { lock (l.Sync) { l.AdvanceTo(b.W.GameSec); b.StepShared(); } }

    /// <summary>
    /// The night attack: raiders come on the hired company's camp at <see cref="NightHour"/>. The light there is checked against the sim's own model (the phase must be night), the alarm rule wakes the camp, and the bubble opens at the second the last
    /// sleeper woke, company against raiders, the company's men with their own people ids so their wounds are the world's. Lines go to <paramref name="lines"/>.
    /// </summary>
    public static BattleBubble OpenNight(WorldState st, ContentDatabase db, MercCompany co, long hour, List<string> lines)
    {
        var amb = LightModel.AmbientAt(GameTime.FromGameHours(hour), LatitudeTenths);
        if (amb.Phase != DayPhase.Night) throw new InvalidOperationException($"the night attack is at {hour % 24}:00, which the light model calls {amb.Phase}");
        int men = co.Members.Count; ulong seed = st.Seed ^ DetRng.Mix((ulong)co.Id * 7919UL + (ulong)hour);
        var plan = CampPlan.For(seed, (int)co.Id, 1, men, 0);
        int watch = CampPlan.WatchOf((int)(hour % 24)); var sentries = CampPlan.SentryRanks(men, NightDay, watch);
        var (sx, sy) = plan.SentryAt(0, sentries.Length);
        long sight = hour * 3600 + 600;
        var alarm = CampAlarm.Run(plan, men, sentries, seed, (ulong)co.Id, (sx, sy - 30_000), sight);
        lines.Add($"night attack: hour {hour % 24}, light {amb.Phase} (sun {amb.Sun}, moon {amb.Moon}), watch {watch}, {sentries.Length} sentries, alarm {(alarm.Raised ? "raised" : "not raised")}, {alarm.Woken} of {alarm.Asleep} woken, last at +{alarm.LastWakeSec - sight} s");
        long openSec = Math.Max(sight, alarm.LastWakeSec);
        var fc = new AbstractBattleService(db).Fight;
        var soldier = FightSetup.KitDef(fc, "soldier", "soldier"); var raider = FightSetup.KitDef(fc, "bandit_light", "bandit_light");
        var mine = new BattleSideSpec { Team = 0, Realm = 1, Commander = co.Captain, HostId = (ulong)co.Id, Kind = SideKind.Army };
        var theirs = new BattleSideSpec { Team = 1, Realm = 2, Commander = 0x5000_0001, HostId = 0x5000_0002, Kind = SideKind.Army };
        void Fill(BattleSideSpec side, int n, Func<int, FighterKit> kit)
        {
            for (int i = 0; i < n; i += 20)
            {
                var u = new BattleUnit { Kind = FormationKind.Infantry, Shape = Formation.Line, Ranks = 3, Officers = [0] };
                for (int k = i; k < Math.Min(n, i + 20); k++) u.Soldiers.Add(kit(k));
                side.Units.Add(u);
            }
        }
        Fill(mine, men, k => FightSetup.Roll(fc, soldier, seed, co.Members[k], "", 0, 0, 0, FightMath.One, 0) with { Stance = "balanced" });
        int raiders = Math.Max(20, men * 2 / 3);
        Fill(theirs, raiders, k => FightSetup.Roll(fc, raider, seed, 0x5000_0100UL + (ulong)k, "", 1, 0, 0, -FightMath.One, 0) with { Person = 0, Stance = "balanced" });
        var ledger = st.Wounds ??= new WoundLedger(st.Seed, openSec);
        var op = new BattleOpening
        {
            Id = 0x7C0_0000UL + (ulong)co.Id, Seed = seed, GameSec = openSec, CapTotal = 200, GapMm = 60_000, OriginMm = (400_000_000, 300_000_000), Ledger = ledger,
            CauseKind = CauseKind.Raid, CauseNoteKey = "ch_note_am_night_attack",
        };
        op.Sides.Add(mine); op.Sides.Add(theirs);
        lines.Add($"night battle: {men} of the company against {raiders} raiders, opens {openSec / 3600 % 24:00}:{openSec % 3600 / 60:00}");
        return BattleBubble.Open(fc, op);
    }

    /// <summary>The battle's end as a line: who won, what each side lost and the fight world's hash.</summary>
    public static string Ended(BattleBubble b)
    {
        var r = b.Result!;
        return $"night battle ended: winner {r.WinnerTeam} {r.OutcomeKey}, ticks {r.Ticks}, sides " + string.Join("; ", r.Sides.Select(s => $"{s.Men} men {s.Lost} lost {s.Standing} standing {s.Waves} waves")) + $", world {b.W.Hash():X}";
    }

    /// <summary>The war scenes' one hash: the lines in order.</summary>
    public static string Hash(IEnumerable<string> lines) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines))))[..16];
}
