namespace Ravensguard.Sim.Core;

/// <summary>
/// The stream ids of every counter draw in the simulation (overview 2.3): <c>DetRng.*(seed, tickKey, entityId, stream, draw)</c>. Phase 2 owns 0x200..0x2FF; the
/// weather's long conditions use 0xC0. A stream is one use: two uses never share an id unless the pair is listed in <see cref="SharedPairs"/> with the reason their
/// keys cannot meet (a uniqueness test checks this). Append only; never renumber (a renumbered stream changes every world built from a seed).
/// </summary>
public static class RngStreams
{
    // ---------- weather ----------
    /// <summary>Drought, wet year and cold summer per culture region and year (key culture id + 0x100, tick = year).</summary>
    public const uint WeatherLong = 0xC0;

    // ---------- population (people spec) ----------
    public const uint Death = 0x200, Conception = 0x201, Marriage = 0x202, Migrant = 0x203, Outbreak = 0x204;

    // ---------- farming ----------
    /// <summary>Hail, blight and frost picks (key parcel or culture-year), and the coin-or-kind lease pick at world start (draw 7).</summary>
    public const uint FarmEvents = 0x210;
    /// <summary>Yield variance per field, +-4 percent.</summary>
    public const uint YieldVariance = 0x211;
    /// <summary>The herds: whole animals from yearly rates (births, culls, deaths; key settlement, draw by species).</summary>
    public const uint Herds = 0x212;

    // ---------- markets, goods and production ----------
    /// <summary>The order in which a session fills its buy orders (key buyer, tick = session hour).</summary>
    public const uint MarketOrder = 0x220;
    /// <summary>The seed money's tie-break at world start (key purse owner, tick 0). Shares <see cref="MarketOrder"/>, see <see cref="SharedPairs"/>.</summary>
    public const uint MoneySeed = MarketOrder;
    /// <summary>A recipe's tool wear per batch (key business, draw = recipe index). The overview's table had it as "stochastic rounding of goods", which nothing uses.</summary>
    public const uint ToolWear = 0x221;
    /// <summary>Spoilage rounding of a store (key owner, draw = good).</summary>
    public const uint Spoilage = 0x222;
    /// <summary>Craft quality roll (key crafter, draw = output serial).</summary>
    public const uint CraftQuality = 0x223;

    // ---------- caravans and the continent ----------
    public const uint CaravanEncounter = 0x230, CaravanTrip = 0x231;
    /// <summary>Extraction variance: the hunting roll (key tile, tick = day) and the fish stock at world build (key tile, tick 0, draw 1).</summary>
    public const uint Extraction = 0x240;
    /// <summary>Mine flood and cave-in (key site).</summary>
    public const uint MineHazard = 0x241;
    /// <summary>The continent tick's region flows (key region / settlement x 16 + good, tick = year).</summary>
    public const uint Continent = 0x250;

    // ---------- taxes ----------
    /// <summary>Tax evasion and unrest rolls (key household or settlement, tick = day).</summary>
    public const uint TaxEvents = 0x260;

    // ---------- background growth (docs/specs/phase3/background-growth.md) ----------
    /// <summary>Which plot, tile and household a cottage, a field clearing or a new business takes when the scores tie (key settlement, tick = the season's first hour, draw by use).</summary>
    public const uint GrowthPick = 0x270;
    /// <summary>The wobble of a build's or a clearing's hours (key project serial, tick = the season's first hour).</summary>
    public const uint GrowthWork = 0x271;

    // ---------- schedules and catch-up ----------
    /// <summary>The spot of a person inside a place on a day, the day's field tile, and whether they shop (key person, tick = game day, draw = place x 4 + axis; 14 = shops, 15 = field tile). Live/Schedule.cs.</summary>
    public const uint ScheduleJitter = 0x2A0;
    /// <summary>Reserved by the overview (no draw yet).</summary>
    public const uint CatchUp = 0x2B0;

    // ---------- live behaviour and jobs (docs/specs/phase3/live-behaviour-and-utility-ai.md section 5; Phase 3 owns 0x300..0x3FF) ----------
    /// <summary>The utility scorer's noise and ties (key person, tick = game second / 20, draw = action index).</summary>
    public const uint UtilityNoise = 0x300;
    /// <summary>The rank of a claimant of a job (key job, tick = game hour, draw = claimant person index): the lowest rank wins.</summary>
    public const uint JobClaim = 0x301;
    /// <summary>Where a person without a bed sleeps on the floor of the sleeping room (key person, tick = 0).</summary>
    public const uint BedFallback = 0x302;
    /// <summary>The routine jobs a settlement's households post (key settlement, tick = game day).</summary>
    public const uint RoutineJobs = 0x303;
    /// <summary>Autopilot-only choices that are not utility ties (docs/specs/phase3/autopilot-v1.md 5): none in v1, and a test asserts it is never drawn (<c>DetRng.Draws</c> style guard in <c>AutopilotRng</c>).</summary>
    public const uint AutopilotReserved = 0x380;

    // ---------- dialogue, barks and rumours (docs/specs/phase3/dialogue-barks-rumours.md section 5) ----------
    /// <summary>The systemic line pick (key speaker, tick = game second / 60, draw = listener index x 16 + turn mod 16).</summary>
    public const uint LinePick = 0x310;
    /// <summary>Bark pick and cooldown jitter (key person, tick = game second / 20).</summary>
    public const uint BarkPick = 0x311;
    /// <summary>Which people witnessed a chronicle entry (key entry id, tick 0, draw = candidate rank).</summary>
    public const uint RumourWitness = 0x312;
    /// <summary>Whether a listener hears a rumour from a teller (key teller, tick = game hour, draw = listener index).</summary>
    public const uint RumourHear = 0x313;
    /// <summary>The distortion roll of a retelling (key listener, tick = game hour, draw 0 = whether, 1 = which, 2 = misattribution).</summary>
    public const uint RumourDistort = 0x314;
    /// <summary>Who socialises in an hour and which gathering they join (key settlement, tick = game hour, draw = person index x 2 + 0 or 1).</summary>
    public const uint GatherPartition = 0x315;

