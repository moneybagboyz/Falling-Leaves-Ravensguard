# P8-LV-5: bees, fair contests and minstrels

Status: design, written before the code (plan section 4: spec, then tests, then implementation). Part of Phase 8 section 2.6 (added 28 Nov 2026). Branch `p8-lv-5`.
Conventions are the Phase 8 ones: integer maths only, counter-based `DetRng` streams, stable-id iteration, saves stay v8 with optional additive keys, money closed (no new Mint call; every coin is a transfer between real purses), economy tuning untouched.

## 1. What is built

Three small systems in `Sim/Leisure/`, one book each, one optional save section (`"leisure"`), one hourly link (`LeisureLink`, attached with the Phase 6 links), run at hour 0 of each day.

| Part | Reuses | New |
|---|---|---|
| Bees | build pieces (`skep`, `bee_garden` in `build/pieces_zz_p8_bees.jsonc`), the weather (`RegionWeather` daily mean and rain), households' stores and purses, `SkillBook` (a new skill, `Beekeeping`, grows by use), the ledger (door sales), businesses with a candle table (chandlers), the chronicle | `BeeBook`, `BeeRules`, `Beekeeping` |
| Contests | `FairBook` (the fair days and `ContestPurse`), the fief treasuries, the tournament pattern (escrow chest, entry fee, purse paid from the escrow as the record names the winner), `FightWorld.AimSigmaFor` (the one aim rule), `FightSetup.Wrestling` (a bare-handed practice bout) | `ContestBook`, `Contests`, `ArcheryButts` |
| Minstrels | `RumourCarriers.Deliver` (a minstrel carries what he holds), taverns' and fiefs' purses, `SkillBook` (a new skill, `Minstrelsy`), instruments as goods | `MinstrelBook`, `Minstrels` |

New content: goods `honey`, `beeswax`, `yeast`, `mead`, `wax_candles`, `fiddle`, `lute`, `harp`; craft recipes `brew_mead` (honey, water, barm; an unattended ferment of ten days) and `dip_wax_candles`; pieces `skep` and `bee_garden`; chronicle types `honey_year`, `hive_lost`, `swarm_taken`, `contest_announced`, `contest_won`, `minstrel_kept`; rumour and deed rows for the contest.

## 2. Bees (BM-1 to BM-9)

- **Hive.** A `Hive` belongs to a keeper (a person), at a settlement, optionally at a built cell: a hive the hero stocks stands in a `skep` piece and is lost when the piece is no longer standing. It has a strength (0 to 1,000 pm) and honey stores in grams.
- **The year** (60 days; spring 1 to 15, summer 16 to 30, autumn 31 to 45, winter 46 to 60): day 3 NPC households take up bees; day 12 a strong hive may cast a swarm, which lives on the book until day 17 and is caught by the keepers of the place or by the hero; day 31 the **harvest**; day 32 the honey and wax are sold; day 60 the **winter check**.
- **Forage** from the weather of days 1 to 30: a flying day is mean 12 C or more and rain under 1 mm; `weighted = spring flying days + 2 x summer flying days` (0 to 45); `forage = weighted x 1000 / 27` (a usual year is about 1,000; a cold wet one half that), halved again by a drought (summer rain under 5 mm in all); each `bee_garden` near the keeper adds 120 pm (at most 3).
- **Yield.** `grams = 9,000 x forage x strength x (900 + 4 x skill) / 10^9`. The hive keeps `WinterNeedG` = 6,000 g; the keeper takes what is above it and 1 g of wax in 10 of honey taken. A year too poor to leave the hive its winter stores is a **poor honey year**: nothing is taken and the colony may starve.
- **Winter.** A hive survives with `920 - cold - hunger` pm (`cold` 15 per winter day at or under -5 C; `hunger` the shortfall of the stores against the need, up to 600), drawn on stream 0x8E0. Survivors regain 200 strength.
- **Goods and money.** Honey and wax are made (`CreateReason.Harvest`) into the keeper's household store. They are sold to neighbours at the base price, a household buying up to 400 g when it holds 600 mites or more (a transfer household to household); a chandler (a business with a `candle_table`) buys wax into its store and dips it into wax candles in batches of 10 kg; the lord's chapel (the fief treasury) buys candles in winter and burns them. Nothing is minted.
- **Keeping.** NPC keepers are households that take up bees (stream 0x8E1) and are recorded in the book (their occupation does not change: it is a side calling). The hero stocks a skep from a swarm he caught (skill roll) or bought (a transfer to a keeper), and takes his own honey at the harvest by `Beekeeping.Harvest`.

## 3. Fair contests (BM-10 to BM-18)

