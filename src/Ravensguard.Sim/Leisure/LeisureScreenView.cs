using Ravensguard.Sim.Core;
using Ravensguard.Sim.People;

namespace Ravensguard.Sim.Leisure;

/// <summary>One of the hero's hives for the harvest view: its strength and stores, and what the day-31 harvest would take from it in a usual year (a forecast, never the coming weather).</summary>
public sealed record HiveRow(int Id, int Place, string PlaceName, int StrengthPm, long StoresG, bool InSkep, int HarvestYear, long UsualYieldG, long UsualTakeG, long UsualWaxG, int Gardens);

/// <summary>A swarm on the wing at the hero's place, and the days left to catch it.</summary>
public sealed record SwarmRow(int Id, int StrengthPm, int DaysLeft);

/// <summary>A keeper who would sell a swarm, and the price in mites.</summary>
public sealed record SellerRow(ulong Keeper, string Name, long PriceMites);

/// <summary>A year of the region's bee yards as the chronicle keeps it.</summary>
public sealed record YearRow(int Year, int ForagePm, int Hives, long HoneyG, long WaxG, int Wintered, int Lost);

/// <summary>One bout of a wrestling bracket, by name ("" a bye or not yet drawn); <see cref="Winner"/> is "" until it is decided.</summary>
public sealed record BoutRow(int Round, int Slot, string A, string B, string Winner);

/// <summary>An entrant of a contest and the chance (permille) the field's ratings give him.</summary>
public sealed record EntrantRow(string Name, bool Hero, int OddsPm);

/// <summary>A contest as the screen shows it: where and when, the purse and fee, the entrants and the hero's own standing in it.</summary>
public sealed record ContestRow(int Id, ContestKind Kind, int Settlement, string Place, int FairDay, int DaysUntil, long PurseMites, long Fee, IReadOnlyList<EntrantRow> Entrants,
    bool HeroEntered, bool CanEnter, bool CanShoot, int HeroScore, bool Drawn, bool Paid, bool Cancelled, string Winner, long PaidMites, bool Patron, IReadOnlyList<BoutRow> Bouts, int HeroRating);

/// <summary>The hero as a minstrel: the instrument in his pack, his skill, what he has played and earned, and what a night would pay here.</summary>
public sealed record MinstrelRow(bool HasInstrument, string Instrument, int Skill, int Played, long EarnedMites, int KeptBy, string KeptByName, bool CanKeep, bool TavernHere, bool FairToday, bool PlayedToday,
    long TavernPayMites, IReadOnlyList<CircuitStopRow> Circuit);

/// <summary>A stop of the hero's circuit: the three nearest towns with a tavern, the one of this season marked.</summary>
public sealed record CircuitStopRow(int Settlement, string Name, int DistanceM, bool ThisSeason, bool Here);

/// <summary>
/// What the leisure screens read at a barrier (P8-LV-5 front end; read only, deterministic, no state change): the hero's hives and what a usual harvest would give, the swarms and swarm-sellers of his place and the free
/// skeps he could put one in, the years the yards have had, the contests of the region, and his minstrel's row and circuit. Built by <see cref="LeisureDesk.Screen"/>.
/// </summary>
public sealed record LeisureScreenView(
    int Day, int DayOfYear, int Settlement, string Place, int Beekeeping, int DaysToHarvest, int DaysToWinter, bool HarvestDone,
    IReadOnlyList<HiveRow> Hives, IReadOnlyList<SwarmRow> Swarms, IReadOnlyList<SellerRow> Sellers, int FreeSkeps, long SwarmPriceMites, IReadOnlyList<YearRow> Years,
    IReadOnlyList<ContestRow> Contests, MinstrelRow Minstrel, long CoinMites);
