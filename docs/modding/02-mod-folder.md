# 2. The mod folder

## `mod.json`

| Field | Meaning |
|---|---|
| `id` | Required, not empty. The mod's name inside the game: it is what a save records and what other mods name in `dependencies`. Two mods with the same id do not load. |
| `name` | Shown to people. |
| `version` | Any text, recorded in saves; the load report says when a save was made with another version. |
| `dependencies` | Ids of mods that must be loaded. A missing one is an error: `Mod 'x' depends on missing mod 'y'`. They load before this mod. |
| `load_after` | Ids of mods that, if present, load before this one. Absent ones are ignored. |

No other field is accepted (the schema `mod.schema.json` says so). Comments are allowed in `mod.json` too.

## Content files

- The loader reads every `.json` and `.jsonc` file under the mod folder, in sub-folders too, in path order (`goods/a.jsonc` before `goods/b.jsonc`, sub-folders sorted as text). `mod.json` in the mod's top folder is the manifest and is not read as content.
- A file is a JSON array. Each element is an object with a `"type"`. Elements of any type may share a file; the base game groups by subject (`goods/`, `crafting/`, `landmarks/`).
- Comments (`// ...` and `/* ... */`), trailing commas and a leading byte-order mark are allowed. The base game uses comments freely to say where a number came from; do the same.
- Names are `snake_case`. Enumerated values are `snake_case` text (`"state": "solid"`, `"wealth": "poor"`).
- A property the type does not have is an error, not ignored, so a misspelling is caught: `unknown property "pricee"`. A required property that is missing is an error too. Properties with a default can be left out.
- Whole numbers are written without a decimal point. Prices and masses may be fractional where the type says so (`"base_price_mites_per_kg": 40.0291`).

Here is a real definition, the base game's `harvest_festival`, to show the shape (every example marked `base` in this guide is checked word for word against `content/base`):

```jsonc base
[
  { "type": "fair", "id": "harvest_festival", "name": "Harvest Festival", "feast": "Harvest Festival", "days": 2, "holders": "all", "job_board_mult": 2, "work_end_hour": 13, "gathering_mult_pm": 1500,
    "demand_mult_pm": { "ale": 1400, "meat_fresh": 1200, "bread": 1200 }, "purse_min": 3, "purse_max": 12, "contests": ["archery", "wrestling"] }
]
```

The suffixes tell the unit: `_pm` is per mille (1500 is 1.5 times), `_m` metres, `_kg` and `_g` mass, `_mites` money. The game's simulation uses whole numbers and fixed-point for anything that must replay identically, which is why there are no percentages written as `0.15`.

## Ids and references

- An id is unique within its type: a `good` and a `fair` may share an id.
- A property that names another definition is checked when the mod loads: a recipe that makes a good no one defines fails with the file, line, column and the property: `good 'harvest_loaf'.spoil_class: unknown spoil_class id 'no_such_spoil'`.
- An id may be an old id of a [migration](04-patches-and-migrations.md); the reference then follows it.
- Pick ids that will not collide with another mod's: a short prefix of your own (`harvest_loaf`, not `loaf`) is wise. Taking the id of an existing definition is an [override](03-load-order-and-overrides.md), which is sometimes what you want.

## The example mod's files

```text
mods/example_harvest_fair/
  mod.json                      the manifest
  goods/goods.jsonc             two goods, and the migration of the renamed one
  crafting/recipes.jsonc        one craft recipe
  landmarks/landmarks.jsonc     one landmark
  blueprints/fair_booth.jsonc   one building plan
  travel/fairs.jsonc            one override and one patch
```
