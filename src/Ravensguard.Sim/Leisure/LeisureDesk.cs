using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>A hive as the hero's screen reads it (spec 2): where, how strong, how much honey it holds, whether it stands in a skep.</summary>
public sealed record HiveView(int Id, int Place, int StrengthPm, long StoresG, bool InSkep, HiveState State, int HarvestYear);

/// <summary>A contest as a screen reads it (spec 3): the kind, the place, the fair day, the purse and fee, who has entered and how it stands.</summary>
public sealed record ContestView(int Id, ContestKind Kind, int Settlement, int FairDay, long PurseMites, long Fee, int Entrants, bool HeroEntered, bool Drawn, bool Paid, bool Cancelled);

/// <summary>
/// The hero's side of the leisure systems (docs/specs/phase8/21-bees-contests-minstrels.md): one call for each thing he can do, run on the tick worker at a barrier (<see cref="LeisureLink.Do{T}"/>), over the world as the
/// leisure systems read it. The screens read the views and call these; nothing here is drawn. The hero's coin moves only by the same ledger transfers every other system uses.
/// </summary>
public sealed class LeisureDesk(LeisureWorld w, LeisureBook book, int day)
{
    public LeisureWorld World { get; } = w;
    public LeisureBook Book { get; } = book;
    public int Day { get; } = day;

    /// <summary>Read only: everything the leisure screens show, for the settlement the hero stands in (see <see cref="LeisureScreens"/>).</summary>
    public LeisureScreenView Screen(int settlement, long coinMites) => LeisureScreens.Of(this, settlement, coinMites);

    // ---- bees
    public IReadOnlyList<HiveView> Hives() => [.. Book.Bees.Hives.Values.Where(h => h.Keeper == World.HeroId.Value).Select(h => new HiveView(h.Id, h.Place, h.StrengthPm, h.StoresG, h.HasCell, h.State, h.HarvestYear))];
    public IReadOnlyList<Swarm> SwarmsAt(int place) => [.. Book.Bees.Swarms.Values.Where(s => s.State == 0 && s.Place == place && Day <= s.LastDay)];
    /// <summary>The keepers of a place who would sell a swarm (two colonies or more, one of 700 pm or more), with the price.</summary>
    public IReadOnlyList<(ulong Keeper, long PriceMites)> SwarmSellers(int place) => [.. Book.Bees.Keepers.Values.Where(k => k.Place == place && Book.Bees.LiveOf(k.Person).Count() >= 2 && Book.Bees.LiveOf(k.Person).Any(h => h.StrengthPm >= 700)).Select(k => (k.Person, Beekeeping.SwarmPriceMites(World)))];
    public Hive? CatchSwarm(int swarmId, (int X, int Y, int Z) skep) => Beekeeping.CatchSwarm(World, Book.Bees, swarmId, World.HeroId, skep, Day);
    public bool BuySwarm(ulong keeper, (int X, int Y, int Z) skep) => Beekeeping.BuySwarm(World, Book.Bees, World.HeroId, keeper, skep, Day);

    // ---- contests
    public IReadOnlyList<ContestView> OpenContests() => [.. Book.Contests.Contests.Values.Where(c => !c.Paid && !c.Cancelled).Select(c => new ContestView(c.Id, c.Kind, c.Settlement, c.FairDay, c.PurseMites, c.Fee, c.Entrants.Count, c.Entrants.Contains(World.HeroId.Value), c.Drawn, c.Paid, c.Cancelled))];
    public bool Enter(int contest) => Leisure.Contests.Enter(World, Book.Contests, contest, World.HeroId, Day);
    public bool Shoot(int contest) => Leisure.Contests.Shoot(World, Book.Contests, contest, World.HeroId, Day);
    /// <summary>The hero's wrestling bout was fought live and the fight's own record names the winner: told to the contest, which checks it against the record.</summary>
    public bool ReportBout(int contest, int round, int slot, EntityId winner) => Leisure.Contests.ReportBout(World, Book.Contests, contest, round, slot, winner, Day);

    // ---- minstrels
    public PlayResult PlayTavern(int settlement) => Minstrels.PlayTavern(World, Book.Minstrels, World.HeroId, settlement, Day);
    public PlayResult PlayFair(int settlement) => Minstrels.PlayFair(World, Book.Minstrels, World.HeroId, settlement, Day);
    public bool KeepInHall(int fief) => Minstrels.Keep(World, Book.Minstrels, World.HeroId, fief, Day);
}
