# 6. The Phase 8 systems

Phase 8 added wildlife, fishing by hand, gambling and the baths, bees, fair contests, minstrels, town walls, castles and harbours. Each is mostly **code with data on the edge**: the rules (how a herd moves, what a wager pays, where a wall is placed) are in the game, and the things they read are content. This page says, for each, which content types a mod can add or change, with the base game's real ids to copy, and what stays in code. The type names are the real ones; [page 5](05-content-types.md) lists them all.

| System | A mod can add or change | Stays in code |
|---|---|---|
| Wildlife | `game_species` (`hare`, `roe_deer`, `red_deer`, `boar`, `fox`, `sheep`, `horse`), `forage_item`, `encounter` (`wolves`, `bear`), `extraction` (hunting), `good` | Herd movement, flight, predation, the awareness distances, how many heads are shown |
| Fishing by hand | `build_piece` (`fish_trap`, `eel_trap`, `fish_weir`), `good` (`fish_smoked`, `fishing_rod`, `fishing_net`), `craft_recipe` (`salt_fish_hand`, `smoke_fish`, `make_fishing_rod`, `make_fishing_net`), `extraction` (`fishing_shore`) | What a trap or weir catches, and when |
| Gambling and the stews | `culture` (`gaming`, `stews`: `free`, `licensed` or `banned`), `doctrine` (`vice_view`), `business` (`gambling_den`, `bathhouse`), `crime`, `deed`, `rumour_type`, `chronicle_type` | The games and their odds, the licence, the raids, the takings |
| Bees | `good` (`honey`, `beeswax`, `yeast`, `mead`, `wax_candles`), `craft_recipe` (`brew_mead`, `dip_wax_candles`), `build_piece` (`skep`, `bee_garden`), `chronicle_type` | The hive's season, the honey yield, the beekeeping skill |
| Fair contests | `fair` (`contests`, `purse_min`, `purse_max`, `days`, `demand_mult_pm`) | The contest kinds and their rules (`archery`, `wrestling`), the escrow and payout |
| Minstrels | `good` (`fiddle`, `lute`, `harp`), `craft_tool` (the quality `minstrelsy`), `craft_recipe` for instruments, `rumour_type` | The performance, the wage, the circuit, the skill |
| Town walls | `wall_stat` (`wall_stone`, `wall_timber`, `palisade`, `gate_wood`, `gate_iron`, `wall_crenellated`, `wall_brick`, `floor_wall_walk`), `siege_rules`, `build_piece` (`wall_*`, `gate_*`), `worldgen_region` (`town_walls`) | Where a circuit is placed, how a breach is made |
| Castles | `blueprint` (`castle_hall`, `castle_stables`, the barns `barn_farm`, `barn_long`, `tithe_barn`), `worldgen_region` (`castles`), `build_piece` | The castle placer, a lord's seat, the siege |
| Harbours | `blueprint` (`harbour_quay`, `harbour_quay_crane`, `warehouse_timber`) with `water_side`, `room_type` (`harbour`), `business` (`harbour`), `sea_rules`, `build_piece` | The harbour placer, shipping and the sea |

## Wildlife

A `game_species` is a hunted animal with its place and its carcass. A species with `weight_pm` above 0 and `mass_kg` of 25 or more is also a wild herd in the live world; the smaller ones (hare, fox) are hunted but never shown as herds. The species `boar` behaves as a boar; every other herd species behaves as a deer. A herd's size and movement follow the land's game stock, not the content.


The base game's hare:

`content/base/travel/game.jsonc`:

```jsonc base
[
  { "type": "game_species", "id": "hare", "name": "Hare", "mass_kg": 4, "weight_pm": 300, "biomes": ["Grassland", "TemperateForest", "Steppe", "Taiga", "RiverValley"],
    "butcher": { "muscle": { "good": "meat_fresh", "share_pm": 440, "recover_pm": 1000 }, "skin": { "good": "hide_raw", "share_pm": 70, "recover_pm": 1000 }, "fat": { "good": "tallow", "share_pm": 40, "recover_pm": 600 }, "bone": { "good": "bone", "share_pm": 120, "recover_pm": 750 }, "organs": { "good": "offal", "share_pm": 60, "recover_pm": 1000 } } }
]
```


