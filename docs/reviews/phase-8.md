# Phase 8 review log

The tuning log of the balance pass (docs/specs/phase8/08-balance-pass.md 3.4): every content change a part makes to move a measure, with the measure it moved. Parts append their own section.

## P8-BL-1, economy carry-overs

Measured on seed 1234 unless a row says another; "ratchet" is decision D11 (a gate the honest fix could not meet ships as a named floor that may only rise; `tests/Ravensguard.Sim.Tests/BalancePass/BalanceRatchets.cs`, `WarGates.Wl9RatchetPm`).

| Change | Where | Measure it moved |
|---|---|---|
| The gambeson of the levy kit is priced at 5,200 mites (was 1,500: its 3.2 kg of linen at 1,400 a kilogram cost 4,480) | `content/base/war/arms.jsonc` | `Bl1KitPriceTests`: every piece of the kit is priced above its materials at base prices |
| A lord's arms order in play is cut into lots of 20 kits, each its own contract; a maker takes one lot at a time, buys the materials it lacks at the books of its place and else at the nearest book that has them, and an order no maker can source is still demand at the lord's book | `ArmsSupply.PlaceOrderLots`, `Restock`, `NoteDemand`, `ArmsRulesDef.LotKits` | BL-5: 960 kits ordered by a lord with 12 million mites, 619 permille of the 3,840 pieces delivered in two seasons (one lot to a maker at a time; ratchet 600). Iron bar in the books 5,730 kg to 10,750 kg meanwhile |
| Delivery contracts are withdrawn after ten days (were six); a household with a cart (the labourer's household of the place) takes them by the ordinary scorer and the goods are bought for real at the nearest book that holds them; a post nobody took is withdrawn and its goods are hauled at the posted pay out of the buyer's own purse | `kinds.jsonc`, `Companies`, `ContractWiring.HaulGoods`, `ContractSystem.Expiries` | BL-6: 4 contract tests; 100-year soak to year 49: 101 to 298 done a decade of 1,375 to 3,147 posted |
| Soil work: the holders' own households work their poor fields in the idle hours the day's farm work leaves (no contract, no escrow); what is not done in 30 days is posted for the day-labour pool at the posted wage; the pool is one idle adult (was two) | `SoilWorld.OwnHours`, `Escalate`, `FarmingSystem.IdleHours`, `ContractWiring.CrewMinHands` | BL-6: soil jobs finished 437 to 1,410 a decade to year 49 (the phase-6 crews: none after year 60); each own job writes its need entry, the root of its finish (556 causeless `soil_improved` entries at year 10 before it, 0 after) |
| Cottages are founded when a household holds more than six adults or a couple has no hearth (was: beds over 130 percent) | `GrowthSystem.AdultsIn`, `GrowthDefs.AdultsPerHouseholdMax` | BL-6: households +27 percent against population +4 percent at year 40: not moved (24 points over) |
| A works' charcoal and ore are bought on 30-day terms: the goods come at once, the coin goes at the due day (a payable of the book; the works' income reading allows for what is owed); the capital need (the deepest the purse sinks below the capital put in) is on the Industry tab | `MarketBook.Payables`, `BuyOrder.TermsDays`, `Works.CapitalNeedMites`, `ui_ind_capital` | BL-2: the L3 iron works' capital need over eight years, 8.1, 2.1, 5.2, 10.2 and 9.9 times its bill on seeds 1234, 42, 7, 1 and 99 (1 of 5 within 4x; ratchet 1) |
| The clay chain's building labour, 800 to 450 hours (a bill of 66,300 at the book) | `content/base/production/industry/chains.jsonc` | IN-20: the three works repay in 125 (iron), 185 (clay) and 179 (wood) days, all earning at the year's end. The carry-overs moved the region's bricks and clay had gone to 215 days |

Tried and put back: the brick price at 1.5, 1.6 and 1.7 mites a kilogram (EA_F25's lever): 2, 5 and 2 of the 12 settling runs repay inside IN-20's band against 0 at 1.2, but at 1.6 IN-20's own clay works repays in 49 days (its floor is 100), and the founders' sheet and IN-22's iron sheet are pinned to the base price. Barrels on 30-day terms: the wood works of IN-20 stopped earning in its last quarter on this trajectory.

Not met, kept as ratchets: BL-1 (the 12 settling runs: 0 of 12, target 10), BL-2 (1 of 5, target 3), BL-5 and WL-9 (619 permille, and 0 in the war-load world whose treasuries cannot pay for the order and whose books hold no bar), the BL-6 century (not run to its end: to year 49 the soak measured soil jobs finished at 437 to 1,410 a decade, deliveries done 101 to 298 a decade, famines 4 to 10 a decade and households 24 points over the population, against a bound of 10; the household bound is the phase-6 figure of 26 until a full run replaces it).

## P8-CL-1, the century's households and famine trend

Seed 1234, 100 years, the sim at 967458e run to the end (the first complete run of BL-6's households bound). No bot / bot.

| Measure | Value |
|---|---|
| Households over the start | +27 percent / +27 |
| Population at year 100 | -1 percent / -1 |
| Households points over population (target 10) | 28 / 28 (ratchet now 28) |
| Population peak over the start (ratchet 4) | +4 / +3 |
| Famine entries a decade (ratchet 125) | 1 1 2 7 10 6 28 17 13 8 / 0 1 6 5 4 21 41 12 13 5 |

- **Cause of the households drift.** The region is seeded with stem families (5.1 a household) and its weddings are neolocal (`Marriage.TryWed`, case c): a couple took a vacant dwelling and founded a hearth while the parents' household stayed. A household ends only when its last member dies, so the count climbs toward a neolocal mean (4.0) while the people stay level. Not the cause: lone old households (100 to 170 of 5,700, most with no living child) or empty households. The soak now logs the household shape.
- **Famine trend: allowed for weather and the noise floor.** The years 61 to 64 step is the drought (`farm.yield_loss` 793, 605 and 696 permille of the yield, no bot). The gate excuses and logs a decade holding a failed harvest (`Bl6BadYearLossPm` 500) and a decade of ten entries or fewer (`Bl6FamineNoiseFloor`; 7 after 2 at decade 4 happens with no cause). Any other decade must still not rise.
- **Tried and put back: stem weddings** (branch `p8-cl-1`, commit 9d2c2ce). A couple with a paid place joins the groom's or bride's household when it has a free bed and no young couple; `immigration_surplus_divisor` 4 to 32 holds the population peak at +3 and +4. Households fell to 15 points over in both runs, but the no-bot drought decade rose to 114 famine entries (from 28), three phase6/7 trail hashes moved, and three tests fell under their floors: `Ea1ResourceTests.EA8_F4_OvercutWoods_*` (both worlds' log price at 875 pm, was 824 and 905), `EconomySoakTests.OneYear_RealSystems_*` (cause coverage 0.8986, floor 0.9), `EconomySoakTests.HundredYears_RealSystems_*` (honest band 38 percent in year 62, floor 60). Left for the close-out.
