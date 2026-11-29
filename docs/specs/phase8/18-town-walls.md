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
- Gates: where a road edge of the town crosses a side; at least two (the main street's ends when the roads give fewer). A gate is 3 m wide. A cell that is water carries no wall or ditch (the sea, a lake or a river is the barrier there); a water gate is not drawn (cut from this part). A circuit comes out near 2.4 km for the embark regions' towns, the plans' lots being wider than the 100 to 200 a hectare of the overview; the margin and the lots are the tuning knobs.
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
- **Murage** (`MarketBook.Murage`): 1 per cent (`TownWallWalls.MuragePm`, 10 permille) of every sale a merchant's lot makes into a walled town's market, a real transfer (`TransferReason.Toll`) from the merchant to the town's wall fund (the `Settlement` purse of the town). It is granted by the wall's state, not by a flag: the town takes it while its wall stands below the tier it was generated at (a breach or a ruin to mend) or a lord's works on it are open (`TownWallWalls.MurageOf`, a pure function of the chunk store and the construction book, so a loaded world resumes it and nothing new is saved). The ruler's grant as a council matter is not modelled.
- **Wall works** (`TownWallPlanner`, season start, hour 6): the lord of the town's fief (never the hero: he builds his own) mends the generated units that no longer stand, or, when his purse holds 40 times the cost of the first unit, builds the next tier's ring. At most eight units a batch, one batch at a time, the grids the generator stamps placed with `PlacePlanGrid` on the ring's free cells (the ring's chunks put in the store first), materials bought at the market into the sites' piles, the town fund moved to the lord's purse first, the labour escrowed by the civic contract. Each day the open sites are topped up from the market. A palisade is a season, a stone curtain years; a siege can catch it half built.
- **Suburbs**: `PlacedTownWall.Suburbs` are small huts along each road past a gate, 24 m out and on, outside the circuit, stamped by the chunk generator and undefended. Burning them in a siege, plundering them and enclosing them in a new outer circuit are cut from this part.

## 9. Engines on the walls
Pieces `mount_springald`, `mount_great_crossbow`, `mount_traction_trebuchet` (new build pieces, tag `wall_engine`, furniture on the platform level). Engine stat `traction_trebuchet` (kind trebuchet, crew of pullers, 20 kg stones, reload 900 s against the counterweight's 2,400) and `great_crossbow` (kind springald). `WallBattery` finds the mounts standing on a place's towers, crews them from the garrison (springald 2, crossbow 2, traction 6), and each siege hour of daylight fires them at the besiegers' engines first (counter-battery), else the camp, by `EngineBook.Landing` and `Impact`, the same path the besiegers' engines use; a mount stands on the wall under it, so it goes with it when that falls (a direct blow at a mount piece is not drawn). Shots are the whole reloads of the hour (stateless); the defenders' ammunition is not counted; the engines' stats carry `mounted` (no vehicle template).

## 9b. Cut or deferred from this part
The hero's own order to lay siege (the Phase 7 `ar:` command family is declared but nothing handles it; it belongs to the Army tab, WS-1); suburbs burnt or plundered and the enclosing outer circuit; the water gate; the bank; the ruler's grant as a council vote; a direct blow at a mount piece; the defenders' ammunition; the hero as lord posting wall works from the build screen (he can place the same grids as plans by hand today).

## 10. Tests
TW-1 placer is pure and deterministic; version 0 places nothing; a circuit encloses the lots with a gate at each road; units never overlap; the stamped chunk holds the piece cells; the tier is recognised and falls with damage; history ruins trace to the event; `WallsOf` answers for a town and a siege can be laid; the planner posts civic contracts for the next tier on free cells; murage moves real money; the battery fires at an engine and the traction trebuchet shoots quicker than the trebuchet; golden hashes unchanged.
