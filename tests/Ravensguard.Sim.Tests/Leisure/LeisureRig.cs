using Ravensguard.Sim.Core;
using Ravensguard.Sim.Crafting;
using Ravensguard.Sim.Economy;
using Ravensguard.Sim.Goods;
using Ravensguard.Sim.Leisure;
using Ravensguard.Sim.People;
using Ravensguard.Sim.Tests.Dialogue;
using Ravensguard.Sim.Tests.Economy;

namespace Ravensguard.Sim.Tests.Leisure;

/// <summary>
/// A village built by hand for the leisure tests (the contracts' rig): two settlements of 80 adults of forty, a household purse and store each, a fief treasury, a chandler and a tavern in the first, a hero with his own
/// purse and pack, and the weather and the fair calendar as plain functions the test sets. Coin is seeded once (tests may seed; the sim may not).
/// </summary>
public sealed class LeisureRig
{
    public static readonly GoodCatalog Cat = EconFixture.Catalog();
    public readonly Chronicle C; public readonly PersonTable P; public readonly Ledger L = new(); public readonly MassLedger Ml = new(Cat.Count); public readonly IdAllocator Ids = new();
    public readonly SkillBook Skills = new(); public LeisureBook B = new(); public LeisureWorld W = null!;
    public readonly PurseId Treasury, HeroPurse; public readonly Store HeroStore;
    public readonly Shop Chandler, Tavern;
    public readonly EntityId Hero;
    public readonly ulong Seed;
    private readonly Dictionary<int, PurseId> _hhPurse = []; private readonly Dictionary<int, Store> _hhStore = [];
    public Func<long, int> Mean = _ => 16;
    /// <summary>Rain in tenths of a millimetre: a shower of 2 mm every fifth day (a usual wet-enough year).</summary>
    public Func<long, int> Rain = d => d % 5 == 0 ? 20 : 0;
    public NextFairInfo? Fair; public Func<EntityId, EntityId, int, EntityId?>? Records; public Func<EntityId, EntityId, int, EntityId?>? Fight;
    public HashSet<(int, int, int)> Skeps = [];
    public int TalesTold; public List<Contest> Opened = [], Settled = [];
    public long PursePerContest = 1_000;
    /// <summary>A multiplier on the head count a place reports (the rig's 80 adults stand for a larger place when a test needs one).</summary>
    public int PopScale = 1;
    public const int Settlements = 2;

    public LeisureRig(ulong seed = 11, long treasury = 200_000, long tavernCoin = 5_000, long chandlerCoin = 20_000)
    {
        Seed = seed;
        var (tw, chron) = TalkKit.Town(80, seed, Settlements, ["Ashby", "Brook"]); C = chron; P = tw.People;
        Treasury = L.Open(PurseKind.Treasury, EntityId.Make(IdKind.Faction, 900)); L.Mint(Treasury, new Coin(treasury), SourceReason.Seed);
        HeroPurse = L.Open(PurseKind.Person, EconomyState.HeroOwner); L.Mint(HeroPurse, new Coin(20_000), SourceReason.Seed);
        HeroStore = new Store(Cat, Ml, StoreKind.House, EconomyState.HeroOwner);
        for (int i = 0; i < P.Count; i++) P.BirthDay[i] = -25 * TimeConst.DaysPerYear;              // twenty-five at the start, so a minstrel's years (16 to 45) last for twenty
        Hero = P.IdOf(2);
        var tp = L.Open(PurseKind.Business, EntityId.Make(IdKind.Other, 501)); L.Mint(tp, new Coin(tavernCoin), SourceReason.Seed);
        Tavern = new Shop(EntityId.Make(IdKind.Other, 501), tp, new Store(Cat, Ml, StoreKind.House, EntityId.Make(IdKind.Other, 501)), 2);
        var cp = L.Open(PurseKind.Business, EntityId.Make(IdKind.Other, 502)); L.Mint(cp, new Coin(chandlerCoin), SourceReason.Seed);
        Chandler = new Shop(EntityId.Make(IdKind.Other, 502), cp, new Store(Cat, Ml, StoreKind.House, EntityId.Make(IdKind.Other, 502)), 2);
        for (int i = 0; i < P.Count; i++) HouseholdPurse(P.Household[i]);                          // every household's purse is opened and seeded now, so the coin total never moves by the rig
        Skills.Base = (p, s) => { int r = P.IndexOf(p); return r >= 0 ? P.SkillLevelOf(r, s) : 0; };
        W = Build();
    }

