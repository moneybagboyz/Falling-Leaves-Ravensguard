# Phase 8 scale audit: every blueprint against a historical footprint (P8-LV-4)

Part P8-LV-4. The spec is `docs/specs/phase8/23-scale-audit-and-castles.md`; the table below is the same data the test `tests/Ravensguard.Sim.Tests/Building/ScaleAuditTests.cs` holds (a new building plan with no row there, or outside its row, fails CI).

## 1. Method
A plan's footprint is its ground-level rows' outer size in metres (a cell is a metre, plan 2.9). "Long" is the longer side and "short" the shorter. For each building type the range is the outer size medieval examples of north-west Europe, 11th to 14th century, fall in: cruck and aisled cottages of 5 to 10 m by 3 to 6; longhouses of 12 to 32 m by 4 to 8; burgage houses with a frontage of 4 to 8 m and a depth of 8 to 16; parish churches of 15 to 45 m by 7 to 20; tower keeps of 12 to 30 m a side (Hedingham about 18 by 14, Rochester about 21 square); aisled and tithe barns of 15 to 60 m by 7 to 16 (a farm barn of 15 to 25, Cressing Temple's barley barn about 36 by 12, Great Coxwell's tithe barn about 46 by 14, Harmondsworth about 58 by 12); post and tower mills of 4 to 10 m. The ranges are deliberately wide: the audit finds a plan that is wrong by a factor, not one that is wrong by a metre. Industry tier plans (`tier_*`: open-ground yard strips, not buildings) and room templates (rooms, not buildings) are outside it.

## 2. Findings
1. **One plan out of range: the barn.** `barn` is 12 x 7 m against 15 to 40 m. A byre, a hay barn and a granary at this size are right, but the barn that holds a village's harvest, a threshing floor and the plough-oxen under one roof is not. Fixed behind `barn_scale` (section 3).
2. **Two plans at the edge of their range, kept:** `granary` (6 x 6 m: the low end of a granary, whose big form is `granary_depot` at 22 x 12) and `barn_farm` (16 x 9, the new farm barn: the low end of a barn, right for a farmstead).
3. **The keep is small for a great lord.** `keep` is 15 x 15 m with four floors and a cellar: a baronial tower keep, inside the range but at its small end (great keeps are 20 to 30 m). It is the castle's keep in this part; a larger keep is cut (section 5).
4. **The great hall is small for a seat.** `manor_hall` is 16 x 9 m and fits a manor, not a great lord's hall (20 to 30 m long); the castle has its own `castle_hall` of 22 x 10 m.
5. **`wall_corner_tower` (14 x 14 m) is larger than a tower (6 to 12 m across) because the plan also holds the two stubs of wall it joins;** the generated circuits' own towers (7 x 7 m) are in range. Left as it is.
6. **Everything else is inside its range**: cottages, longhouses, burgage houses, manors, churches, mills, workshops and the great industry plans (the ropewalk at 120 m, the manufactory hall at 26 x 14 m).
7. **The generated lots hold the new barns.** A village's barn lot is a slot 20 m wide and 40 m deep: the 40 x 12 m tithe barn fits it turned long ways (every barn lot of both test regions "fits"), and the 16 x 9 and 26 x 11 m barns fit with room to spare. A farmstead's lot is 24 x 26 m and holds the 16 x 9 m barn.
8. **The economy does not read a plan's footprint.** The farm barn stores (`FarmIds.Barn`), the parish granaries and the fodder stores are abstract stores with their own capacities; `LandRules.StoreFor` turns a *built* storage room's area into a store, so a larger plan a player builds gives a larger room (as every plan does). No capacity a world reads changes in either setting.

