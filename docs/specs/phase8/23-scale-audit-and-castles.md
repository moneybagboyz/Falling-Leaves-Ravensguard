# Scale audit, barns and castles

Status: design, on top of c83c16f. Part **P8-LV-4** (the row in `00-phase8-overview.md` is the source; this file is how it is built). The audit's findings are in `docs/reviews/phase-8-scale-audit.md`.
Plan refs: §2.9 (blueprints), §3h (sieges: walls are pieces with hit points), P8-TW-1 (`18-town-walls.md`: the wall units, grids and siege wiring reused here).

## 1. Goals
1. Every blueprint is checked against a historical footprint; the table is data in a test, so a new blueprint without an entry, or one outside its range, fails CI.
2. Barns are 15 to 40 m, and a tithe barn exists.
3. A great lord's seat has a castle: curtain with towers, a gatehouse, a keep, a bailey with a hall, a chapel, stables and a well. The siege world sees it as it sees a town wall.

## 2. Versioning
Two sibling settings in `RegionSettings`, set in `worldgen/region.jsonc`, absent or 0 never written (as `harbour_placer`, `town_walls`):
- `"castles": 1` (`Region.CastleVersion`): 0 places nothing; 1 places the castles at the end of `RegionBuilder.Build`, after the town walls (it reads the history and the fiefs). `Region.Castles` is outside `Region.ComputeHash`; its own hash line `castles` in `WorldTool hashes`.
- `"barn_scale": 1` (`Region.BarnVersion`): 0 keeps the old `barn` blueprint (12 x 7 m) on every barn lot; 1 stamps the larger barns (section 3). The plan's lots are untouched, so the region hash does not move; only a chunk that holds a barn changes, and only in a world with the setting.
The old blueprints (`barn`, `hay_barn`, `keep`, ...) are not edited: new plans are new ids. Storage capacities the economy reads (the farm barns, the parish granary, `LandRules.StoreFor`) come from the abstract stores and the land rules, not from a blueprint's footprint, and are not touched in either setting; a built barn's capacity follows its room area through `StoreFor` as before (a larger plan gives a larger room, as for any plan).

## 3. Barns
`barn_farm` (16 x 9, a farmstead's barn: a threshing floor between two bays), `barn_long` (26 x 11, the manor village's aisled barn: three bays and a threshing floor with a pair of doors) and `tithe_barn` (40 x 12, stone with timber roof, a central threshing floor, wagon porches, a store bay at each end). Chosen by `ChunkGenerator` when `BarnVersion >= 1`: a farmstead's barn lot is `barn_farm`; a manor village's is `barn_long`, or `tithe_barn` when the village holds 300 people or more (the larger seats: the tithe of the fief's villages is carted there). The plans are in `workplaces.jsonc`; each has the same room letters (livestock excepted: a tithe barn is storage only) so the validator and the RoomDetector accept it.

## 4. Castles
Data: `PlacedCastle(Index, Settlement, Fief, Tier, Gate side, Length, Depth, Curtain)`, the curtain a `PlacedTownWall` of tier 3 or 4 with index `1000 + Index`; the bailey buildings are a pure function of the record (`CastleLayout`). The curtain *is* a `PlacedTownWall` (the same record the town circuits use), so `TownWallUnits`, `TownWallGrids`, `TownWallTiers`, the chunk stamp, `WallBattery` and the siege walls read it unchanged: a stone curtain between four corner towers and an intermediate tower every 45 m, one gate (a stone gate, tier 4 adds a barbican), a ditch. The unit ruin draw uses stream 0x8B1 (castle curtains only; town circuits keep 0x8B0).

Rule `castles 1` (`CastlePlacer`, integers only, fiefs in index order):
- A seat is **great** when its fief holds 600 people or more, or the seat is a realm's capital; at most two a region (capitals first, then the larger fiefs, ties by fief index).
- Tier 4 (barbican) when the fief holds 1,200 or more or the seat is a capital, else tier 3.
- Site: the footprint is the bailey (length 80 to 96 m, depth 64 m) and the 17 m of towers, ditch and barbican round it; candidate centres on a 48 m grid between 75 m beyond the seat's plan and 400 m further; a candidate is refused when any tile of its footprint is water, road or built on, or it meets a town circuit's box (4 m clear), a suburb hut or another castle. Among the rest: fewest field tiles, then the lowest cost `distance x 40 - mean ground (cm) + slope sum x 20`; ties go to the first in scan order. The gate looks at the seat along the axis it lies on more. Stream 0x8B2 draws the bailey's length (80, 88 or 96 m).
- Bailey (local frame, gate side at the front): keep (the existing `keep` 15 x 15) at the back centre; `castle_hall` (22 x 10, hall over a store) back left; the `chapel` (9 x 9) at the right; `castle_stables` (20 x 7) right front; the `well_house` (5 x 5) at the centre; a clear lane from the gate. Each is stamped as its blueprint grid at the transform that matches the footprint and turns a door to the bailey. The bailey ground is packed earth.
- History: the curtain's ruin comes from the seat settlement's last `settlement_sacked` entry exactly as a town circuit's does.

Siege wiring: `TownWallWalls.Defence(place)` is the circuit a siege of the place meets: the town's own circuit while any tier of it stands, else the castle's curtain, else the town's (ruined) one. (In both embark regions of the pinned seeds every castle stands beside a walled town's seat, so the town's wall is the first line there; the castle is met once that wall is down.) `Of`, `Prepare`, the tower battery and `PieceAt` all take it, so an AI host can invest a castle seat and its engines and storm damage the same cells through `WallWorld` and the chunk deltas. `SiegeSystem.Attach` builds `TownWallWalls` when the region has circuits or castles.

## 5. Cut or deferred
Lords mending or upgrading a castle (the planner and murage stay on town circuits), the lord's household living in the keep, furniture and garrison rooms in the bailey buildings, a motte, a drawbridge, castles at lesser fiefs, concentric rings.

## 6. Tests
Audit table complete and in range; new blueprints pass the validator and RoomDetector; a barn lot stamps the version's plan; version 0 changes nothing (stamps, hashes); the placer is pure, deterministic, versioned and never overlaps a town circuit; the castle stamp holds the curtain, keep and bailey cells and clears for the lane; `Defence` falls from town to castle; the siege world gives walls for a castle seat; golden hashes (a `castles` line added; no other line moves: the two trails did not move either).