    // ---------- trade, inventory and character (docs/specs/phase3/trade-inventory-character.md section 5) ----------
    /// <summary>Attribute rounding and skill-use jitter (key person; reserved, nothing draws it in v1).</summary>
    public const uint TradeAttrJitter = 0x320;
    /// <summary>Hire and recruit mood noise (tick = game day, key person).</summary>
    public const uint HireMood = 0x321;
    /// <summary>Quality of goods for sale in an NPC pack (key owner, at stocking time only).</summary>
    public const uint PackQuality = 0x322;

    // ---------- clothing and exposure (docs/specs/phase3/clothing-warmth-exposure.md section 5) ----------
    /// <summary>Stain accumulation rounding and tear rolls (key item).</summary>
    public const uint Stains = 0x330;
    /// <summary>A person's cold tolerance jitter at creation, plus or minus 3% (key person).</summary>
    public const uint ColdTolerance = 0x331;
    /// <summary>Butchery yield variance, plus or minus 4 percent (key carcass id, draw = tissue index; docs/specs/phase3/clothing-warmth-exposure.md 4.8).</summary>
    public const uint ButcheryVariance = 0x332;
    /// <summary>Which pieces of the class wardrobe a person owns, and the dye of their outer pieces (key person, draw = piece index; 99 = dye).</summary>
    public const uint Wardrobe = 0x333;

    // ---------- travel (docs/specs/phase3/travel-encounters-camp.md section 5) ----------
    /// <summary>The encounter roll (key hero, tick = game hour, draw = 10-minute slot 0..5) and the table choice (draw = 6 + slot).</summary>
    public const uint EncounterRoll = 0x340;
    /// <summary>Encounter placement: distance, side and count of a group (key hero, tick = game hour, draw = slot x 16 + group x 4 + what).</summary>
    public const uint EncounterPlace = 0x341;
    /// <summary>Forage poisoning and item mix (key person, tick = game second / 200, draw = item index).</summary>
    public const uint ForageDraw = 0x342;
    /// <summary>Hunting: which animal a tile offers and snare catches (key tile, tick = game hour, draw).</summary>
    public const uint HuntDraw = 0x343;
    /// <summary>Sentry notice rolls (key sentry, tick = game second / 20, draw = approacher index).</summary>
    public const uint SentryNotice = 0x344;
    /// <summary>Fair events and contest results (key settlement, tick = day).</summary>
    public const uint FairDraw = 0x345;
    /// <summary>Camp night events (key camp, tick = game hour).</summary>
    public const uint CampEvent = 0x346;
    /// <summary>Making a fire: the success roll (key person, tick = game second / 60, draw = attempt).</summary>
    public const uint FireMaking = 0x347;
    /// <summary>What a stubbed fight turns into, robbed or fled (key hero, tick = game hour, draw = slot; Phase 4 replaces it with real combat).</summary>
    public const uint EncounterOutcome = 0x348;
    /// <summary>Fair stalls and odd jobs a fair brings (key settlement, tick = game day, draw = what).</summary>
    public const uint FairStall = 0x349;

    // ---------- horses and carts (docs/specs/phase3/horses-and-carts.md section 5) ----------
    /// <summary>Forced-exertion injury of a ridden animal at 0 stamina (key animal, tick = game second / 20).</summary>
    public const uint AnimalInjury = 0x350;
    /// <summary>A vehicle's stuck check (key vehicle, tick = game hour, draw = odometer metres / 20) and an abstract leg's stuck duration (draw = leg index).</summary>
    public const uint VehicleStuck = 0x351;
    /// <summary>Temper and training of an animal materialised from a herd (key settlement, draw = serial x 2 + 0 or 1).</summary>
    public const uint AnimalBreed = 0x352;
    /// <summary>A lost shoe (key animal, draw = odometer metres / 100 x 2, + 1 picks the hoof).</summary>
    public const uint ShoeLoss = 0x353;
    /// <summary>A try at taming (key animal, tick = game second / 600, draw = rider person index).</summary>
    public const uint Taming = 0x354;

    // ---------- crafting (docs/specs/phase3/basic-crafting.md section 5) ----------
    /// <summary>The failure roll at a recipe's critical step (key crafter, tick = job serial, draw = step index).</summary>
    public const uint CraftFailure = 0x360;
    /// <summary>By-product chance rolls (ash, offcuts; key job id, tick = job serial, draw = by-product index).</summary>
    public const uint CraftByproduct = 0x361;
    /// <summary>Learning a recipe by watching (key person, tick 0, draw = recipe index x 16 + attempt).</summary>
    public const uint CraftWatch = 0x362;
    /// <summary>The fraction of a unit a failed step wastes (key job id, tick = job serial, draw = good): q x pct / 100 rounds up with probability of its remainder, so small stacks lose their share on average (review finding 8).</summary>
    public const uint CraftWaste = 0x363;

    // ---------- onboarding (docs/specs/phase3/onboarding-v1.md section 5) ----------
    /// <summary>Start-site tie-break among equally scored candidates and the mentor's spawn jitter (key world seed, tick = origin hash).</summary>
    public const uint OnboardingSite = 0x370;
    /// <summary>Onboarding job parameters: which good, which route (key new-game seed).</summary>
    public const uint OnboardingJob = 0x371;

    // ---------- people records ----------
    /// <summary>A newborn's or immigrant's name and attributes.</summary>
    public const uint Name = 0x2C0, Attributes = 0x2C1;
    /// <summary>The wear of a household's shoes, clothes and tools (key household, draw = durable kind).</summary>
    public const uint Durables = 0x2C8;

    // ---------- abstract tick ----------
    /// <summary>The stand-in environment's daily temperature jitter (key 0, tick = day), for worlds without a weather model.</summary>
    public const uint EnvJitter = 0x2E0;