    private PurseId HouseholdPurse(int hh)
    {
        if (!_hhPurse.TryGetValue(hh, out var pu)) { pu = L.Open(PurseKind.Household, EntityId.Make(IdKind.Household, (ulong)hh + 1)); L.Mint(pu, new Coin(3_000), SourceReason.Seed); _hhPurse[hh] = pu; }
        return pu;
    }

    public Store HouseholdStore(int hh)
    {
        if (!_hhStore.TryGetValue(hh, out var st)) _hhStore[hh] = st = new Store(Cat, Ml, StoreKind.House, EntityId.Make(IdKind.Household, (ulong)hh + 1));
        return st;
    }

    public EntityId Person(int row) => P.IdOf(row);
    public IEnumerable<EntityId> InSettlement(int s) { for (int i = 0; i < P.Count; i++) if (P.HomeSettlement[i] == s) yield return P.IdOf(i); }

    public LeisureWorld Build() => new()
    {
        Chronicle = C, Ids = Ids, Ledger = L, People = P, Goods = Cat, Skills = Skills, Seed = Seed, HeroId = Hero,
        SettlementNames = ["Ashby", "Brook"], SettlementIds = [EntityId.Make(IdKind.Settlement, 1), EntityId.Make(IdKind.Settlement, 2)],
        PurseOf = p => p == Hero ? HeroPurse : P.IndexOf(p) is var r and >= 0 ? HouseholdPurse(P.Household[r]) : null,
        StoreOf = p => p == Hero ? HeroStore : P.IndexOf(p) is var r and >= 0 ? HouseholdStore(P.Household[r]) : null,
        TreasuryOf = _ => Treasury, FiefOf = _ => 0, FiefTreasury = f => f == 0 ? Treasury : null,
        Adults = s => [.. InSettlement(s)], PopulationOf = s => InSettlement(s).Count() * PopScale,
        PlaceOf = p => p == Hero ? 0 : P.IndexOf(p) is var r and >= 0 ? P.HomeSettlement[r] : -1,
        AgeOf = (p, day) => P.IndexOf(p) is var r and >= 0 ? P.AgeYears(r, day) : 30,
        Chandlers = s => s == 0 ? [Chandler] : [], Taverns = s => s == 0 ? [Tavern] : [],
        DistanceM = (a, b) => a == b ? 0 : 6_000,
        MeanC = d => Mean(d), RainTenthsMm = d => Rain(d),
        PieceAt = (x, y, z) => Skeps.Contains((x, y, z)) ? "skep" : null,
        PiecesNear = (x, y, z, piece, reach) => 0,
        NextFair = doy => Fair,
        HoldsFair = (_, s) => s == 0,
        PurseMites = (_, _, _) => PursePerContest,
        BoutRecord = (a, b, d) => Records?.Invoke(a, b, d),
        FightBout = (a, b, d) => Fight?.Invoke(a, b, d),
        Tell = (crew, s, hour) => { TalesTold++; return 2; },
        ContestOpened = c => Opened.Add(c), ContestSettled = c => Settled.Add(c),
    };

    public long TotalCoin() => L.TotalOf(PurseKind.Person).Mites + L.TotalOf(PurseKind.Household).Mites + L.TotalOf(PurseKind.Business).Mites + L.TotalOf(PurseKind.Treasury).Mites + L.TotalOf(PurseKind.Chest).Mites;

    public ushort G(string id) => Cat.IdOf(id);

    /// <summary>The first day (absolute) of a year and a day of it (1 to 60).</summary>
    public static int Day(int year, int doy) => year * TimeConst.DaysPerYear + doy - 1;

    public IEnumerable<ChronicleEntry> Of(string type) => C.All.Where(e => e.TypeId == type);

    /// <summary>Runs the days of the bees and minstrels from one day to another (inclusive), as the link does at hour 0.</summary>
    public void Days(int from, int to) { for (int d = from; d <= to; d++) LeisureSystem.OnHour(W, B, d * 24L); }

    /// <summary>A hot, dry-enough summer or a cold wet one.</summary>
    public void GoodYear() { Mean = _ => 16; Rain = d => d % 5 == 0 ? 20 : 0; }
    public void BadYear() { Mean = d => d % 60 is >= 15 and < 30 ? 9 : 14; Rain = d => 40; }
}
