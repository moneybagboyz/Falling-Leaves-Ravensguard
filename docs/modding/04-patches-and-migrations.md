# 4. Patches and migrations

## Patches: change one value

A patch sets named top-level properties of an existing definition and leaves the rest as it was. It is a definition of the reserved type `patch`:

```jsonc
[
  { "type": "patch", "target_type": "fair", "target_id": "midsummer", "set": { "gathering_mult_pm": 1800 } }
]
```

That is the example mod's patch: Midsummer's gathering multiplier goes from the base game's 1500 to 1800, and its days, holders, demand and every other property stay. The base definition it changes is:

```jsonc base
[
  { "type": "fair", "id": "midsummer", "name": "Midsummer", "feast": "Midsummer", "days": 1, "holders": "villages", "work_end_hour": 13, "gathering_mult_pm": 1500, "social_mult": 2, "demand_mult_pm": { "ale": 1200 } }
]
```

The rules, from the loader:

- `target_type`, `target_id` and `set` are required. `set` is an object.
- The target must exist when the patch is applied: in an earlier mod, or in a file of the same mod. A patch whose target is missing is an error: `patch target fair 'midsummr' does not exist`.
- A patch of a mod is applied after every definition of that mod has been read, in file order, so it sees the mod's own definitions and every earlier mod's.
- Each key of `set` replaces the whole property: to change one entry of `demand_mult_pm`, write the whole map. There is no deep merge.
- `id` and `type` cannot be patched.
- The patched definition is then checked like any other. A wrong value (`"days": "three"`) is reported at the line of that property in the file that defines it; the message names the type, the id and the property.

Prefer a patch to an override whenever you change fewer than all the values: two mods that patch different properties of the same definition both win, where two overrides leave only the last.

A patch cannot add a definition and cannot remove one. To remove something from the game, override it with a version that does nothing (an empty list, a zero weight) or leave it, and check that nothing needs it.

## Migrations: rename an id without breaking saves

When you rename a definition (as the example mod renamed `fair_loaf` to `harvest_loaf`), everything that still says the old id would break: saves, other mods, your own earlier files. A migration says the old id is now the new one:

```jsonc
[
  { "type": "migration", "target_type": "good", "from": "fair_loaf", "to": "harvest_loaf" }
]
```

- It is per type: `target_type`, `from` and `to` are all required text.
- Anything that looks up the old id (a `spoil_class` or `good` property in another definition, a saved game's stores, markets and recipes) finds the new one. Chains work (`a` to `b` to `c`); a cycle is an error: `Migration cycle for good 'a' (revisits 'a')`.
- A save made before the rename loads: the save's tables are matched to the content by name, and a name with a migration moves its stock, lots, notes and counters onto the new good. The load report says so (`fair_loaf -> harvest_loaf`).
- Without a migration the old good counts as gone, and the save's stock of it is written off, named in the load report (the example in [page 10](10-testing-and-saves.md)).

The base game uses the same tool for its own renames (`content/base/production/migrations.jsonc` renames the business `water_sawmill` to `saw_mill`). A migration can sit in any file of the mod; give it a comment saying which release renamed what.
