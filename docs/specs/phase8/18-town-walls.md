# Town walls: generated circuits, physical tiers L1 to L4, murage, suburbs, walls from history, wall engines

Status: design, on top of 5020fe7. Part **P8-TW-1** (lane B, 1.4 months; the row in `00-phase8-overview.md` §2.5 is the source, this file is how it is built).
Plan refs: §3h (sieges: walls are pieces with hit points, a breach is chunk-delta damage), §2.9 (blueprints, the build system), Phase 5 contracts (a civic contract is real goods and labour).

## 1. Goals
1. Every town of a new world has a wall that tells its history; villages have none. The AI besieges a real town, not only the hero's walls.
2. A wall is a set of physical pieces; its level (L1 to L4) is read from what stands, so damage, ruin and building all change it.
3. Lords upgrade a wall through ordinary Phase 5 contracts paid from a murage fund; the hero does the same as a lord.
4. Engines stand on the towers and shoot through the one engine and missile path.

## 2. Versioning
`RegionSettings.TownWalls` (`"town_walls": 1` in `worldgen/region.jsonc`; absent or 0 is never written, as `HarbourPlacer`): 0 places nothing (old worlds keep their chunks, their hashes and their besiegeable places: the hero's built walls only); 1 places the circuits. `Region.TownWallVersion` carries it; the placer runs at the end of `RegionBuilder.Build` because it reads the world's history (`Region.TownWalls`, outside `Region.ComputeHash`; its own hash line `townwalls` in `WorldTool hashes`). Region and continent hashes of every existing setting do not change. Stream: `RngStreams.TownWallState` 0x8B0 (a unit's ruin draw).

## 3. The data
`PlacedTownWall(Index, Settlement, X0, Y0, X1, Y1, Tier, Inner, AgeYears, BlowEvent, BlowYearsAgo, Gates)`: the base line is the rectangle (X0,Y0)-(X1,Y1) inclusive in region metres; `Gates` are (side N/E/S/W, position along the side); `Tier` is the tier a town is generated at; `Inner` keeps an old palisade as an inner circuit; `BlowEvent` is the chronicle id of the sack that damaged it (0 none). Everything else (the units, their cells, their state) is a pure function of this record and the region seed: `TownWallUnits.Of(wall)` lists units in (ring, side, position) order and `TownWallGrids.Grid(unit)` builds the `BuildingGrid` of a unit, used by the chunk stamp and by the lords' contracts alike (`ConstructionWorld.PlacePlanGrid`).

## 4. The placer (`TownWallPlacer`)
- Only `SettlementClass.Town`. The footprint is the bounding box of the plan's lots and square; each side stands off by a margin from 20 to 40 m (4 m steps) chosen by the highest mean ground over the line, minus a penalty on badly drained ground (ridges are kept, marsh avoided); a circuit of a town of 2,000 is about 1.3 km.
- Gates: where a road edge of the town crosses a side; at least two (the main street's ends when the roads give fewer). A gate is 3 m wide. A side stretch whose cells are water has no wall (the sea, a lake or a river is the barrier; a river crossing gets a water gate, `gate_iron`).
- Cross-section by distance d outward from the base line, in bands that never overlap, so a tier is always built on free cells: timber towers 5 x 5 at d -6..-2 and stone gatehouses at d -6..-1 (L2); the palisade at d 0 (L1); stone curtain 3 thick at d 2..4 with a wall-walk and parapet at +1, stone towers 7 x 7 at d 1..7 at the corners and every 30 to 60 m (L3); barbicans at d 8..16 in front of each gate with a second gate (L4); the ditch at d 10..11 with a causeway at each gate. The bank is not drawn.

## 5. Tiers
- L1 ditch and palisade; L2 timber towers and stone gatehouses on the palisade; L3 stone curtain and towers; L4 barbicans and double gates.
- Generated tier: from population (under 800: L1, under 1,500: L2, under 3,000: L3, else L4), one up for a realm capital, L1 for a town under 40 years old. A tier above L2 drops the palisade unless the town is 100 years old or more (`Inner`: an old inner circuit under the newer outer one).
- **Recognised from what stands** (`TownWallTiers.Recognise`): the highest tier whose units stand at 60 per cent or more of their cells, read through the chunk store and the construction book; ruin or a breach lowers it, building raises it.

## 6. History
`BlowEvent` is the settlement's last `settlement_sacked` entry in the history. Each unit draws (stream 0x8B0, key unit index) a ruin chance of `max(10, 70 - yearsSince)` per cent: a ruined unit is rubble, a third of those only breached (the middle five cells down). A town with no sack has intact walls; a young town has only a palisade. Every ruined unit therefore traces to one chronicle event.

## 7. Siege wiring
`TownWallWalls.Of(place)` builds the `SiegeWalls` of a generated circuit (box of the ring, the camp 60 m off the north face, aiming at the near wall, `Timber` when the stone ring is under half); `SiegeSystem.Attach` composes it before `BuiltWalls`, so an AI host invests a real town. Damage goes through `WallWorld` and the chunk deltas as before.

## 8. Murage, upgrades and suburbs
- **Murage**: a ruler's grant (`TownWallBook.Granted`, given by the realm's ruler when the place is threatened or rich) lets the town collect a toll of 2 per cent on the value of goods sold into its market, a real transfer from the seller's purse to the town fund (`TownWallBook.Fund`, a ledger purse). Saved as an optional key of the world state.
- **Upgrade contracts** (`TownWallPlanner`, season start, hour 6): a lord whose town is below the tier his purse and murage fund allow (threat and wealth), posts the next tier's units as civic contracts on free cells, a unit at a time, materials bought into the site's pile (as `HarbourPlanner`). A palisade takes a season, a stone curtain years; a siege can catch it half built.
- **Suburbs**: `PlacedTownWall.Suburbs`: cottage lots along each road past a gate, 20 to 80 m out, outside the circuit, undefended; in a siege the defenders may burn them (`TownWallPlanner.BurnSuburbs`) or the besiegers plunder them. Enclosing them with a new outer circuit is cut from this part.

## 9. Engines on the walls
Pieces `mount_springald`, `mount_great_crossbow`, `mount_traction_trebuchet` (new build pieces, tag `wall_engine`, furniture on the platform level). Engine stat `traction_trebuchet` (kind trebuchet, crew of pullers, 20 kg stones, reload 900 s against the counterweight's 2,400) and `great_crossbow` (kind springald). `WallBattery` finds the mounts standing on a place's towers, crews them from the garrison (springald 2, crossbow 2, traction 6), and each siege hour of daylight fires them at the besiegers' engines first (counter-battery), else the camp, by `EngineBook.Landing` and `Impact`, the same path the besiegers' engines use; a mount is a piece with hit points and so a target of theirs.

## 10. Tests
TW-1 placer is pure and deterministic; version 0 places nothing; a circuit encloses the lots with a gate at each road; units never overlap; the stamped chunk holds the piece cells; the tier is recognised and falls with damage; history ruins trace to the event; `WallsOf` answers for a town and a siege can be laid; the planner posts civic contracts for the next tier on free cells; murage moves real money; the battery fires at an engine and the traction trebuchet shoots quicker than the trebuchet; golden hashes unchanged.
