# P8-LV-1: living wildlife and livestock in the live world

Status: spec, written before the code (plan section 4). Overview row: `00-phase8-overview.md` section 2.6. Tests LV1 to LV14 in `tests/Ravensguard.Sim.Tests/Live/WildlifeTests.cs`.

## 1. The rule

One canonical record, live components are only a cache (the LODBridge rule, abstract spec 3.5). A live animal is never saved and never counted twice. Its herd is read from a book on every refresh, so a head the book has lost leaves the bubble, and a head it has gained is born into it.

| Animal | Its book | Heads in the bubble |
|---|---|---|
| Deer and boar | the tile's game stock (`ResourceKind.Game`), summed over a game cell of 8 x 8 tiles (512 m) | `stock / (species kg x 12,500)`, at most 12 (12,500 micro-animals a kg is the stock's own unit: 1,000,000 per 80 kg) |
| Sheep, cattle | farming's `LivestockState` row of the settlement (sheep; oxen plus cows) | one for one, up to 40 and 24 shown |
| Wolves | none: a pack follows the prey (a cell with at least two deer-equivalents holds one in six years, three to six wolves) | derived, never counted |
| Pigs, hens, dogs, cats, birds | none exists; they follow the household count (pigs 1 in 3 households, 4 hens, 1 dog in 4, 1 cat in 3, a few birds), capped for the frame | cosmetic, never butchered, sold or fed |
| Road wolves and bear | the encounter that spawned them | the encounter's cast count |

No abstract number changes: no stock, herd or food figure is written except by the two paths below, which already existed in kind.

## 2. Where an animal stands

A pure function of the herd and the game second (`WildlifeBridge.Base`): the herd's waypoint of the ten-minute block (stream 0x8C2) walked to over the block, plus the member's fixed offset (0x8C3). The daily rhythm (`Rhythm`) picks the mode: deer and boar rest at midday and in the night and graze at dawn and dusk; flocks and herds graze the fields by day and stand folded in the byre at night, and from late afternoon to the morning in winter; hens roost at night; cats lie up by day.

The live reactions sit on top and are stepped in whole game seconds (at most 120 a call; a longer gap snaps to the day's place), so 1x and 8x agree: flight (a person inside what the animal notices, `TravelState.AwarenessM`, 30 m walking, 15 sneaking, 45 running; a wolf hunting within 40 m; a herd mate fleeing within 20 m) for 25 s at 7 m/s; wolves lie up in the day, hunt the nearest prey at dusk, night and dawn (8 m/s), and take it within 6 m on a draw (0x8C5) once per pack per six hours; in a hard winter (winter with the snow at 6 cm or more) the pack leaves the prey and stalks the nearest person within 140 m, circling at 25 to 45 m, and a wolf that closes raises a `StalkThreat` (the street view toasts it).

## 3. The two ways the stock is paid

- Hunting. The hunt key tracks the nearest live game animal within 200 m (distance and bearing), and shoots at one within 18 m armed (3 m bare) that is not running: one draw (0x8C4) against the same chance the hour of hunting has, then `TravelState.Kill`, which takes the carcass's mass off the tile stock and makes the carcass that butchery already turns into goods. A miss sends the herd off. With no live game near, the old hour of stalking runs unchanged.
- Predation. A wolf's kill is a `PredationKill` (cell, micro-animals); the caller applies it with `WildlifeBridge.ApplyPredation`, which takes it from the same cell stock. Nothing is made, so the stock stays one book. A killed head's slot passes to the highest member of its herd so the members stay 0 to heads-1 as the book will now read them.

## 4. Road encounters

`wolves` and `bear` encounters spawn live animals at the event's spawn point (`SpawnRoad`, ids from the event's second), closing on the hero and holding at 3 m, and are released when the encounter settles. The fight is the existing road fight with the existing kits: `wolf` (plan `quadruped`) and `bear` (plan `cave_beast`). A boar fights with the wolf kit (a bite; there is no row of its own and none is added).

## 5. Streams

0x8C0 herd species (cell, season-year), 0x8C1 wolf pack (cell, year), 0x8C2 herd waypoint (herd, block), 0x8C3 member offset and road scatter, 0x8C4 the hunter's shot, 0x8C5 a pack's kill. 0x8C6 to 0x8CF are free.

## 6. Cut or deferred

- Pig and poultry books do not exist (farming keeps sheep, oxen and cows), so pigs and hens are cosmetic, drawn from the household count. Adding the books would change the economy the audit just fixed.
- Birds, dogs and cats are cosmetic too (no books).
- Boar does not charge; a boar flees like a deer. Bears roam only as road encounters, not as wild animals in the bubble.
- Animals are drawn as small shaped sprites; the art atlas has none, so real animal sprites are a PP-2 item.
- Saves are untouched (v8, no new key): the live animals are rebuilt from the books on load.
