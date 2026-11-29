# P8-LV-2: fishing by hand

Status: spec, written before the code. Overview row: `00-phase8-overview.md` section 2.6 (P8-LV-2). Tests LV2-1 to LV2-14 in `tests/Ravensguard.Sim.Tests/Travel/FishingByHandTests.cs`.

## 1. The rule

One book, as with hunting (`19-living-wildlife.md` section 3). The water's fish stock is the tile's `ResourceKind.Fish` row (grams; lake 150 kg an acre, river 40 kg, sea 200 kg; +25% of the deficit a season, x0.4 in winter, plan 4A.1). Everything the hero lands is taken off that row first, then made as `fish_fresh` (reason `Caught`). What the pack or the boat's well has no room for goes back on the row. No stock figure, fisheries number or Mint call changes: the fisheries' shore rate (`fishing_shore`, 4,000 g a worker a day, season row `[1000, 1000, 1000, 400]`, floor 30%) is read from content and is the hero's rod rate too.

## 2. The catch

Grams a hour of work: `rate / 8 x gear x season x weather x skill x stock x water x luck`, floored at each step (the chain of `Extraction.GramsPerWorkerHour`: skill is `800 + 4 x level`, stock is `min(1000, stock x 100 / (cap x 30%))`, so the catch thins as the water is fished below 30% of its cap).

| Gear | How | Per hour (before the factors) | Water |
|---|---|---|---|
| Hand line | a line and a hook, no rod | 600 pm of the shore rate | lake 1000, river 900, sea 1100 pm |
| Rod and line (`fishing_rod` in the pack) | an hour on the bank | 1000 pm | same |
| Net (`fishing_net` in the pack) | an hour casting or hauling | 1800 pm | same |
| Boat (the hero's own, afloat) | an hour from the boat | the boat's crew rate: 12 kg a crew a day / 8 | same |
| Fish trap, eel trap, fish weir | built pieces, emptied by the hero (section 3) | per day: 1,500, 1,000 and 6,000 g | trap: lake 1000, river 1100, sea 700; eel: lake 1000, river 1100, sea 500; weir: lake 500, river 1100, sea 800 |

Season is the extraction row (winter x0.4); the eel run lifts the eel trap in autumn (x1500) and drops it in winter (x200). Weather: a blizzard stops line and net work, heavy rain and thunder cut them to 700 pm. Luck is 850 to 1150 pm, stream 0x8C6 keyed on the tile and the game hour, the draw the gear. A tile with no fish row, or none within one tile of the hero, is no water: nothing is taken.

## 3. Traps and the weir are pieces

`fish_trap` (wicker basket), `eel_trap` (a long wicker pot) and `fish_weir` (stakes and wattle in a V) are build pieces (`content/base/build/pieces_zz_p8_fishing.jsonc`), built by hand in build mode like every piece. They need no other system: a piece is a built cell, and what it has caught is worked out when the hero comes to empty it. `TravelState.FishEmptied` holds the game second each was last emptied (a piece never emptied counts from `BuiltSec`). On emptying: the hours since then, at most the hold (48 h for a trap, 72 h for the weir), times the per-day rate over 24, with the season, stock, water and luck (0x8C7 keyed on the cell and the hour) factors; the grams come off the water's row and go into the pack. Fish left in the water past the hold are never taken from the stock, so nothing is lost off the book. A piece with no water within a tile gives nothing and says so.

## 4. Skill by use

`Progress.Use` with the use `fish_hour` (skill `Fishing`, difficulty x100 60, cap level 80): task difficulty 15 hand line, 25 rod, 35 net, 40 boat, 20 trap, 30 weir. Used once per hour fished and once per emptying, at the barrier, as the practice yard does. The hero's level also sets the skill factor in section 2.

## 5. Spoilage, salt, smoke, sale

Fresh fish rots by the existing `fish_fresh` class (300,000 ppm a day in a house, about 3 days). The hero cures it with two hands-on recipes in the craft screen: `salt_fish_hand` (5 kg fresh and 1 kg salt for 4.25 kg of `fish_salted`, the tub's 100 to 85 ratio) and `smoke_fish` (5 kg fresh and 1 kg of firewood over 18 hours at a hearth for 2.7 kg of the new `fish_smoked`, which keeps like cured meat). `make_fishing_rod` and `make_fishing_net` make the two tools. Selling is the existing trade (fish is a normal good). `fish_smoked` carries no relish tag, so households do not eat it and the needs book is unchanged; the hero's camp meals take it by its food measure.

## 6. In the street view

The fish key (Shift and `;`) and Q > Fish here: an hour at the water's edge with the best gear in the pack (net, rod, else hand line), or the hero's boat when he is driving one afloat, as a camp job like the hour's hunt; with a trap or the weir within 4 m the key empties it instead. Toasts say what came in, the water's state and the skill.

## 7. Streams, saves, cut

Streams: 0x8C6 a cast's luck, 0x8C7 a trap's luck (0x8C8 to 0x8CF free). The travel save gains optional keys (`FishEmptied` as two parallel arrays, key 37 and 38); the file stays v8.

Cut: a live fish in the water (rod bobbing, bites as a mini-game) and a spawned sprite for a trap (the piece's own cell is drawn by build mode); river current and depth for the weir's site (the water row is the whole of "water"); a net that wears out; the hero's crew sharing a boat's catch (the hero fishes alone: crew 1).