## 3. What was changed
- **Barns (barn scale 1; the old `barn` and the lots' plans are untouched, so the region hash does not move):** a farmstead's barn lot is `barn_farm` (16 x 9 m: a cattle bay and a threshing and hay bay), a manor village's is `barn_long` (26 x 11 m: an aisled barn, a livestock bay, a threshing floor with wagon doors on both long sides, a hay bay) or, where the village holds 300 people or more (the larger seats), the new `tithe_barn` (40 x 12 m: stone, a threshing floor between two grain bays, wagon porches on both long sides). Worlds without `"barn_scale"` stamp the 12 x 7 m barn as before.
- **Castle buildings:** `castle_hall` (22 x 10 m) and `castle_stables` (20 x 7 m) are new; the bailey also uses `keep`, `chapel` and `well_house`.
- **The audit is executable:** `ScaleAuditTests` holds the table below and fails on a plan without a row, a row without a plan, or a plan outside its row (the old barn is the one named exception).

## 4. The table
| Plan | Plan (m) | Historical long x short (m) | Result |
|---|---|---|---|
| `alehouse` | 10 x 6 | 6-14 x 4-8 | ok |
| `armoury_keep` | 12 x 10 | 8-20 x 6-14 | ok |
| `bakery` | 10 x 7 | 6-14 x 4-9 | ok |
| `barn` | 12 x 7 | 15-40 x 6-14 | OUT |
| `barn_farm` | 16 x 9 | 15-25 x 7-12 | ok, low end |
| `barn_long` | 26 x 11 | 20-40 x 9-14 | ok |
| `barracks_40` | 22 x 12 | 14-40 x 8-16 | ok |
| `brewhouse` | 12 x 8 | 8-16 x 5-10 | ok |
| `burgage_middling` | 12 x 6 | 8-16 x 4-8 | ok |
| `burgage_poor` | 12 x 5 | 8-16 x 4-7 | ok |
| `burgage_townhouse` | 10 x 6 | 8-16 x 4-9 | ok |
| `byre` | 8 x 5 | 6-12 x 4-6 | ok |
| `carpenter_shop` | 13 x 7 | 8-16 x 5-9 | ok |
| `castle_hall` | 22 x 10 | 12-35 x 8-14 | ok |
| `castle_stables` | 20 x 7 | 10-35 x 5-10 | ok |
| `chapel` | 9 x 9 | 6-30 x 5-15 | ok |
| `chapel_wood` | 10 x 7 | 6-20 x 4-10 | ok |
| `charcoal_clamp_site` | 17 x 12 | 8-25 x 6-15 | ok |
| `cooperage` | 11 x 7 | 7-14 x 5-9 | ok |
| `cottage_stone` | 10 x 6 | 6-12 x 4-7 | ok |
| `cottage_two_room` | 10 x 6 | 6-12 x 4-7 | ok |
| `croft_with_byre` | 12 x 5 | 8-16 x 4-7 | ok |
| `dovecote` | 5 x 5 | 3-8 x 3-8 | ok |
| `fortified_manor` | 24 x 18 | 16-40 x 12-30 | ok |
| `fulling_mill` | 8 x 8 | 6-14 x 5-10 | ok |
| `furnace_house` | 10 x 10 | 6-14 x 6-14 | ok |
| `gaol` | 12 x 11 | 8-16 x 6-12 | ok |
| `granary` | 6 x 6 | 6-15 x 4-8 | ok, low end |
| `granary_depot` | 22 x 12 | 14-40 x 8-16 | ok |
| `guardhouse` | 11 x 8 | 8-16 x 5-10 | ok |
| `hammer_mill_small` | 10 x 8 | 6-14 x 5-10 | ok |
| `harbour_quay` | 24 x 6 | 10-60 x 4-12 | ok |
| `harbour_quay_crane` | 24 x 6 | 10-60 x 4-12 | ok |
| `hay_barn` | 12 x 6 | 8-25 x 4-10 | ok |
| `hovel` | 7 x 5 | 3-8 x 3-6 | ok |
| `inn` | 20 x 14 | 12-30 x 8-16 | ok |
| `keep` | 15 x 15 | 12-30 x 12-30 | ok |
| `longhouse` | 16 x 6 | 12-32 x 4-8 | ok |
| `longhouse_hall` | 18 x 8 | 14-32 x 6-10 | ok |
| `longhouse_poor` | 16 x 5 | 12-30 x 4-6 | ok |
| `manor_hall` | 16 x 9 | 12-30 x 8-14 | ok |
| `manor_house_small` | 14 x 9 | 10-24 x 7-12 | ok |
| `manufactory_hall_smiths` | 26 x 14 | 16-40 x 10-20 | ok |
| `market_hall` | 16 x 10 | 12-35 x 8-16 | ok |
| `market_stalls` | 20 x 14 | 10-40 x 6-20 | ok |
| `merchant_house` | 12 x 7 | 10-18 x 5-10 | ok |
| `minster_small` | 41 x 26 | 30-70 x 15-35 | ok |
| `palisade_gate` | 14 x 9 | 8-16 x 5-10 | ok |
| `parish_church` | 28 x 11 | 15-45 x 7-20 | ok |
| `peasant_cottage` | 8 x 5 | 5-10 x 3-6 | ok |
| `pottery` | 11 x 10 | 6-16 x 5-12 | ok |
| `practice_yard` | 14 x 10 | 8-30 x 6-20 | ok |
| `priest_house` | 10 x 7 | 7-14 x 5-9 | ok |
| `ropewalk_120` | 120 x 5 | 60-300 x 3-8 | ok |
| `saw_mill_gang` | 14 x 10 | 8-20 x 6-12 | ok |
| `saw_shed_frame` | 12 x 6 | 6-14 x 4-8 | ok |
| `sawpit` | 11 x 6 | 6-14 x 3-8 | ok |
| `sheepfold` | 14 x 10 | 8-30 x 6-16 | ok |
| `smithy` | 10 x 6 | 6-14 x 4-8 | ok |
| `smithy_house` | 8 x 6 | 6-14 x 4-8 | ok |
| `stamp_mill` | 12 x 8 | 6-16 x 5-10 | ok |
| `tannery` | 12 x 8 | 8-16 x 5-10 | ok |
| `tavern` | 12 x 8 | 8-20 x 5-10 | ok |
| `test_cottage` | 8 x 5 | 4-10 x 3-6 | ok |
| `tithe_barn` | 40 x 12 | 30-60 x 9-16 | ok |
| `toll_house` | 10 x 7 | 6-12 x 4-9 | ok |
| `tower_house` | 9 x 9 | 7-14 x 7-14 | ok |
| `town_gate` | 30 x 11 | 12-35 x 6-14 | ok |
| `wall_corner_tower` | 14 x 14 | 6-16 x 6-16 | ok |
| `wall_segment` | 20 x 7 | 10-30 x 3-8 | ok |
| `warehouse_stone` | 22 x 14 | 12-35 x 8-18 | ok |
| `warehouse_timber` | 12 x 9 | 8-30 x 6-14 | ok |
| `watch_tower` | 7 x 7 | 5-12 x 5-12 | ok |
| `watermill` | 15 x 8 | 8-18 x 6-10 | ok |
| `weavers_shop` | 10 x 7 | 6-14 x 4-9 | ok |
| `well_house` | 5 x 5 | 3-8 x 3-8 | ok |
| `windmill` | 7 x 7 | 5-10 x 5-10 | ok |
| `windmill_post` | 6 x 6 | 4-9 x 4-9 | ok |

## 5. Cut or deferred
A larger keep (20 to 30 m) and a larger manor hall; re-sizing `granary`; the walled towns' own audit (done in P8-TW-1: a circuit of about 2.4 km in the embark regions, wider than the 1.3 km the overview gives because the plans' lots are wider than 100 to 200 people a hectare: the margin and the lots are the tuning knobs).
