using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>A shop or tavern as the leisure systems see it: who owns it, its purse and its store, and how many hands it keeps.</summary>
public readonly record struct Shop(EntityId Owner, PurseId Purse, Store Store, int Staff);

/// <summary>The fair that comes next (spec 3): its id, the days until it begins (0 today) and the contests it holds.</summary>
public readonly record struct NextFairInfo(string Fair, int DaysUntil, IReadOnlyList<string> Contests);

/// <summary>
/// What the bees, the contests and the minstrels read and write (docs/specs/phase8/21-bees-contests-minstrels.md), gathered so a test builds a village by hand and the runtime builds it from the world state
/// (<see cref="LeisureWiring"/>), as the contracts do. Every hook is optional: one that is unset does nothing.
/// </summary>
public sealed class LeisureWorld
{
    public required Chronicle Chronicle { get; init; }
    public required IdAllocator Ids { get; init; }
    public required Ledger Ledger { get; init; }
    public required PersonTable People { get; init; }
    public required GoodCatalog Goods { get; init; }
    public required SkillBook Skills { get; init; }
    public string[] SettlementNames { get; init; } = [];
    public EntityId[] SettlementIds { get; init; } = [];
    public ulong Seed { get; init; }
    public EntityId HeroId { get; init; } = EntityId.None;

    // ---- money and goods
    /// <summary>A person's own purse (the hero's, else the household's).</summary>
    public Func<EntityId, PurseId?> PurseOf { get; init; } = _ => null;
    /// <summary>A person's goods (the hero's pack, else the household's store).</summary>
    public Func<EntityId, Store?> StoreOf { get; init; } = _ => null;
    /// <summary>The treasury of the fief a settlement belongs to.</summary>
    public Func<int, PurseId?> TreasuryOf { get; init; } = _ => null;
    /// <summary>The living adults of a settlement (16 and over), ascending id.</summary>
    public Func<int, IReadOnlyList<EntityId>> Adults { get; init; } = _ => [];
    /// <summary>The settlement a person lives in, -1 when unknown.</summary>
    public Func<EntityId, int> PlaceOf { get; init; } = _ => -1;
    /// <summary>The age of a person in years on a day.</summary>
    public Func<EntityId, int, int> AgeOf { get; init; } = (_, _) => 30;
    /// <summary>The businesses of a settlement with a candle table (chandlers), in id order.</summary>
    public Func<int, IReadOnlyList<Shop>> Chandlers { get; init; } = _ => [];
    /// <summary>The taverns of a settlement, in id order.</summary>
    public Func<int, IReadOnlyList<Shop>> Taverns { get; init; } = _ => [];
    /// <summary>The settlements in order (the count; the names are for the chronicle).</summary>
    public int SettlementCount => Math.Max(SettlementNames.Length, SettlementIds.Length);
    /// <summary>The population of a settlement (for how many keepers and minstrels it holds).</summary>
    public Func<int, int> PopulationOf { get; init; } = _ => 0;
    /// <summary>The fief a settlement belongs to, -1 none.</summary>
    public Func<int, int> FiefOf { get; init; } = _ => -1;
    /// <summary>The treasury of a fief.</summary>
    public Func<int, PurseId?> FiefTreasury { get; init; } = _ => null;
    /// <summary>The metres between two settlements.</summary>
    public Func<int, int, long> DistanceM { get; init; } = (a, b) => a == b ? 0 : 5_000;

    // ---- weather (spec 2): the mean temperature in whole degrees and the rain in tenths of a millimetre, for an absolute game day
    public Func<long, int> MeanC { get; init; } = _ => 12;
    public Func<long, int> RainTenthsMm { get; init; } = _ => 0;

