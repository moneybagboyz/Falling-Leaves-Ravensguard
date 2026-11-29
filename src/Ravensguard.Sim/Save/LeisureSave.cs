using MessagePack;
using Ravensguard.Sim.Leisure;

namespace Ravensguard.Sim.Save;

/// <summary>
/// The optional "leisure" section (P8-LV-5, docs/specs/phase8/21-bees-contests-minstrels.md; no version bump, written only while one of the three books holds something, so a world that never ran them keeps its bytes):
/// the bee yards (hives, swarms, keepers, the year's tallies), the fair's contests and the minstrels. Rows are written in the books' own ascending order, so the bytes are deterministic. Ids that are unsigned in the sim
/// (people, the contests' winners) are written as their signed bits.
/// </summary>
[MessagePackObject]
public sealed class LeisureSave
{
    public const string SectionName = "leisure";

    // ---- bees
    [Key(0)] public int NextHive { get; set; } = 1;
    [Key(1)] public int NextSwarm { get; set; } = 1;
    [Key(2)] public int BeeRecruitedYear { get; set; } = -1;
    /// <summary>Per hive: id, keeper, place, has cell, x, y, z, strength, stores, born year, harvest year, state, origin, died year.</summary>
    [Key(3)] public long[][] Hives { get; set; } = [];
    /// <summary>Per swarm: id, place, from hive, day, last day, strength, state.</summary>
    [Key(4)] public long[][] Swarms { get; set; } = [];
    /// <summary>Per keeper: person, place, since year.</summary>
    [Key(5)] public long[][] Keepers { get; set; } = [];
    /// <summary>Per year: year, forage, hives, honey g, wax g, wintered, lost.</summary>
    [Key(6)] public long[][] Years { get; set; } = [];

    // ---- contests
    [Key(7)] public int ContestNextId { get; set; } = 1;
    [Key(8)] public int AnnouncedDay { get; set; } = -1;
    /// <summary>Per contest: id, kind, settlement, fair day, escrow, source purse, patron, purse, fee, flags (1 drawn, 2 cancelled, 4 paid), winner, paid mites.</summary>
    [Key(9)] public long[][] Contests { get; set; } = [];
    [Key(10)] public string[] ContestFairs { get; set; } = [];
    /// <summary>Per contest, parallel to <see cref="Contests"/>: the entrants.</summary>
    [Key(11)] public long[][] Entrants { get; set; } = [];
    /// <summary>Per contest: the archery scores, parallel to the entrants.</summary>
    [Key(12)] public int[][] Scores { get; set; } = [];
    /// <summary>Per contest: its bouts, five longs each (round, slot, a, b, winner).</summary>
    [Key(13)] public long[][] Bouts { get; set; } = [];

    // ---- minstrels
    [Key(14)] public int MinstrelRecruitedYear { get; set; } = -1;
    /// <summary>Per minstrel: person, home, kept by, kept since day, played, last played day, earned.</summary>
    [Key(15)] public long[][] Minstrels { get; set; } = [];
    [Key(16)] public string[] Instruments { get; set; } = [];

    public static LeisureSave Capture(LeisureBook b)
    {
        var bees = b.Bees; var cb = b.Contests; var ms = b.Minstrels;
        var cs = cb.Contests.Values.ToList();
        return new LeisureSave
        {
            NextHive = bees.NextHive, NextSwarm = bees.NextSwarm, BeeRecruitedYear = bees.RecruitedYear,
            Hives = [.. bees.Hives.Values.Select(h => new long[] { h.Id, (long)h.Keeper, h.Place, h.HasCell ? 1 : 0, h.X, h.Y, h.Z, h.StrengthPm, h.StoresG, h.BornYear, h.HarvestYear, (long)h.State, (long)h.Origin, h.DiedYear })],
            Swarms = [.. bees.Swarms.Values.Select(s => new long[] { s.Id, s.Place, s.FromHive, s.Day, s.LastDay, s.StrengthPm, s.State })],
            Keepers = [.. bees.Keepers.Values.Select(k => new long[] { (long)k.Person, k.Place, k.SinceYear })],
            Years = [.. bees.Years.Select(y => new long[] { y.Year, y.ForagePm, y.Hives, y.HoneyG, y.WaxG, y.Wintered, y.Lost })],
            ContestNextId = cb.NextId, AnnouncedDay = cb.AnnouncedDay,
            Contests = [.. cs.Select(c => new long[] { c.Id, (long)c.Kind, c.Settlement, c.FairDay, c.Escrow, c.SourcePurse, (long)c.Patron, c.PurseMites, c.Fee, (c.Drawn ? 1 : 0) | (c.Cancelled ? 2 : 0) | (c.Paid ? 4 : 0), (long)c.Winner, c.PaidMites })],
            ContestFairs = [.. cs.Select(c => c.Fair)],
            Entrants = [.. cs.Select(c => c.Entrants.Select(e => (long)e).ToArray())],
            Scores = [.. cs.Select(c => c.Scores.ToArray())],
            Bouts = [.. cs.Select(c => c.Bouts.SelectMany(x => new long[] { x.Round, x.Slot, (long)x.A, (long)x.B, (long)x.Winner }).ToArray())],
            MinstrelRecruitedYear = ms.RecruitedYear,
            Minstrels = [.. ms.Rows.Values.Select(m => new long[] { (long)m.Person, m.Home, m.KeptBy, m.KeptSinceDay, m.Played, m.LastPlayedDay, m.EarnedMites })],
            Instruments = [.. ms.Rows.Values.Select(m => m.Instrument)],
        };
    }