    // ---------- Phase 4: combat (docs/specs/phase4/00-phase4-overview.md 6.2; Phase 4 owns 0x400..0x4FF) ----------
    // Combat streams key on the fight's own FightTick (overview 6.1), the attacker, and draw = swing serial x 64 + k.
    /// <summary>Body variation at creation: stature +-8%, blood volume +-5%, handedness (key person, tick 0).</summary>
    public const uint BodyVariation = 0x400;
    /// <summary>Monster size variation at spawn (key creature id).</summary>
    public const uint MonsterVariation = 0x401;
    /// <summary>Resolver v2: the hit roll (k = 0).</summary>
    public const uint HitRoll = 0x410;
    /// <summary>Resolver v2: redirect of a missed called shot (k = 0 yes or no, k = 1 which neighbour).</summary>
    public const uint Redirect = 0x411;
    /// <summary>Resolver v2: coverage rolls outside in (k = the piece's rank).</summary>
    public const uint Coverage = 0x412;
    /// <summary>Resolver v2: structures, ligaments, nerves, cord, hosted parts and rib slip (k = structure index, insets after, 32 + i joint wrench, 62 rib side, 63 rib slip).</summary>
    public const uint StructureRoll = 0x413;
    /// <summary>Resolver v2: organ rolls (k = organ index).</summary>
    public const uint OrganRoll = 0x414;
    /// <summary>Resolver v2: artery bleed rate 80-120 ml/s (k = structure index).</summary>
    public const uint BleedRate = 0x415;
    /// <summary>Falls and joint-wrench placement, partial-cord residual strength (k = limb group).</summary>
    public const uint HitJitter = 0x416;
    /// <summary>Stumble from an unstable joint (key person, tick = GameSec / 20).</summary>
    public const uint Stumble = 0x417;
    /// <summary>Wounds: daily infection (draw = wound id x 4 + 1), the level rising (+2) and the sepsis death day (+3); key game day, person.</summary>
    public const uint Infection = 0x420;
    /// <summary>Wounds: malunion at healing completion (key person, draw wound id).</summary>
    public const uint Malunion = 0x421;
    /// <summary>Wounds: set, tendon, ligament, organ and infection-clearing outcomes (key GameSec / 20, surgeon, draw wound id).</summary>
    public const uint SurgeryResult = 0x422;
    /// <summary>Wounds: concussion knock-out duration +-10% (key FightTick, person).</summary>
    public const uint ConcussionJitter = 0x423;
    /// <summary>Wounds: waking delay 0-4 sim-seconds (key sim-second, person).</summary>
    public const uint WakeJitter = 0x424;
    /// <summary>Melee defence: dodge and parry success (key FightTick, defender, draw = blow serial); the resolver's dodge roll uses it.</summary>
    public const uint MeleeDefence = 0x430;
    /// <summary>Combat AI: target choice (key FightTick, fighter).</summary>
    public const uint AiTarget = 0x431;
    /// <summary>Combat AI: stance noise and tie-breaks, patience, part and attack picks (key FightTick, fighter).</summary>
    public const uint StanceNoise = 0x432;
    /// <summary>Stagger and knock-down duration (key FightTick, fighter).</summary>
    public const uint Stagger = 0x433;
    /// <summary>Ranged aim error, two draws per shot: lateral, vertical (key FightTick, shooter, draw = shot serial x 2 + k).</summary>
    public const uint AimError = 0x440;
    /// <summary>Ammunition breakage and recovery (key fight id, ammo serial).</summary>
    public const uint AmmoBreak = 0x441;
    /// <summary>Thrown aim error (key FightTick, thrower).</summary>
    public const uint ThrownAim = 0x442;
    // mounted-combat.md 6 (0x470-0x473), keyed FightTick
    /// <summary>Mounted: unhorse roll (draw 1), pin chance (draw 2), lance shatter (draw 3); key FightTick, rider (shatter: the lancer), draw + 8 x (attacker + 1).</summary>
    public const uint UnhorseRoll = 0x470;
    /// <summary>Mounted: the horse's panic effects (rearing throws, bolt direction) and refusal before braced polearms (key FightTick, horse).</summary>
    public const uint HorsePanic = 0x471;
    /// <summary>Mounted: where an unhorsed rider lands (draw 0 the limb group, draw 1 the side; key FightTick, rider).</summary>
    public const uint FallPlacement = 0x472;
    /// <summary>Mounted: a galloping horse slips on ice or stumbles on rubble (key FightTick, horse).</summary>
    public const uint TerrainSlip = 0x473;

