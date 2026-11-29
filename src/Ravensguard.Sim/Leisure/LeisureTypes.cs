using Ravensguard.Sim.Core;

namespace Ravensguard.Sim.Leisure;

/// <summary>Whether a hive is alive. Append only: saved as a byte.</summary>
public enum HiveState : byte { Active, Dead }

/// <summary>How a colony came to a keeper. Append only: saved as a byte.</summary>
public enum HiveOrigin : byte { Seeded, Caught, Bought, Split }

/// <summary>
/// One colony of bees in one skep (P8-LV-5, docs/specs/phase8/21-bees-contests-minstrels.md section 2): who keeps it, where, the cell of the skep piece it stands in (a hive of the hero's has one; an NPC's has none
/// and cannot burn with a piece), its strength in permille of a full colony, and the honey it holds in grams. <see cref="HarvestYear"/> is the last year its keeper took from it.
/// </summary>
public sealed class Hive
{
    public int Id;
    public ulong Keeper;
    public int Place;
    public bool HasCell;
    public int X, Y, Z;
    public int StrengthPm;
    public long StoresG;
    public int BornYear, HarvestYear = -1;
    public HiveState State;
    public HiveOrigin Origin;
    public int DiedYear = -1;
}

/// <summary>A swarm on the wing: cast from a hive of a place in the spring, caught by anyone (the keepers of the place, the hero) until <see cref="LastDay"/>, then lost.</summary>
public sealed class Swarm
{
    public int Id, Place, FromHive;
    public int Day, LastDay;
    public int StrengthPm;
    /// <summary>0 on the wing, 1 caught, 2 lost.</summary>
    public byte State;
}

/// <summary>A household's person who keeps bees as a side calling (not an occupation: the job on the person row is unchanged).</summary>
public sealed class Keeper
{
    public ulong Person;
    public int Place;
    public int SinceYear;
}

/// <summary>What the bee yards of the region did in one year (kept for the chronicle and the tests): forage, the total taken and how many colonies wintered or were lost.</summary>
public sealed class HoneyYear
{
    public int Year, ForagePm, Hives;
    public long HoneyG, WaxG;
    public int Wintered, Lost;
}

/// <summary>The bees (spec 2): hives, swarms, keepers and the year's tallies. Saved in the "leisure" section.</summary>
public sealed class BeeBook
{
    public SortedDictionary<int, Hive> Hives { get; } = [];
    public SortedDictionary<int, Swarm> Swarms { get; } = [];
    public SortedDictionary<ulong, Keeper> Keepers { get; } = [];
    public List<HoneyYear> Years { get; } = [];
    public int NextHive = 1, NextSwarm = 1;
    /// <summary>The year whose day-3 recruitment has run (so a load never recruits twice).</summary>
    public int RecruitedYear = -1;

    public bool IsEmpty => Hives.Count == 0 && Swarms.Count == 0 && Keepers.Count == 0 && Years.Count == 0 && NextHive == 1 && NextSwarm == 1 && RecruitedYear < 0;
    public IEnumerable<Hive> Live => Hives.Values.Where(h => h.State == HiveState.Active);
    public IEnumerable<Hive> LiveOf(ulong keeper) => Hives.Values.Where(h => h.State == HiveState.Active && h.Keeper == keeper);
    public HoneyYear? YearOf(int year) => Years.FirstOrDefault(y => y.Year == year);

    public void Hash(Action<long> L)
    {
        L(NextHive); L(NextSwarm); L(RecruitedYear);
        L(Hives.Count); foreach (var h in Hives.Values) { L(h.Id); L((long)h.Keeper); L(h.Place); L(h.HasCell ? 1 : 0); L(h.X); L(h.Y); L(h.Z); L(h.StrengthPm); L(h.StoresG); L(h.BornYear); L(h.HarvestYear); L((long)h.State); L((long)h.Origin); L(h.DiedYear); }
        L(Swarms.Count); foreach (var s in Swarms.Values) { L(s.Id); L(s.Place); L(s.FromHive); L(s.Day); L(s.LastDay); L(s.StrengthPm); L(s.State); }
        L(Keepers.Count); foreach (var k in Keepers.Values) { L((long)k.Person); L(k.Place); L(k.SinceYear); }
        L(Years.Count); foreach (var y in Years) { L(y.Year); L(y.ForagePm); L(y.Hives); L(y.HoneyG); L(y.WaxG); L(y.Wintered); L(y.Lost); }
    }
}

/// <summary>What a contest tests. Append only: saved as a byte.</summary>
public enum ContestKind : byte { Archery, Wrestling }