    public LeisureBook Restore()
    {
        if (Contests.Length != ContestFairs.Length || Contests.Length != Entrants.Length || Contests.Length != Scores.Length || Contests.Length != Bouts.Length || Minstrels.Length != Instruments.Length)
            throw new SaveException("Corrupt 'leisure' section in save.");
        var book = new LeisureBook();
        var bees = book.Bees; bees.NextHive = NextHive; bees.NextSwarm = NextSwarm; bees.RecruitedYear = BeeRecruitedYear;
        foreach (var v in Hives)
            bees.Hives[(int)v[0]] = new Hive { Id = (int)v[0], Keeper = (ulong)v[1], Place = (int)v[2], HasCell = v[3] != 0, X = (int)v[4], Y = (int)v[5], Z = (int)v[6], StrengthPm = (int)v[7], StoresG = v[8], BornYear = (int)v[9], HarvestYear = (int)v[10], State = (HiveState)v[11], Origin = (HiveOrigin)v[12], DiedYear = (int)v[13] };
        foreach (var v in Swarms) bees.Swarms[(int)v[0]] = new Swarm { Id = (int)v[0], Place = (int)v[1], FromHive = (int)v[2], Day = (int)v[3], LastDay = (int)v[4], StrengthPm = (int)v[5], State = (byte)v[6] };
        foreach (var v in Keepers) bees.Keepers[(ulong)v[0]] = new Keeper { Person = (ulong)v[0], Place = (int)v[1], SinceYear = (int)v[2] };
        foreach (var v in Years) bees.Years.Add(new HoneyYear { Year = (int)v[0], ForagePm = (int)v[1], Hives = (int)v[2], HoneyG = v[3], WaxG = v[4], Wintered = (int)v[5], Lost = (int)v[6] });
        var cb = book.Contests; cb.NextId = ContestNextId; cb.AnnouncedDay = AnnouncedDay;
        for (int i = 0; i < Contests.Length; i++)
        {
            var v = Contests[i];
            var c = new Contest { Id = (int)v[0], Kind = (ContestKind)v[1], Settlement = (int)v[2], FairDay = (int)v[3], Escrow = (int)v[4], SourcePurse = (int)v[5], Patron = (ulong)v[6], PurseMites = v[7], Fee = v[8], Drawn = (v[9] & 1) != 0, Cancelled = (v[9] & 2) != 0, Paid = (v[9] & 4) != 0, Winner = (ulong)v[10], PaidMites = v[11], Fair = ContestFairs[i] };
            foreach (long e in Entrants[i]) c.Entrants.Add((ulong)e);
            c.Scores.AddRange(Scores[i]);
            var bo = Bouts[i]; if (bo.Length % 5 != 0) throw new SaveException("Corrupt 'leisure' section in save.");
            for (int k = 0; k < bo.Length; k += 5) c.Bouts.Add(new ContestBout { Round = (int)bo[k], Slot = (int)bo[k + 1], A = (ulong)bo[k + 2], B = (ulong)bo[k + 3], Winner = (ulong)bo[k + 4] });
            cb.Contests[c.Id] = c;
        }
        var ms = book.Minstrels; ms.RecruitedYear = MinstrelRecruitedYear;
        for (int i = 0; i < Minstrels.Length; i++)
        {
            var v = Minstrels[i];
            ms.Rows[(ulong)v[0]] = new Minstrel { Person = (ulong)v[0], Home = (int)v[1], KeptBy = (int)v[2], KeptSinceDay = (int)v[3], Played = (int)v[4], LastPlayedDay = (int)v[5], EarnedMites = v[6], Instrument = Instruments[i] };
        }
        return book;
    }
}
