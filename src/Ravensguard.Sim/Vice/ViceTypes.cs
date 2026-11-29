using Ravensguard.Sim.Contracts;
using Ravensguard.Sim.Core;
using Ravensguard.Sim.Law;

namespace Ravensguard.Sim.Vice;

/// <summary>The two vices of P8-LV-3 (gambling and the stews): a gaming house, and the baths.</summary>
public enum ViceKind : byte { Gaming, Stews }

/// <summary>What the law of a place says of a vice: <see cref="Free"/> (nobody asks), <see cref="Licensed"/> (a licence each season) or <see cref="Banned"/>. Ordered by severity.</summary>
public enum ViceStance : byte { Free, Licensed, Banned }

/// <summary>The faith's view of the vices (<c>vice_view</c> of its doctrine).</summary>
public enum ViceView : byte { Accept, Frown, Condemn }

/// <summary>A gaming house or the baths: one row for each business of a vice kind (keyed by the business id). Saved in the "vice" section.</summary>
public sealed class HouseRow
{
    public ulong Business;
    public ViceKind Kind;
    public int Settlement;
    /// <summary>The season (game day / 15) the licence was paid for; -1 never.</summary>
    public int LicenceSeason = -1;
    public int Raids;
    /// <summary>Cases of the flux among its patrons in the current window, and the day the window opened (a month).</summary>
    public int Sick, SickSince = -1;
    public long TakingsSeason, TakingsTotal;
    public int OpenedDay;
    public bool Hero;
}

/// <summary>One stake in a betting pool: whose purse (kind and id), which side (0 or 1), how many mites.</summary>
public readonly record struct Stake(byte PurseKind, ulong Bettor, byte Side, long Mites);

/// <summary>What a pool is a bet on.</summary>
public enum PoolKind : byte { Bout, Pit, Contest }

/// <summary>
/// A betting pool (parimutuel): the stakes sit in the pool's own purse until the contest is decided, then the winners share the pool less the betting duty, or every stake is given back when nobody backed the winner or the
/// contest is called off. <see cref="Ref"/> is the tournament, the pit or the registering part's own id; <see cref="Round"/> and <see cref="Slot"/> name a bout.
/// </summary>
public sealed class Pool
{
    public int Id;
    public PoolKind Kind;
    public int Ref, Round, Slot, Settlement;
    /// <summary>The two sides' ids (persons for a bout, the pit's birds' owners, anything for a contest) and their ratings (a side's weight with the townsfolk).</summary>
    public ulong SideA, SideB;
    public int RatingA = 1, RatingB = 1;
    public int PurseIndex = -1;
    public int OpenedDay;
    public bool Settled;
    public List<Stake> Stakes = [];
    /// <summary>
    /// A contest pool only (P8-CL-2): each entrant's chance in permille as <see cref="Leisure.Contests.OddsPm"/> read it when the field was drawn, in the order of the contest's entrants (a stake's <c>Side</c> is the index). Empty
    /// while the pool is not open for bets, and always for a bout or a pit.
    /// </summary>
    public List<int> Odds = [];
    /// <summary>What a stake weighs in the share of the winners: its size, or for a contest pool its size over its entrant's chance (a long shot that wins pays more for the mite than a favourite does).</summary>
    public long WeightOf(Stake s) => Odds.Count > s.Side && Odds[s.Side] > 0 ? s.Mites * 1_000_000 / Odds[s.Side] : s.Mites;
    public long Total() { long t = 0; foreach (var s in Stakes) t += s.Mites; return t; }
}

/// <summary>A cockfight pit: two birds of a strength each, held on a season's first day and fought at hour 18. The pool is the bets.</summary>
public sealed class Pit
{
    public int Id, Settlement, Day, PoolId;
    public int StrengthA, StrengthB;
    public bool Done;
    public int Winner = -1;
}

