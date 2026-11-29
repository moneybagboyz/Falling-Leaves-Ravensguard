# 3. Load order and overrides

## The order

The loader is given a list of mod folders. In the game that list is the base game, then the mods of the `mods` folder in folder-name order, then `user_blueprints`, then `player_blueprints`. The loader then sorts it by what each mod says:

- a mod comes after every mod in its `dependencies` (and the load stops with an error if one is missing);
- a mod comes after every mod in its `load_after` that is present;
- otherwise the order of the list is kept: the sort always takes the first mod of the list whose predecessors are all done;
- a cycle (`a` after `b` after `a`) is an error naming the mods in it: `Mod dependency cycle among: a, b`.

Give `"load_after": ["base"]` and `"dependencies": ["base"]` in every mod, as the example does, so the base game is always first.

## Overrides by id

Within one mod, two definitions of the same type and id are an error (`Duplicate fair id 'x' in mod 'm' (first defined at ...)`).

Across mods, the later mod wins: a definition with the type and id of an earlier one replaces it **whole**, and the loader writes a warning naming both mods:

```text
mods/example_harvest_fair/travel/fairs.jsonc:5:3: warning: fair 'harvest_festival' from mod 'example_harvest_fair' overrides definition from mod 'base'
```

Because the replacement is whole, an override must carry every required property, and whatever it leaves out takes its default, not the old value. When you want to change one value and keep the rest, write a [patch](04-patches-and-migrations.md) instead. When two mods override the same definition, the later one wins and each step is a warning, so the report lists the chain.

The example mod overrides the base game's `harvest_festival` (shown in [the mod folder](02-mod-folder.md)) to run three days instead of two, with a bigger stall bonus and a demand for its own loaf. It is the base definition with those three values changed:

```jsonc
[
  { "type": "fair", "id": "harvest_festival", "name": "Harvest Festival", "feast": "Harvest Festival", "days": 3, "holders": "all", "stall_bonus": 8, "job_board_mult": 2, "work_end_hour": 13, "gathering_mult_pm": 1500,
    "demand_mult_pm": { "ale": 1400, "meat_fresh": 1200, "bread": 1200, "harvest_loaf": 1300 }, "purse_min": 3, "purse_max": 12, "contests": ["archery", "wrestling"] }
]
```

## The conflict report

Every override is recorded. The `validate-mod` tool prints them under the warnings:

```text
Overrides (the later mod wins):
fair 'harvest_festival': 'example_harvest_fair' overrides 'base'
```

The game keeps the list for its own use (`ContentDatabase.ConflictReport()`), and its load of a mod prints each override warning to the log.

Two mods that override the same thing are not an error but they are a conflict: only one can win. Choose the order with `load_after`, or write patches (several mods' patches to different fields of one definition all apply).

## Errors and warnings

| | Meaning | Effect |
|---|---|---|
| error | A file does not parse, a type or id is missing, a reference does not resolve, a vocabulary id is unknown, a value has the wrong type. | The mod does not load. The game leaves out each mod that has an error in one of its files (a missing dependency or a cycle leaves out all of them) and loads the rest. |
| warning | An override; an old item quality name that is read as the new one. | The mod loads. |

Each line reads `file:line:column: severity: message`, with the file path as the loader was given it, the line and column of the definition (or of the property, for most value errors), and a message that names the type, the id and the property.

## The binary cache

The base game's content is parsed and checked on every start, which takes a while, so the game keeps a **binary cache** of the validated result: one gzip file per content hash in `user://content_cache/`. The key is a hash of the load order, the path and bytes of every content file, the type registry's shape and the vocabulary, so changing any file of any mod, adding a mod or upgrading the game makes a new key and the cache is rebuilt. You never clear it by hand; old files are only space.

Two things to know:

- A load that uses the cache has no warnings (they were reported when the cache was written). `validate-mod` never uses the cache, so it always shows them.
- Loads that include mods read the files each time today (only the base game alone uses the cache), so a mod you edit is read afresh at the next new game or load.
