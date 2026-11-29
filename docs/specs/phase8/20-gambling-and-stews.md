# P8-LV-3: gambling and the stews

Part of the 28 Nov 2026 additions (overview 2.6). Decided with the user: **grounded and off-screen**. Gambling is a pastime with a house edge and a crime of cheating. The stews are a licensed, taxed or raided business, a source of rumours and disease, with nothing explicit shown (one line of text, as the slave trade is shown). Money stays closed: every stake is a transfer between real purses, the house's edge is a transfer, and nothing is minted or burned (no `Mint` call is added).

## 1. Rules

**The law.** Each culture names a stance for each vice (`gaming`, `stews` in `cultures.jsonc`): `free` (nobody asks), `licensed` (the lord's licence is bought each season; an unlicensed house is raided) or `banned` (any house is raided). A fief's lord may differ from his culture: an AI lord's stance is drawn once from his fief (stream 0x8D0, keyed on the fief and the vice), tightened one step when his religion's doctrine `vice_view` is `condemn`; a hero lord sets his own fief's stance by command. The effective stance of a place is read by `ViceLaw.StanceAt`.

**Gaming (pure play).** The hero sits at a tavern or den against a townsman: `dice` (luck: even odds), `tables` (skill: the odds follow the two players' Wits, 350 to 650 permille) or a cockfight pit. Stakes go purse to purse (`TransferReason.Wager`). Loaded dice raise the hero's odds by 150 permille and are a crime, `cheating`: the opponent and up to two grown kin of his household at the table see it when the opponent's Perception (Wits for a table) beats the hero's Stealth plus 20 on a draw (stream 0x8D1, keyed on the day and the two ids). A seen cheat forfeits the stake and is committed through `CrimeSystem.Commit` with those witnesses, so the hue, report, bounty and sentence machinery of Phase 6 apply (the culture's own punishment key, else a fine). An unseen cheat writes nothing.

**Betting.** A bout of a fair's tournament, a cockfight in a pit, or any contest a later part registers is a **pool** (parimutuel): each bettor's stake goes into the pool's own purse; townsfolk add stakes by rating (stream 0x8D3); when the bout is decided the pool, less a 5 percent rake that goes to the town's treasury (the betting duty), is shared among the winning side's stakes by size. A pool with no winner stake returns its stakes. Nothing is created: stakes in, shares and the rake out.

**The gaming house** (business kind `gambling_den`, founded by the hero or opened by an NPC innkeeper in a town that does not ban it). Each day a few patrons of the town (stream 0x8D2: households drawn by index, one in thirty of the people, at most twelve) play the house at even money for a thirtieth of the household's coin (10 to 150 mites); the patron wins 475 times in 1,000, so the house's edge is 5 percent, paid from and to the den's box (a house cannot pay out more than its box holds). A quarter of the day's takings goes to two households of the town as the dealers' and attendants' wages (`Wage`). The owner is paid what the box holds above its keep at each season's start. A season's takings are taxed where the stance is `licensed` (a licence fee to the fief treasury, `TransferReason.Fee`).

**The stews** (business kind `bathhouse`, shown as "the baths" in the UI). A patron in 120 of the town's people (at most six a day) pays a fee of 40 mites into its purse each day. Licensed houses pay the licence and the lord's tax each season. Where the law is `banned`, or `licensed` and unpaid, the guards raid it (a daily chance of 1 to 15 percent by the guards of the place, stream 0x8D4): the box is fined 400 mites to the treasury, a guard swears to the owner's crime (`unlicensed_gaming` or `unlicensed_stews`, through the crime book: report, bounty, arrest, trial) and the house closes on the second raid. Each visit has a 6 in 1,000 chance of the bloody flux (existing illness, onset note `ch_note_ill_stews`; stream 0x8D5; 3 in 1,000 with a physician in town); three cases in a month in one house closes it by the lord's order. The chronicle names each step; rumours follow (`stews_opened`, `stews_raided`, `stews_sickness`, `den_raided`, `cheat_caught`).

**The faith.** The doctrine's `vice_view` (`accept`, `frown`, `condemn`) sets the piety cost of the hero's patronage and the standing deed `vice_patron` (religion standing). A `condemn` religion's lords tighten their stance.

**The hero.** Commands (tag `vc:`): `dice`, `tables`, `bet`, `law` (a lord sets his fief's stance), `licence` (buy the season's licence for his house), `visit` (patronise the baths: the fee, a draw for illness, the piety and standing cost, one line of text). Founding goes through the ordinary business founding with the new kinds (they need no stations, only a building he may use and a stance that allows it).

## 2. Existing parts reused
Tavern lots and the business system (`gambling_den`, `bathhouse` are `late`, `founded_only`, salaried kinds); the ledger; `CrimeSystem.Commit` and the culture's punishment keys; tournaments' bouts (`ContractBook.Tournaments`); the disease book (`IllnessKind.Flux`); the chronicle and rumour rows; the faith's doctrine and deed table. Nothing is placed at generation, so the continent, region and history hashes do not move; NPC houses open at run time.

## 3. State and saves
One optional section `vice` (registered in `Phase8Saves.SectionNames`; absent while the book holds nothing; the format stays v8; the overview's two-line list of Phase 8 sections gains it): per house row (business, vice, licence season, raids, sick cases, takings), fief stance overrides, pools and bets, cockfight pits, counters. Never saved: the stance of a place (derived).

## 4. Tick and RNG streams
The system `vice` runs in the daily phase (hour 0: the houses, the season's openings and pits) and the slice phase (every hour: pools opened for the fair's bouts, pits fought at 18, pools settled), order 5,245. Transfers use the appended reason `Wager` (stakes, shares, a house's takings and the baths' fees) and the existing `Fee` (licence, betting duty), `Fine` (raids), `Wage` (upkeep) and `Dividend` (the owner).

Streams 0x8D0 to 0x8D7:
0x8D0 lord's stance, 0x8D1 cheat sight, 0x8D2 den patrons, their rolls and the hero's games, 0x8D3 pool stakes, 0x8D4 raids, 0x8D5 illness, 0x8D6 cockfight (birds, winner), 0x8D7 NPC house opening.

## 5. Cut or deferred
The Game screens (the tables, the bets, the law and the houses) are built in P8-LV-UI: `UI/ViceScreen.cs`, opened from the Q menu (Dice, bets and the baths), with its own Vice input context. Wrestling and archery pools wait for P8-LV-5's contest events (a pool is registered by id, so they plug in); the minstrel's and the church's sermons against the stews.