/// <summary>
/// The vice book: the houses, the fiefs' laws where they differ from their culture's, the pools and pits, and a few counters. Installed in the home sim's services by <see cref="ViceWiring"/>; saved (the "vice" section) only
/// while it holds something. The delegates below are wired at attach time and never saved: a world with none (a bare test) has no law, no tournaments and no crimes to commit, and the system skips what needs them.
/// </summary>
public sealed class ViceBook
{
    public readonly SortedDictionary<ulong, HouseRow> Houses = [];
    /// <summary>A fief's own law of a vice (a hero lord's order): (fief, kind) to a <see cref="ViceStance"/>.</summary>
    public readonly SortedDictionary<(int Fief, byte Kind), byte> Stances = new(Comparer<(int Fief, byte Kind)>.Create((a, b) => a.Fief != b.Fief ? a.Fief.CompareTo(b.Fief) : a.Kind.CompareTo(b.Kind)));
    public readonly SortedDictionary<int, Pool> Pools = [];
    public readonly SortedDictionary<int, Pit> Pits = [];
    public int NextPool = 1, NextPit = 1;
    /// <summary>The hero's games played, mites won and lost at the tables, cheats tried and cheats seen.</summary>
    public int HeroGames, HeroCheats, HeroCaught;
    public long HeroWon, HeroLost;
    public long RakeTotal, LicenceTotal;
    public int LastDay = -1;

    public bool IsEmpty => Houses.Count == 0 && Stances.Count == 0 && Pools.Count == 0 && Pits.Count == 0 && NextPool == 1 && NextPit == 1 && HeroGames == 0 && HeroCheats == 0 && RakeTotal == 0 && LicenceTotal == 0;

    // ---- wired at attach time (never saved)
    /// <summary>Whether the towns open houses and hold pits at a season's start (on in the game; a test rig whose numbers are pinned to a quiet town switches it off, as it does the prospectors).</summary>
    public bool Npc = true;
    /// <summary>The chance (permille) of the flux for a patron of the baths, and with a physician in town: tuning a test may raise.</summary>
    public int IllPm = ViceEngine.IllPm, IllPhysicianPm = ViceEngine.IllPhysicianPm;
    /// <summary>The law of a vice by continent culture index (the culture row), and whether that culture's faith condemns it.</summary>
    public ViceStance[] CultureGaming = [], CultureStews = [];
    public ViceView[] CultureView = [];
    /// <summary>The tournaments of the fairs (null: none), for bouts to bet on.</summary>
    public Func<ContractBook?> Contracts = () => null;
    /// <summary>The law's world and crime book for committing a crime (a seen cheat, a raid on an unlicensed house); null: crimes are not written.</summary>
    public Func<LawWorld?> LawFactory = () => null;
    public Func<CrimeBook?> Crimes = () => null;
    /// <summary>The hero's person id (EntityId.None when there is none); a house he owns is his.</summary>
    public Func<EntityId> Hero = () => EntityId.None;
    /// <summary>Whether a business belongs to the hero.</summary>
    public Func<ulong, bool> HeroOwns = _ => false;
    /// <summary>A rating of a person for a contest's odds (0 when nothing is known).</summary>
    public Func<ulong, int> RatingOf = _ => 1;

    public HouseRow? HouseOf(EntityId business) => Houses.GetValueOrDefault(business.Value);

    /// <summary>A digest of what is saved, for the trails.</summary>
    public ulong Hash()
    {
        ulong h = 0xCBF29CE484222325UL;
        void M(ulong v) { h = (h ^ v) * 0x100000001B3UL; }
        foreach (var (id, r) in Houses) { M(id); M((ulong)r.Kind); M((ulong)(uint)r.Settlement); M((ulong)(uint)r.LicenceSeason); M((ulong)(uint)r.Raids); M((ulong)(uint)r.Sick); M((ulong)r.TakingsTotal); M(r.Hero ? 1UL : 0); }
        foreach (var ((f, k), v) in Stances) { M((ulong)(uint)f); M(k); M(v); }
        foreach (var p in Pools.Values) { M((ulong)(uint)p.Id); M((ulong)p.Kind); M(p.SideA); M(p.SideB); M(p.Settled ? 1UL : 0); foreach (var s in p.Stakes) { M(s.Bettor); M((ulong)s.Mites); M(s.Side); } foreach (int o in p.Odds) M((ulong)(uint)o); }
        foreach (var p in Pits.Values) { M((ulong)(uint)p.Id); M((ulong)(uint)p.StrengthA); M((ulong)(uint)p.StrengthB); M(p.Done ? 1UL : 0); }
        M((ulong)(uint)HeroGames); M((ulong)HeroWon); M((ulong)HeroLost); M((ulong)RakeTotal); M((ulong)LicenceTotal);
        return h;
    }
}