    // ---------- feedback and flavour (P4-D): cosmetic, never read by the simulation, never hashed ----------
    /// <summary>Flavour text: which template of each slot a line uses (key FightTick, line serial, draw = slot x 8 + attempt). Presentation only.</summary>
    public const uint FlavourPick = 0x480;
    /// <summary>Cosmetic jitter: shake direction, decal offsets, audio pitch (key line serial). Presentation only.</summary>
    public const uint CosmeticJitter = 0x481;
    // ---- morale, capture and succession (morale-capture-succession 6; P4-D owns 0x450..0x457) ----
    /// <summary>Morale: the rally and the wavering step-back rolls (key FightTick, fighter).</summary>
    public const uint MoraleRally = 0x450;
    /// <summary>Morale: the winner's acceptance of a surrender (key FightTick, winner).</summary>
    public const uint Surrender = 0x451;
    /// <summary>Defeat: loot choices, the mercy bandage, the cruel kill, the bandit style (key fight id, loser).</summary>
    public const uint Loot = 0x452;
    /// <summary>Captivity: guard shifts, notice rolls, the guards' alertness, bandit release fates (key GameSec / 20, captive).</summary>
    public const uint CaptiveEvent = 0x453;
    /// <summary>Captivity: escape windows on a transfer, the rescue party's daily chance (key game day, captive).</summary>
    public const uint EscapeWindow = 0x454;
    /// <summary>Captivity: lock picking and slipping the bonds (key GameSec / 20, captive, draw = attempt).</summary>
    public const uint LockPick = 0x455;
    /// <summary>Captivity: ransom negotiation (key game day, captive).</summary>
    public const uint RansomNegotiation = 0x456;
    /// <summary>Reserved: succession draws nothing (a pure function of the tables; asserted by test SU-5).</summary>
    public const uint SuccessionReserved = 0x457;
    /// <summary>Reserved: watch mode draws nothing of its own (the watched hero uses the brain's 0x430-0x432 unchanged; watch-mode 6). Asserted never drawn, like 0x380.</summary>
    public const uint WatchReserved = 0x490;
    // ---- exploration and sites (exploration-and-sites 6, overview 6.2; P4-H owns 0x4B0..0x4B9). Keys are ids and game time, never a live tick ----
    /// <summary>Sites: the layout of a level (key site id, level).</summary>
    public const uint SiteLayout = 0x4B0;
    /// <summary>Sites: loot rolls (key site id, room).</summary>
    public const uint SiteLoot = 0x4B1;
    /// <summary>Sites: inhabitants, their names and kits (key site id, serial).</summary>
    public const uint SiteInhabitants = 0x4B2;
    /// <summary>Sites: hazard zones at generation (key site, level) and hazard events (key game hour or 60 sim-second window, site; draw = hazard id).</summary>
    public const uint HazardEvent = 0x4B3;
    /// <summary>Sites: trap trigger (key GameSec/20, trap and entity).</summary>
    public const uint TrapTrigger = 0x4B4;
    /// <summary>Sites: trap detection (key GameSec/20, person and trap).</summary>
    public const uint TrapDetect = 0x4B5;
    /// <summary>Sites: monster behaviour outside the fight: wake, wander, flee (key GameSec/20, monster).</summary>
    public const uint MonsterBehaviour = 0x4B6;
    /// <summary>Sites: the debris pattern of a cave-in (key event id).</summary>
    public const uint CaveInDebris = 0x4B7;
    /// <summary>Sites: reoccupation of a cleared site (key game day, site).</summary>
    public const uint Reoccupation = 0x4B8;
    /// <summary>Sites: scavenging yield of the Search action (key action serial, person) and the yearly abstract scavengers (key year, site, draw 1000+).</summary>
    public const uint Scavenge = 0x4B9;
    // ---- abstract battles (abstract-battles-v1 6; P4-G owns 0x4A0..0x4A3), keyed by battle id and step, never a live tick ----
    /// <summary>Abstract battle: engagement jitter and who of the free soldiers pursues (key battle id, step, side or soldier).</summary>
    public const uint AbstractNoise = 0x4A0;
    /// <summary>Abstract battle: per attack action the target, the outcome class and the wound template (key battle id, step, attacker; draw = (step x 16 + k) x 4 + part).</summary>
    public const uint WoundSample = 0x4A1;
    /// <summary>Abstract battle: falls seen, the cornered and accepted surrender, the aftermath's mauling and first aid (key battle id, step, soldier).</summary>
    public const uint RoutSample = 0x4A2;
    /// <summary>Abstract battle: the leader's capture when downed or run down (key battle id, side).</summary>
    public const uint LeaderFate = 0x4A3;
    // ---- Phase 5 (docs/specs/phase5/00-phase5-overview.md 5; Phase 5 owns 0x500..0x5FF) ----
    /// <summary>P6-D4 (holdings 3.3): the NPC land market's exact ties: two buyers with the same coin for one plot (key plot, season; draw = the household's id). Nothing else in land draws (LD-14).</summary>
    public const uint LandMarketTies = 0x500;
    /// <summary>P5-B construction: where a collapse's rubble heap lies, one of the fallen cells (key collapse event id, the count of fallen cells).</summary>
    public const uint CollapseRubble = 0x510;
    /// <summary>P5-B: reserved for P5-D's contractor pace jitter of +-10% a day (key contract id, game day); construction core draws nothing from it.</summary>
    public const uint ContractorPace = 0x511;
    /// <summary>Items: the masterwork inspiration roll of a crafted item whose score reaches Masterwork (key crafter, job id x 64 + unit).</summary>
    public const uint MasterworkInspiration = 0x530;
    /// <summary>Items: whether a masterwork weapon, armour piece or jewel is a named artefact, and its name (key item id).</summary>
    public const uint NamedArtefact = 0x531;
    /// <summary>P5-E (crafting-full 4.3): a brittle blade breaks when a rigid layer stops its blow, 30 pm (key FightTick, item id).</summary>
    public const uint BrittleBreak = 0x532;
    /// <summary>P5-G (vehicle-designer 4.5): a tender boat capsizes in beam seas, 20 pm per 20 game seconds (key GameSec / 20, boat).</summary>
    public const uint BoatCapsize = 0x550;
    /// <summary>P5-G: the jitter of the water a swamped boat takes in (key GameSec / 20, boat).</summary>
    public const uint BoatSwampJitter = 0x551;
    /// <summary>P5-G: an abstract barge leg's delay (key barge id, leg).</summary>
    public const uint BargeLegDelay = 0x552;
    /// <summary>Inheritance: the hero's kin at a new game (the origin's kin rows, their ages and counts, the hero's own age; key hero seed).</summary>
    public const uint HeroKin = 0x560;
    /// <summary>P5-H inheritance: reserved for Phase 6 disputed inheritances; settling an estate is a pure function of the tables (inheritance 5) and never draws. Drawn since P6-E3 only by <c>Family/Disputes.cs</c> (a child who contests a will, key the claimant and the day).</summary>
    public const uint InheritanceDisputesReserved = 0x561;
    /// <summary>P6-C3 rule: official and steward honesty (rule-and-income 4.8, key the person id). Reserved in Phase 5 and never drawn there; drawn only from the Phase 6 rule book on.</summary>
    public const uint OfficialHonesty = 0x540;
    /// <summary>P5-F businesses: reserved for fair visitor jitter; the fair demand table does not need it. Asserted never drawn.</summary>
    public const uint FairVisitorsReserved = 0x541;
    /// <summary>P5-F prospecting: a survey's estimate error (key game day, person; draw = tile x 16 + method, the resource in the top bits).</summary>
    public const uint ProspectError = 0x5C0;
    /// <summary>P5-F prospecting: whether reading the land notices a hidden ore body within reach (key game day, person; draw = tile x 64 + vein).</summary>
    public const uint ProspectHint = 0x5C1;
    /// <summary>P5-F extraction: flooding and cave-ins at a mine the player opened (key the season's hour, the mine's id).</summary>
    public const uint NewMineHazard = 0x5C2;

