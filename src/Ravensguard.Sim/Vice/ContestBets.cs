using Ravensguard.Sim.Core;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.Save;

namespace Ravensguard.Sim.Vice;

/// <summary>
/// Betting on the fair's contests (P8-CL-2; P8-LV-5 left the hooks, P8-LV-3 the pools): the leisure world's four contest hooks drive one <see cref="Pool"/> of kind <see cref="PoolKind.Contest"/> for each contest.
/// <b>Announced:</b> the pool opens with its own purse and no stakes. <b>Drawn</b> (the fair day, hour 8): <see cref="Contests.OddsPm"/> is read once and kept in the pool; the townsfolk lay stakes on the runners by those
/// odds; the hero may bet (the <c>vc:bet</c> command, side = the entrant's index) until <see cref="CloseHour"/> of the fair day, when the NPCs begin to play. <b>Settled:</b> the winner's index is the side that
/// won; the duty goes to the town's treasury and the rest is shared among the winning stakes by weight, a stake's size over its runner's odds (<see cref="Pool.WeightOf"/>), so a long shot pays more for the mite than a
/// favourite does. <b>Cancelled</b> (a field of fewer than two): every stake goes back. Every move is a ledger transfer; nothing is made or burned. A world with no vice book (a bare test rig) takes no bets and nothing
/// here runs; a world whose contests nobody bets on moves only the townsfolk's stakes.
/// </summary>
public static class ContestBets
{
    /// <summary>Bets close when the play begins (the contests' NPC round starts at hour 10); a pool no hook ever settled is given back this many days after it opened (the fair is 7 days after the announcement).</summary>
    public const int CloseHour = 10, StaleDays = 60;

    private static Pool? PoolFor(WorldState st, int contest) => st.Vice is { } b ? ViceEngine.FindPool(b, PoolKind.Contest, contest, 0, 0) : null;

    public static void Opened(WorldState st, Contest c, int day)
    {
        if (st.Vice is not { } b || st.HomeRecords is not { } rec) return;
        ViceEngine.OpenContestPool(rec.Sim, b, c.Id, c.Settlement, day);
    }

    public static void Drawn(WorldState st, Contest c, IReadOnlyList<(ulong Person, int Pm)> odds, int day)
    {
        if (st.Vice is not { } b || st.HomeRecords is not { } rec || PoolFor(st, c.Id) is not { Settled: false } p || p.Odds.Count > 0) return;
        var byPerson = odds.ToDictionary(o => o.Person, o => o.Pm);
        ViceEngine.DrawContestPool(rec.Sim, rec.Economy, b, p, [.. c.Entrants.Select(e => byPerson.GetValueOrDefault(e, 1))], day);
    }

    public static void Settled(WorldState st, Contest c, int day)
    {
        if (st.Vice is not { } b || st.HomeRecords is not { } rec || PoolFor(st, c.Id) is not { Settled: false } p) return;
        ViceEngine.Settle(rec.Sim, rec.Economy, b, p, c.Entrants.IndexOf(c.Winner), day);
    }

    public static void Cancelled(WorldState st, Contest c, int day)
    {
        if (st.Vice is not { } b || st.HomeRecords is not { } rec || PoolFor(st, c.Id) is not { Settled: false } p) return;
        ViceEngine.Settle(rec.Sim, rec.Economy, b, p, -1, day);
    }

    /// <summary>The pool of a contest for the screens (null when the world has no vice book or the contest no pool).</summary>
    public static ContestPoolInfo? Info(WorldState st, int contest)
    {
        if (PoolFor(st, contest) is not { } p) return null;
        var hero = st.Party?.Hero ?? EntityId.None; int n = p.Odds.Count;
        var staked = new long[n]; var mine = new long[n]; var weight = new long[n];
        foreach (var s in p.Stakes)
        {
            if (s.Side >= n) continue;
            staked[s.Side] += s.Mites; weight[s.Side] += p.WeightOf(s);
            if (s.PurseKind == (byte)PurseKind.Person && s.Bettor == hero.Value) mine[s.Side] += s.Mites;
        }
        return new ContestPoolInfo(p.Id, n > 0 && !p.Settled, p.Odds, staked, mine, weight);
    }
}
