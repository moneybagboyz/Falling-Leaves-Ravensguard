# 1. Getting started

## Make a mod

A mod is a folder with a `mod.json` and any number of content files (`.json` or `.jsonc`) in any sub-folders. The smallest useful mod is two files.

`mods/my_first_mod/mod.json`:

```json mod.json
{
  "id": "my_first_mod",
  "name": "My first mod",
  "version": "0.1.0",
  "load_after": ["base"],
  "dependencies": ["base"]
}
```

`mods/my_first_mod/goods.jsonc`, one new good (a copy of the base game's bread with its own name, id and price; every field is explained in [the content types](05-content-types.md)):

```jsonc
[
  { "type": "good", "id": "my_oat_cake", "name": "Oat cake", "class": "bread", "state": "solid", "bulk_litres_per_kg": 1.2, "base_price_mites_per_kg": 45, "food_measures_per_kg": 0.8, "spoil_class": "bread", "target_cover_days": 4, "tags": ["food"] }
]
```

A content file is a JSON array of definitions. Each definition has a `"type"` (which kind of thing it is) and an `"id"` (its name, unique within its type). The rest of the fields depend on the type. Money is in mites: one hundredth of a crown, ten copper to the silver piece.

## Check it

From the repository (or a build that ships the tool), the `WorldTool` checks a mod without starting the game:

```text
dotnet run --project tools/Ravensguard.WorldTool -c Release -- validate-mod mods/my_first_mod
```

It loads the base game, then your mod, runs every check the game runs, and prints each problem as `file:line:column: error: what is wrong`. It exits with 0 when the mod loads and 1 when it does not. For the example mod:

```text
mods/example_harvest_fair/travel/fairs.jsonc:5:3: warning: fair 'harvest_festival' from mod 'example_harvest_fair' overrides definition from mod 'base'
Overrides (the later mod wins):
fair 'harvest_festival': 'example_harvest_fair' overrides 'base'
OK: mod 'example_harvest_fair' loads over the base game: 5 new, 1 overridden, 1 warning(s).
```

To get completion and error squiggles in an editor, export the JSON Schemas once and point the editor at them (see [testing](10-testing-and-saves.md)):

```text
dotnet run --project tools/Ravensguard.WorldTool -c Release -- export-schemas schemas
```

## Put it where the game finds it

The game loads every folder of its `mods` folder that has a `mod.json`. That folder is `mods/` inside the game's `user://` folder (Godot's per-game user data folder; Godot's documentation, "File paths in Godot projects", gives its place on each system). The game reads it when a new game or a load starts:

1. After the base game, the mods in folder-name order, each moved later if its `dependencies` or `load_after` say so ([load order](03-load-order-and-overrides.md)).
2. Then `user_blueprints` (the developer blueprint editor's folder) and `player_blueprints` (the blueprints you save in game, [page 8](08-blueprints.md)) last, so your own plans win.

A mod that does not load is left out whole, and the reason (file, line, column, cause) goes to the game's log with the prefix `[mods]`. The base game and your blueprints still load.

A world made with a mod remembers it. Take the mod away, or add one, and the load report says so before anything loads ([page 10](10-testing-and-saves.md)).

## Where to go next

Copy `mods/example_harvest_fair` and change it; it is small and every file of it is explained in the pages that follow. Read [the mod folder](02-mod-folder.md) first.