- **Holding.** On the announcement day (`DaysUntil` equal to 7) each settlement that holds a fair whose `contests` list has `archery` or `wrestling` puts the purse (`FairBook.ContestPurse` x 100 mites) from its fief treasury into an escrow chest; when the treasury cannot pay, a patron (the richest household of the place, holding at least 10 times the purse) does. The escrow also takes each entry fee (a ledger transfer). A contest with fewer than two entrants is called off and everything goes back.
- **Entering.** The hero or an NPC (the place's best archers or wrestlers fill up to 8 places on the fair day, each paying his fee).
- **Archery at the butts.** Three ends of three arrows at 20 m; each arrow's miss is drawn from the one aim rule (`FightWorld.AimSigmaFor` with the Archery skill, stream 0x8E3) and scored by rings (5 within 100 mm to 1 within 500 mm). The best total wins; a tie shoots off, and the lowest id wins after 4 shoot-offs.
- **Wrestling.** An 8-place bracket drawn on stream 0x8E4. A bout between two NPCs is fought by the rating draw (as the tournament's), with the rating from the Melee skill; a bout with the hero is fought through the fight resolver (`FightSetup.Wrestling`, practice rules: blunted, three clean falls, yield at pain), and its result is taken only from that fight's record (`ReportBout`).
- **The purse** is paid from the escrow to the winner as the records name him (`ContractPay`); a chronicle entry `contest_won` carries a rumour and, when the hero wins, a deed (renown).
- **Training.** Every arrow shot and bout fought uses the skill (`SkillBook.Use`).
- **Betting hook.** P8-LV-3 owns betting. `LeisureWorld.ContestOpened` and `ContestSettled` are the two hooks; a contest exposes its entrants and each entrant's odds (`Contests.OddsPm`). Nothing here takes a bet. (P8-CL-2 wired them: `Vice/ContestBets.cs` opens a pool at the announcement, fixes the odds at the draw through the new `ContestDrawn` hook, pays at `ContestSettled` and gives the stakes back at `ContestCancelled`; see `20-gambling-and-stews.md`.)

## 4. Minstrels (BM-19 to BM-26)

- **A minstrel** is a person (the hero or an NPC) with a performance skill (`Minstrelsy`) and an instrument (a lute, harp or fiddle: goods; the hero must carry one, an NPC's is on his row).
- **Playing.** A performance in a tavern is paid by its keeper from the tavern's purse (`wage = unskilled day x (50 + skill) / 100`, at most a third of the purse), with a meal from its store (bread and ale); the audience adds small gifts (up to 6 households, 1 to 5 mites each). At a fair a minstrel earns gifts only. A hall's lord may keep a minstrel: a stipend each season from the fief treasury, and the minstrel plays in the hall.
- **Tales.** After a performance the minstrel tells what he holds to the audience through `RumourCarriers.Deliver`: a minstrel carries news from town to town on his circuit.
- **Growth.** Each performance uses the skill (difficulty 40); a better player earns more.
- **NPC minstrels** take up the trade on day 3 (stream 0x8E2), one per large settlement at most, and walk a circuit of the three nearest towns.

## 5. Determinism, saves and hashes

- Streams: 0x8E0 winter survival and swarming, 0x8E1 who takes up bees, 0x8E2 who takes up the lute, 0x8E3 the arrow's miss, 0x8E4 the wrestling bracket and its rating draws.
- The `"leisure"` section is optional and written only when a book holds something, so a world that never ran it keeps its bytes; `Beekeeping` and `Minstrelsy` are left out of a hero's saved skills until trained.
- Nothing is placed at world generation, so no continent, region, people or landmark hash moves; the trails move (new content; a new daily hook).

## 6. Cut or deferred

- The Game front end is built in P8-LV-UI: `UI/LeisureScreen.cs` (the hives and the harvest, the fair's contests with entry and the round at the butts, the minstrel's tavern, fair, hall and circuit), opened from the Q menu with its own Leisure input context. Placing skeps and bee gardens stays in build mode. Left out: the butts and the ring drawn on screen (the round is scored by the sim and shown as a number), and the hero's wrestling bouts, which the sim fights at the day's end.
- Betting (P8-LV-3).
- NPC brewers' mead: the recipe is for the hero and any crafter; no business recipe was added (it would move the economy's tuning).
- A bees-in-the-wild model beyond the swarm: wild colonies come only as swarms.

## 7. Tests (tests/Ravensguard.Sim.Tests/Leisure)

BM-1 forage from weather: a cold wet year yields about half a good one. BM-2 yield, harvest and wax. BM-3 a poor year takes nothing and starves hives. BM-4 winter survival is drawn and deterministic. BM-5 swarm and catch. BM-6 door sale and chandler purchase move coin and mint none. BM-7 save round trip. BM-8 piece loss kills the hive. BM-9 hero skill grows by use. BM-10 announcement escrows the purse. BM-11 called off when under two. BM-12 archery scoring follows skill. BM-13 wrestling bout runs through the fight. BM-14 purse paid to the winner, escrow empty. BM-15 forged report refused. BM-16 patron fallback. BM-17 hook fires. BM-18 deterministic across two runs. BM-19 tavern pay is a transfer. BM-20 the meal is a move of goods. BM-21 tales delivered. BM-22 skill grows. BM-23 hall stipend. BM-24 no purse, no pay. BM-25 save round trip. BM-26 the sink: no Mint call added (EA7 list), ledger conserved over a run.