A mod adds a species by writing its own `game_species` with an id of its own (a `"mass_kg": 40` goat with `"biomes"` and `"seasons"`, and a `butcher` block saying which goods its carcass gives, as a share per mille); every good the butcher block names must exist. The `encounter` rows `wolves` and `bear` are road encounters with conditions from the [vocabulary](07-conditions-and-effects.md) and a weight; a mod makes them rarer with a patch of `weight_pm`.

## Fishing by hand

The three fishing pieces are ordinary build pieces: a mod adds a piece the same way, with its own `tags` and `build` block (skill, hours, materials, hit points, salvage).


The base game's fish trap:

`content/base/build/pieces_zz_p8_fishing.jsonc`:

```jsonc base
[
  { "type": "build_piece", "id": "fish_trap", "name": "Fish trap", "kind": "furniture", "glyph": "t", "tags": ["fish_trap", "fishing"], "kg": 5,   "build": { "skill": "none", "worker_hours": 3, "materials": [{ "good": "sticks", "kg": 4 }, { "good": "twine", "kg": 0.3 }], "hp": 20, "salvage_pm": 300, "outdoor_work": true } }
]
```


What a piece catches is worked out in code from its tags (`fish_trap`, `eel_trap`, `fish_weir`) and the water near it, so a new piece with a new tag is built and placed but catches nothing until the code knows the tag. The goods and recipes of fishing (`fishing_rod`, `fishing_net`, `smoke_fish`) and the shore job `fishing_shore` (an `extraction`) are plain content: change their prices, times and materials freely.

## Gambling and the stews

Each culture names its law for each vice, and a mod changes it with a patch, for example `{ "type": "patch", "target_type": "culture", "target_id": "vale", "set": { "gaming": "free" } }`. The values are `free`, `licensed` and `banned`. A doctrine's `vice_view` is `accept`, `frown` or `condemn`. The two business kinds are plain content:


The base game's baths (the `vice` property names the culture law that governs it, `stews` or `gaming`):

`content/base/production/businesses.jsonc`:

```jsonc base
[
  {"type": "business", "id": "bathhouse", "name": "Bathhouse", "owner_occupation": "Innkeeper", "stations": [], "staff_slots": [], "recipes": [], "outputs_sold_as": "shop", "salaried": true, "founded_only": true, "late": true, "vice": "stews"}
]
```


New games, odds and the licence are code. A new `business` with `"vice": "gaming"` is treated as a gaming house by the vice system, under the same law and licence.

## Bees, contests and minstrels

Honey, wax, mead, candles and the instruments are goods, and the recipes are `craft_recipe` rows like any other (the example mod's loaf is the same shape). A `fair` names its contests in `contests`: the kinds the game holds are `archery` and `wrestling`; a name it does not know is ignored. `purse_min` and `purse_max` set the purse. Instruments carry a `craft_tool` with the quality `minstrelsy`, which is what makes a hand a minstrel's: a mod adds an instrument as a good, a `craft_tool` row with that quality, and a recipe.

## Town walls, castles and harbours

Walls, gates and the wall walk are `wall_stat` rows (strength per piece, read by sieges) and build pieces; the placer that puts a town's circuit or a lord's castle into a new world is code, switched by the `town_walls`, `castles` and `harbour_placer` numbers of the `worldgen_region` row (the version of each placer; 0 places nothing). Do not override the whole `worldgen_region` row: patch the one number. Castle buildings, barns and the harbour's quay and warehouse are blueprints, so a mod can add a different castle hall or a quay of its own; a harbour plan needs `"water_side": "n"`, `"e"`, `"s"` or `"w"`, the side the water lies beyond, and the fitter refuses a site that is not water there.


The base game's harbour business, founded on a recognised harbour room:

`content/base/production/businesses.jsonc`:

```jsonc base
[
  {"type": "business", "id": "harbour", "name": "Harbour", "owner_occupation": "Merchant", "stations": [], "staff_slots": [{"occupation": "Labourer", "count": 4, "wage_class": "unskilled"}], "recipes": [], "salaried": true, "founded_only": true, "late": true, "room": "harbour"}
]
```