    // ---- Phase 6 (docs/specs/phase6/00-phase6-overview.md 5; Phase 6 owns 0x600..0x6FF; P6-A2 registers them all, each step draws its own). Keys are ids and game time, never a live tick ----
    /// <summary>P6: medicine: physician seeding at the Phase 6 seeding pass (key person) and AbstractPhysic's draw 1 (key person, day).</summary>
    public const uint Physician = 0x600;
    /// <summary>P6: crime: whether a witness reports (key crime, witness).</summary>
    public const uint CrimeReporting = 0x610;
    /// <summary>P6: crime: guard recognition by clothes (key guard, person, day).</summary>
    public const uint GuardRecognition = 0x611;
    /// <summary>P6: crime: an NPC lord's mercy tie (key crime).</summary>
    public const uint LordMercyTie = 0x612;
    /// <summary>P6: crime: bribes (key official, day).</summary>
    public const uint BribeRoll = 0x613;
    /// <summary>P6: crime: NPC crime (key household, day).</summary>
    public const uint NpcCrime = 0x614;
    /// <summary>P6-C1: crime: whether a guard on duty takes a known culprit today (key crime, day).</summary>
    public const uint ArrestRoll = 0x615;
    /// <summary>P6: rumours v2: slander (key author, season).</summary>
    public const uint SlanderRoll = 0x620;
    /// <summary>P6: slavery: raids (key region, season).</summary>
    public const uint SlaveRaids = 0x630;
    /// <summary>P6: slavery: market buyer ties (key market, day).</summary>
    public const uint SlaveMarketTies = 0x631;
    /// <summary>P6: slavery: runaways (key person, day).</summary>
    public const uint RunawayRoll = 0x632;
    /// <summary>P6: slavery: revolts (key holding, day).</summary>
    public const uint SlaveRevoltRoll = 0x633;
    /// <summary>P6: family: courtship (key courtship, day).</summary>
    public const uint CourtshipRoll = 0x640;
    /// <summary>P6: family: child attributes (key child).</summary>
    public const uint ChildAttributes = 0x641;
    /// <summary>P6: family: kin who turn (key person, year).</summary>
    public const uint KinTurning = 0x642;
    /// <summary>P6: family: kidnapping (key hero, season).</summary>
    public const uint Kidnapping = 0x643;
    /// <summary>P6: family: the hero's old age (key hero, year).</summary>
    public const uint HeroOldAge = 0x644;
    /// <summary>P6-E3: family: a lord's choice to arrange a match on a season's first day (key the lord's house, season).</summary>
    public const uint LordMatches = 0x645;
    /// <summary>P6-E3: family: an NPC head of household makes a will (key person, year).</summary>
    public const uint NpcWills = 0x646;
    /// <summary>P6: faith: religions for v0 worlds (key culture).</summary>
    public const uint ReligionsForV0Worlds = 0x650;
    /// <summary>P6: faith: founders and holy days (key religion).</summary>
    public const uint FaithFoundersAndHolyDays = 0x651;
    /// <summary>P6: faith: heresy (key settlement, season / person).</summary>
    public const uint HeresyRoll = 0x652;
    /// <summary>P6: faith: pilgrim events (key party, day).</summary>
    public const uint PilgrimEvents = 0x653;
    /// <summary>P6: faith: witch hunts (key settlement, season).</summary>
    public const uint WitchHunts = 0x654;
    /// <summary>P6-E2: faith: believed miracles (key person or structure, day); every one has a natural explanation recorded beside it (overview 10a).</summary>
    public const uint BelievedMiracles = 0x655;
    /// <summary>P6-E2: faith: pardoners' fake relics and their exposure (key relic, season).</summary>
    public const uint FakeRelics = 0x656;
    /// <summary>P6: rule: purveyance hiding (key household, day). Reserved by Phase 6, drawn since P7-AE2 by the army economy's purveyance (army-economy 4.3).</summary>
    public const uint PurveyanceHiding = 0x660;
    /// <summary>P6: rule: skim seen and audits (key official, season).</summary>
    public const uint SkimSeenAndAudits = 0x661;
    /// <summary>P6: rule: council votes (key council, member).</summary>
    public const uint CouncilVotes = 0x662;
    /// <summary>P6: rule: lender ties (key borrower, season).</summary>
    public const uint LenderTies = 0x663;
    /// <summary>P6: rule: smuggling (key caravan, day).</summary>
    public const uint Smuggling = 0x664;
    /// <summary>P6: diplomacy: lord traits (key person).</summary>
    public const uint LordTraits = 0x670;
    /// <summary>P6: diplomacy: utility ties (key lord, season).</summary>
    public const uint DiplomacyTies = 0x671;
    /// <summary>P6: diplomacy: envoy events (key envoy, day).</summary>
    public const uint EnvoyEvents = 0x672;
    /// <summary>P6: unrest: leader ties (key settlement, day).</summary>
    public const uint UnrestLeaderTies = 0x680;
    /// <summary>P6: unrest: riot joiners (key person, riot).</summary>
    public const uint RiotJoiners = 0x681;
    /// <summary>P6: unrest: revolt and evasion (key household, season).</summary>
    public const uint RevoltAndEvasion = 0x682;
    /// <summary>P6: contracts: company ties (key company, day).</summary>
    public const uint CompanyTies = 0x690;
    /// <summary>P6: contracts: pay rounding (key contract).</summary>
    public const uint PayRounding = 0x691;
    /// <summary>P6: contracts: tournament brackets (key tournament, round).</summary>
    public const uint TournamentBrackets = 0x692;
    /// <summary>P6: chronicle: reserved for template variants; asserted never drawn.</summary>
    public const uint ChronicleVariantsReserved = 0x6A0;
    /// <summary>P6: heists: patrol jitter (key site, night).</summary>
    public const uint PatrolJitter = 0x6B0;
    /// <summary>P6: heists: sleepers waking (key guard, search).</summary>
    public const uint SleepersWaking = 0x6B1;
    /// <summary>P6: heists: vault contents (key site).</summary>
    public const uint VaultContents = 0x6B2;
    /// <summary>P6: heists: disguise borderline (key guard, hour).</summary>
    public const uint DisguiseBorderline = 0x6B3;
    /// <summary>P6: fire: spread (key cell, step).</summary>
    public const uint FireSpread = 0x6C0;
    /// <summary>P6: fire: sparks (key cell, step).</summary>
    public const uint FireSparks = 0x6C1;
    /// <summary>P6: fire: firedamp (key site, cell).</summary>
    public const uint Firedamp = 0x6C2;
    /// <summary>P6: fire: accidents and lightning (key structure, day).</summary>
    public const uint FireAccidents = 0x6C3;
    /// <summary>P6: disease: onset (key person, day).</summary>
    public const uint IllnessOnset = 0x6D0;
    /// <summary>P6: disease: epidemic length and infection (key settlement / person, day).</summary>
    public const uint EpidemicRoll = 0x6D1;
    /// <summary>P6: disease: plague start (key continent, year).</summary>
    public const uint PlagueStart = 0x6D2;
    /// <summary>P6: disease: spread and carriers (key edge, season / caravan).</summary>
    public const uint PlagueSpread = 0x6D3;
    /// <summary>P6: disease: illness death (key person, start).</summary>
    public const uint IllnessDeath = 0x6D4;
    /// <summary>P6: holdings: reserved; asserted never drawn.</summary>
    public const uint HoldingsReserved = 0x6E0;
    /// <summary>P6: holdings: horse breeding (key mare, year).</summary>
    public const uint HorseBreeding = 0x6E1;