/// <summary>One bout of a wrestling bracket (as the tournament's): the round, the slot, the two people (<see cref="Contests.NoOne"/> a bye) and the winner.</summary>
public struct ContestBout
{
    public int Round, Slot;
    public ulong A, B, Winner;
}

/// <summary>
/// A contest at a fair (spec 3): where and when, the escrow chest that holds the purse and the fees, who put the purse up (a fief treasury or a patron), the entrants in id order, the archery scores or
/// the wrestling bracket, and how it ended. The coin is in the ledger's escrow chest; nothing here holds money.
/// </summary>
public sealed class Contest
{
    public int Id;
    public ContestKind Kind;
    public int Settlement;
    public string Fair = "";
    public int FairDay;
    public int Escrow = -1, SourcePurse = -1;
    /// <summary>The person who put up the purse when it was not the fief's treasury (none: the treasury).</summary>
    public ulong Patron;
    public long PurseMites, Fee;
    public List<ulong> Entrants { get; } = [];
    /// <summary>Archery: each entrant's total (parallel to <see cref="Entrants"/>), -1 not yet shot.</summary>
    public List<int> Scores { get; } = [];
    /// <summary>Wrestling: the bracket.</summary>
    public List<ContestBout> Bouts { get; } = [];
    public bool Drawn, Cancelled, Paid;
    public ulong Winner = Contests.NoOne;
    public long PaidMites;
}

/// <summary>The contests (spec 3): every contest and the next id. Saved in the "leisure" section.</summary>
public sealed class ContestBook
{
    public SortedDictionary<int, Contest> Contests { get; } = [];
    public int NextId = 1;
    /// <summary>The last announcement day run, so a load never announces twice.</summary>
    public int AnnouncedDay = -1;

    public bool IsEmpty => Contests.Count == 0 && NextId == 1 && AnnouncedDay < 0;

    public void Hash(Action<long> L)
    {
        L(NextId); L(AnnouncedDay); L(Contests.Count);
        foreach (var c in Contests.Values)
        {
            L(c.Id); L((long)c.Kind); L(c.Settlement); L(c.FairDay); L(c.Escrow); L(c.SourcePurse); L((long)c.Patron); L(c.PurseMites); L(c.Fee); L(c.PaidMites); L((long)c.Winner);
            L((c.Drawn ? 1 : 0) | (c.Cancelled ? 2 : 0) | (c.Paid ? 4 : 0));
            L(c.Entrants.Count); foreach (ulong e in c.Entrants) L((long)e);
            L(c.Scores.Count); foreach (int s in c.Scores) L(s);
            L(c.Bouts.Count); foreach (var b in c.Bouts) { L(b.Round); L(b.Slot); L((long)b.A); L((long)b.B); L((long)b.Winner); }
        }
    }
}

/// <summary>A person who plays for his living (spec 4): the instrument he plays (a good name; the hero's is read from his pack), the settlement he lives in, where a lord keeps him, and the tally of his playing.</summary>
public sealed class Minstrel
{
    public ulong Person;
    public int Home;
    public string Instrument = "fiddle";
    /// <summary>The fief whose hall keeps him (-1: nobody).</summary>
    public int KeptBy = -1;
    public int KeptSinceDay;
    public int Played, LastPlayedDay = -1;
    public long EarnedMites;
}

/// <summary>The minstrels (spec 4): each person who plays, in id order. Saved in the "leisure" section.</summary>
public sealed class MinstrelBook
{
    public SortedDictionary<ulong, Minstrel> Rows { get; } = [];
    public int RecruitedYear = -1;
    public bool IsEmpty => Rows.Count == 0 && RecruitedYear < 0;

    public void Hash(Action<long> L)
    {
        L(RecruitedYear); L(Rows.Count);
        foreach (var m in Rows.Values) { L((long)m.Person); L(m.Home); L(m.KeptBy); L(m.KeptSinceDay); L(m.Played); L(m.LastPlayedDay); L(m.EarnedMites); L(m.Instrument switch { "fiddle" => 1, "lute" => 2, "harp" => 3, _ => 0 }); }
    }
}

/// <summary>The leisure systems' books (bees, contests, minstrels), saved as one optional "leisure" section that is written only while one of them holds something.</summary>
public sealed class LeisureBook
{
    public BeeBook Bees { get; set; } = new();
    public ContestBook Contests { get; set; } = new();
    public MinstrelBook Minstrels { get; set; } = new();
    public bool IsEmpty => Bees.IsEmpty && Contests.IsEmpty && Minstrels.IsEmpty;

    public long Hash()
    {
        long h = 1469598103934665603L;
        void L(long v) { h = unchecked((h ^ v) * 1099511628211L); }
        Bees.Hash(L); Contests.Hash(L); Minstrels.Hash(L);
        return h;
    }
}