    // ---- building
    /// <summary>The piece standing at a cell, null when none.</summary>
    public Func<int, int, int, string?> PieceAt { get; init; } = (_, _, _) => null;
    /// <summary>How many standing pieces of an id lie within a reach (in cells) of a cell.</summary>
    public Func<int, int, int, string, int, int> PiecesNear { get; init; } = (_, _, _, _, _) => 0;
    /// <summary>The cells of the standing skeps (read only: the hero's screen offers a free one to a swarm he catches).</summary>
    public Func<IReadOnlyList<(int X, int Y, int Z)>> SkepCells { get; init; } = () => [];

    // ---- fairs and contests
    /// <summary>The next fair on or after a day of the year (1..60), null when there is none.</summary>
    public Func<int, NextFairInfo?>? NextFair { get; init; }
    /// <summary>Whether a settlement holds a fair (the spring fair is the charter towns'; the harvest festival everyone's).</summary>
    public Func<string, int, bool> HoldsFair { get; init; } = (_, _) => true;
    /// <summary>The purse of a contest at a settlement on a fair day, in mites (0: none; the fair book draws it on stream 0x345 and the treasury pays it).</summary>
    public Func<int, long, string, long> PurseMites { get; init; } = (_, _, _) => 0;
    /// <summary>The winner the sim's own fight records name for a bout of two people on a day (a wrestling bout's result), or null when no such fight was fought.</summary>
    public Func<EntityId, EntityId, int, EntityId?>? BoutRecord { get; init; }
    /// <summary>The fight content a wrestling bout between the hero and an NPC is fought with (null: every bout by the rating draw).</summary>
    public Func<EntityId, EntityId, int, EntityId?>? FightBout { get; init; }

    /// <summary>Betting's hook (P8-LV-3 owns bets): told when a contest is announced, with its entrants still open, and when it is settled, with the winner named. Nothing here takes a bet.</summary>
    public Action<Contest>? ContestOpened { get; init; }
    public Action<Contest>? ContestSettled { get; init; }
    /// <summary>P8-CL-2: told when the field is drawn (the entrants are fixed and the odds can be read) and when a contest is called off (every stake goes back). The vice book's betting pool hears all four (<see cref="Vice.ContestBets"/>).</summary>
    public Action<Contest>? ContestDrawn { get; init; }
    public Action<Contest>? ContestCancelled { get; init; }
    /// <summary>The betting pool of a contest as the screens read it (null: none); supplied by the world's wiring when the vice book is installed.</summary>
    public Func<int, ContestPoolInfo?>? BetOf { get; init; }

    // ---- tales (spec 4): the minstrels tell what they hold to the hearers; returns the hearings made
    public Func<IReadOnlyList<EntityId>, int, long, int>? Tell { get; init; }

    public string NameOf(EntityId p) { int i = People.IndexOf(p); return i >= 0 ? People.FullName(i) : ""; }
    public EntityId PlaceId(int settlement) => settlement >= 0 && settlement < SettlementIds.Length ? SettlementIds[settlement] : EntityId.None;
    public string PlaceName(int settlement) => settlement >= 0 && settlement < SettlementNames.Length ? SettlementNames[settlement] : "";
    public int Level(EntityId p, Skill s) => Skills.Level(p, s);

    /// <summary>Uses a skill once (it grows by use: <see cref="SkillBook.Use"/>).</summary>
    public void Use(EntityId p, Skill s, int difficulty, int daySec) => Skills.Use(p, s, CraftMath.UseWeight(difficulty), difficulty, daySec);

    public ushort? GoodId(string id) => Goods.TryIdOf(id, out var g) ? g : null;

    /// <summary>Adds an entry to the chronicle (a root entry with one note, as the fair's tournament does).</summary>
    public ChronicleEntry Note(long sec, string type, string textKey, string noteKey, CauseKind cause, IReadOnlyList<EntityId> subjects, Dictionary<string, string> data, List<ChronParam> ps)
    {
        var e = new ChronicleEntry(Ids.Allocate(IdKind.Event), new GameTime(sec), type, subjects, [new Cause(cause, null, NoteKey: noteKey)], data, TextKey: textKey, Params: ps);
        Chronicle.Add(e);
        return e;
    }
}