    // ---- Phase 7 (overview 5): Phase 7 owns 0x700..0x7FF; economy 0x700..0x77F, military 0x780..0x7EF, 0x7F0..0x7FF unassigned. Registered now; each part draws its own. ----
    /// <summary>P7: economy audit: WarLoad muster jitter and forage ties (key war, season).</summary>
    public const uint WarLoadMusterJitter = 0x700;
    /// <summary>P7: economy audit: the exploit bot and X11's moves (key bot, day); never drawn by a game started from the menu.</summary>
    public const uint ExploitBot = 0x701;
    /// <summary>P7: coinage: reserved for coining and clipping crimes (Phase 8); asserted never drawn.</summary>
    public const uint CoinageReserved = 0x710;
    /// <summary>P7: economies of scale: an apprentice or hand spoiling a batch (key business, station, batch).</summary>
    public const uint ApprenticeSpoil = 0x720;
    /// <summary>P7: economies of scale: guild inspection (key guild, business, season).</summary>
    public const uint GuildInspection = 0x721;
    /// <summary>P7: large buildings: machine and wheel breakdowns (key piece, day).</summary>
    public const uint MachineBreakdown = 0x730;
    /// <summary>P7: large buildings: flood damage (key wheel piece, day).</summary>
    public const uint FloodDamage = 0x731;
    /// <summary>P7: industries: stage accidents (key stage, day).</summary>
    public const uint StageAccident = 0x740;
    /// <summary>P7: industries: ore yield per batch (key ore body, batch).</summary>
    public const uint OreYield = 0x741;
    /// <summary>P7: industries: kiln losses (key kiln, firing).</summary>
    public const uint KilnLoss = 0x742;
    /// <summary>P7: industries: own-caravan ties (key caravan, day).</summary>
    public const uint OwnCaravanTies = 0x743;
    /// <summary>P7: army economy: forage yield, the one forage rule (key tile, day).</summary>
    public const uint ForageYield = 0x750;
    /// <summary>P7: army economy: sutlers joining (key host, day).</summary>
    public const uint SutlersJoin = 0x751;
    /// <summary>P7: army economy: loot condition (key item, battle).</summary>
    public const uint LootCondition = 0x752;
    /// <summary>P7: army economy: a vassal's serve or pay (key vassal, season).</summary>
    public const uint VassalServeOrPay = 0x753;
    /// <summary>P7: army economy: arms caravans (key realm pair, season).</summary>
    public const uint ArmsCaravans = 0x754;
    /// <summary>P7: battle bubble: captain ties (key battle, formation, tick/40).</summary>
    public const uint CaptainTies = 0x780;
    /// <summary>P7: battle bubble: a wave's entry jitter (key battle, side, wave).</summary>
    public const uint WaveEntryJitter = 0x781;
    /// <summary>P7: battle bubble: rank-closing hesitation (key battle, fighter, slot change).</summary>
    public const uint RankClosingHesitation = 0x782;
    /// <summary>P7: battle bubble: a runner's route (key battle, order).</summary>
    public const uint RunnerRoute = 0x783;
    /// <summary>P7: cavalry: fall or jump over a fallen horse (key battle, rider, obstacle).</summary>
    public const uint HorseFall = 0x790;
    /// <summary>P7: cavalry: kick and bite target (key battle, horse, tick).</summary>
    public const uint KickAndBite = 0x791;
    /// <summary>P7: cavalry: branches (key battle, rider, second).</summary>
    public const uint CavalryBranches = 0x792;
    /// <summary>P7: cavalry: horse-holder ties (key battle, formation).</summary>
    public const uint HorseHolderTies = 0x793;
    /// <summary>P7: armies: desertion (key person, day).</summary>
    public const uint Desertion = 0x7A0;
    /// <summary>P7: armies: deserter to bandit and drift home (key person, day / band, season).</summary>
    public const uint DeserterDrift = 0x7A1;
    /// <summary>P7: armies: warband task and raid ties (key warband, day).</summary>
    public const uint WarbandTies = 0x7A2;
    /// <summary>P7: armies: persons made for a host from outside (key host, index).</summary>
    public const uint HostPersonsFromOutside = 0x7A3;
    /// <summary>P7: armies: a scout caught (key scout, day).</summary>
    public const uint ScoutCaught = 0x7A4;
    /// <summary>P7: armies: campaign target ties (key realm, season).</summary>
    public const uint CampaignTargetTies = 0x7A5;
    /// <summary>P7: armies: camp pitch jitter (key host, camp).</summary>
    public const uint CampPitchJitter = 0x7A6;
    /// <summary>P7: armies: a band of bandits robbing a village near its lair (key band, day).</summary>
    public const uint BandRobbery = 0x7A7;
    /// <summary>P7: soldiers: company loyalty (key company, day).</summary>
    public const uint CompanyLoyalty = 0x7B0;
    /// <summary>P7: soldiers: company seeding (key region, index).</summary>
    public const uint CompanySeeding = 0x7B1;
    /// <summary>P7: soldiers: changing sides (key company, war).</summary>
    public const uint ChangingSides = 0x7B2;
    /// <summary>P7: soldiers: prisoners killed by a cruel captor (key battle, prisoner).</summary>
    public const uint PrisonersKilled = 0x7B3;
    /// <summary>P7: soldiers: parole broken (key person, season).</summary>
    public const uint ParoleBroken = 0x7B4;
    /// <summary>P7: sieges: an engine shot's landing (key engine, shot).</summary>
    public const uint EngineShotLanding = 0x7C0;
    /// <summary>P7: sieges: a ladder pushed off (key ladder, try).</summary>
    public const uint LadderPushedOff = 0x7C1;
    /// <summary>P7: sieges: a missile from below meeting a merlon (key battle, projectile).</summary>
    public const uint MissileMeetsMerlon = 0x7C2;
    /// <summary>P7: sieges: sack fires, deaths, captives (key siege, house).</summary>
    public const uint SackRolls = 0x7C3;
    /// <summary>P7: sieges: a runner slipping the blockade (key siege, person, night).</summary>
    public const uint BlockadeRunner = 0x7C4;
    /// <summary>P7: sieges: siege AI ties (key siege, day).</summary>
    public const uint SiegeAiTies = 0x7C5;
    /// <summary>P7: ships: capsize in a beam sea (key ship, 20 s step).</summary>
    public const uint BeamSeaCapsize = 0x7D0;
    /// <summary>P7: ships: wreck damage (key ship, cell).</summary>
    public const uint WreckDamage = 0x7D1;
    /// <summary>P7: ships: shedding kit under water (key person, second).</summary>
    public const uint SheddingKit = 0x7D2;
    /// <summary>P7: ships: sea raid ties and size (key realm, season).</summary>
    public const uint SeaRaidTies = 0x7D3;
    /// <summary>P7: ships: persons for an arriving crew (key ship, index).</summary>
    public const uint CrewFromOutside = 0x7D4;
    /// <summary>P7: ships: a grapple's catch (key ship pair, throw).</summary>
    public const uint GrappleCatch = 0x7D5;
    /// <summary>P7: ships: a fire arrow's or pitch pot's ignition, and a burning part's spread (key ship, fire counter or 10-second step).</summary>
    public const uint ShipIgnition = 0x7D6;
    /// <summary>P7: abstract war: v2 block placement and reserve ties (key battle, side).</summary>
    public const uint BlockPlacement = 0x7E0;
    /// <summary>P7: abstract war: trample and fall in a pass (key battle, rider, step).</summary>
    public const uint TrampleAndFall = 0x7E1;
    /// <summary>P7: abstract war: count-battle rounding (key battle, step, class).</summary>
    public const uint CountBattleRounding = 0x7E2;
    /// <summary>P7: abstract war: count-host forage and siege rounding (key host, day).</summary>
    public const uint CountHostRounding = 0x7E3;
    /// <summary>P7: abstract war: the war soak's world variation (key world, year); never drawn by a game started from the menu.</summary>
    public const uint WarSoakVariation = 0x7E4;
    /// <summary>P7: chariots: a trampling horse's hooves on the man in its path (key chariot, second, horse).</summary>
    public const uint ChariotTrample = 0x7E8;

    /// <summary>P8: ambitions: means tie-breaks (key hero id, day).</summary>
    public const uint AmbitionMeansTies = 0x800;
    /// <summary>P8: endings: epilogue variant choice (key run id, beat index).</summary>
    public const uint EndingEpilogueVariant = 0x810;
    /// <summary>P8: landmarks: landmark placement (placer v2).</summary>
    public const uint LandmarkPlacement = 0x820;
    /// <summary>P8: NPCs: NPC placement.</summary>
    public const uint NpcPlacement = 0x828;
    /// <summary>P8: bestiary: lair placement.</summary>
    public const uint LairPlacement = 0x830;
    /// <summary>P8: bestiary: monster behaviour.</summary>
    public const uint LairMonsterBehaviour = 0x831;
    /// <summary>P8: bestiary: a carried torch put out by the rain (key the game minute and the carrier; draws from 1,000).</summary>
    public const uint TorchRainOut = 0x832;
    /// <summary>P8-LM-4: NPCs: the region an unique NPC may live in outside the home region (key the NPC and the region id).</summary>
    public const uint NpcDomain = 0x838;
    /// <summary>P8: live war: ladder pushes.</summary>
    public const uint LadderPushes = 0x850;
    /// <summary>P8: live war: a fire arrow's draw to light the thatch, a sail or dry timber it hit (key the shot's serial).</summary>
    public const uint FireArrowIgnite = 0x851;
    /// <summary>P8: harbours: a generated harbour's quay front, stone or timber (key settlement id).</summary>
    public const uint HarbourPlacement = 0x860;
    /// <summary>P8: harbours: a calling ship's crew as persons (key call id, crew index).</summary>
    public const uint ShipCallCrew = 0x861;
    /// <summary>P8: live war: who yields when an abstract storm takes the town (key siege id, day).</summary>
    public const uint StormYield = 0x862;
    /// <summary>P8: live war: captain approach.</summary>
    public const uint CaptainApproach = 0x858;
    /// <summary>P8: live war: boarding jumps.</summary>
    public const uint BoardingJumps = 0x859;
    /// <summary>P8: war's toll: flight choice.</summary>
    public const uint WarFlightChoice = 0x880;
    /// <summary>P8: war's toll: return.</summary>
    public const uint WarReturn = 0x881;
    /// <summary>P8-EA-1: the economy and growth audit: a prospector's find of a new ore body (key the game year and the mineral; draw 0 the find, 1 the settlement, 2 the tonnage, 8 and up the tiles).</summary>
    public const uint ProspectFind = 0x8A0;
    /// <summary>P8-TW-1: town walls: a generated wall unit's state from the town's history (key the settlement id, the unit index; draws from 100).</summary>
    public const uint TownWallState = 0x8B0;
    /// <summary>P8-LV-4: castles: a castle curtain unit's state from its seat's history (key the settlement id, the unit index; draws from 100); a town circuit keeps 0x8B0.</summary>
    public const uint CastleState = 0x8B1;
    /// <summary>P8-LV-4: castles: a castle's bailey length (key the seat settlement and the castle's index; draw 0).</summary>
    public const uint CastleSite = 0x8B2;
    /// <summary>P8-LV-1: living wildlife: a game cell's herd species (key the cell and the year-season).</summary>
    public const uint WildHerdSpecies = 0x8C0;
    /// <summary>P8-LV-1: living wildlife: whether a cell holds a wolf pack, and its size (key the cell and the year).</summary>
    public const uint WildWolfPack = 0x8C1;
    /// <summary>P8-LV-1: living wildlife: a herd's waypoint for a ten-minute block (key the herd id and the block).</summary>
    public const uint WildWaypoint = 0x8C2;
    /// <summary>P8-LV-1: living wildlife: a member's fixed offset in its herd, and a settlement's yard layout (key the animal id).</summary>
    public const uint WildMemberOffset = 0x8C3;
    /// <summary>P8-LV-1: living wildlife: the hunter's shot at a stalked animal (key the animal id and the game minute).</summary>
    public const uint WildShot = 0x8C4;
    /// <summary>P8-LV-1: living wildlife: a wolf pack's kill (key the pack id and the six-hour block).</summary>
    public const uint WildPredation = 0x8C5;
    /// <summary>P8-LV-2: fishing by hand: the luck of an hour's cast (key the tile and the game hour; draw the gear).</summary>
    public const uint FishCast = 0x8C6;
    /// <summary>P8-LV-2: fishing by hand: the luck of emptying a trap or the weir (key the cell key and the game hour; draw the gear).</summary>
    public const uint FishTrapLuck = 0x8C7;
    // 0x8B0..0x8DF belong to other Phase 8 parts. P8-LV-5 (bees, contests and minstrels) takes 0x8E0 upward.
    /// <summary>P8-LV-5: bees: swarming, catching and the winter (key the year and the hive or swarm; draw 1 the swarm, 2 the winter, 100 and up a neighbour's catch, 1000 and up the hero's).</summary>
    public const uint BeeWinter = 0x8E0;
    /// <summary>P8-LV-5: bees: who takes up the keeping of bees, and his skill and skeps (key the year and the settlement or the person).</summary>
    public const uint BeeKeeping = 0x8E1;
    /// <summary>P8-LV-5: minstrels: who takes up the lute, his instrument and his skill (key the year and the settlement or the person).</summary>
    public const uint MinstrelRecruit = 0x8E2;
    /// <summary>P8-LV-5: contests: an arrow's miss at the butts (key the contest and the person; draw the end, the arrow and the axis).</summary>
    public const uint ArcheryMiss = 0x8E3;
    /// <summary>P8-LV-5: contests: the wrestling bracket and the rating draw of a bout (key the contest and the round).</summary>
    public const uint ContestBracket = 0x8E4;
    // P8-LV-3 (gambling and the stews, docs/specs/phase8/20-gambling-and-stews.md): block 0x8D0..0x8D7
    /// <summary>P8-LV-3: a lord's stance on a vice (key the fief and the vice).</summary>
    public const uint ViceStance = 0x8D0;
    /// <summary>P8-LV-3: whether a cheat at the table is seen (key the day, the cheat and the opponent).</summary>
    public const uint CheatSeen = 0x8D1;
    /// <summary>P8-LV-3: a game's roll and a gaming house's patrons (key the day and the house or the player; draw 0 the roll, 8 and up the patrons).</summary>
    public const uint GameRoll = 0x8D2;
    /// <summary>P8-LV-3: the townsfolk's stakes in a betting pool (key the pool).</summary>
    public const uint PoolStakes = 0x8D3;
    /// <summary>P8-LV-3: a raid on a house the law does not allow (key the day and the house).</summary>
    public const uint ViceRaid = 0x8D4;
    /// <summary>P8-LV-3: a patron of the baths falls ill (key the day, the house and the household).</summary>
    public const uint StewsIllness = 0x8D5;
    /// <summary>P8-LV-3: a cockfight: whether a pit is held, the birds and the winner (key the season and the settlement or the pit).</summary>
    public const uint Cockfight = 0x8D6;
    /// <summary>P8-LV-3: an NPC opens a gaming house or the baths (key the season, the settlement and the vice).</summary>
    public const uint ViceOpening = 0x8D7;
    // 0x8F0..0x8FF is the Phase 8 reserve (overview 6): nothing is assigned there.

    /// <summary>Stream ids that two named uses share on purpose, with why their draws never meet.</summary>
    public static readonly (string A, string B, string Why)[] SharedPairs =
    [
        (nameof(MarketOrder), nameof(MoneySeed), "the seed money draws once at tick 0 before day 0; sessions run at the market's open hours (never hour 0 of day 0)"),
    ];
}
