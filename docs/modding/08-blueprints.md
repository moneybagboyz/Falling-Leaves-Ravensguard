# 8. Blueprints

One blueprint format serves world generation (the houses of a village), the build tool (the plan library), contracts and mods. A blueprint is a building drawn as text.

## The format

```jsonc
[
  { "type": "blueprint", "id": "harvest_fair_booth", "name": "Harvest fair booth", "wealth": "poor", "cultures": ["any"],
    "legend": { "#": "wall_wattle", "+": "door_wood", "k": "floor_packed_earth", "m": "market_stall" },
    "rooms": { "k": "market" },
    "rows": [
      "#######",
      "#kkkkk#",
      "#kkkkk#",
      "#kkkkk#",
      "###+###"
    ],
    "fixtures": [
      "_______",
      "_m___m_",
      "_______",
      "_______",
      "_______"
    ] }
]
```

That is the example mod's `blueprints/fair_booth.jsonc`. What each part means:

| Property | Meaning |
|---|---|
| `rows` | The ground floor (level 0), one text line per row, one character per one-metre cell. Every row has the same length. `_` is empty. |
| `legend` | What each character is: the id of a build piece (`wall_wattle`, `door_wood`, `floor_packed_earth`; the list is the `build_piece` type), or `$wall` and `$floor`, which the culture's style resolves by wealth (`wealth`: `poor`, `middling`, `rich`). A character not in the legend is an error naming the line. |
| `rooms` | A floor character and the purpose of the room it makes: `sleeping`, `hearth`, `storage`, `gathering`, `worship`, `livestock`, `watch`, `market`, `work:smithing` (any `work:*` accepts any workshop). The room detector must agree: the room the pieces make must be one that satisfies the purpose. |
| `fixtures` | An overlay the same size as `rows` of furniture and workstations (an oven, a stall). |
| `levels` | Extra storeys: `{ "z": 1, "rows": [...], "fixtures": [...] }` for z from +1 to +3 above the ground and -1 to -5 below. |
| `cultures` | Which cultures' plan library lists it: `["any"]` or culture ids. Empty means every culture. |
| `open_air` | An open-air plan (pieces on bare ground; no exterior door is asked of it). |
| `dwelling` | `cottage`, `longhouse` or `burgage`: the checker also tests the beds. |
| `water_side`, `water_m`, `power_w` | A harbour plan's water side (`n`, `e`, `s`, `w`); the metres within which water must lie for a tannery, a dye works or a well (`0`: none needed); the watts a powered plan's machines need. The plan fitter refuses a site that fails, naming the reason. |

A real base-game plan, a small one, to read beside it is `content/base/blueprints/castle_buildings.jsonc` (`castle_hall`, `castle_stables`) or `content/base/blueprints/trades.jsonc` (the bakery).

## What is checked

A plan is read as a building by the same checks the base game's plans pass in CI: legend ids resolve, rows are rectangular, every room is reachable from an outside door, every declared purpose can be satisfied, the room detector agrees with each declared room, beds fit a dwelling, stairs match, and an upper storey is supported. Each problem has a code, a line and a field:

| Code | Means |
|---|---|
| `legend.unknown_piece` | A legend id is not a build piece. Field `legend`. |
| `exterior.no_door` | A walled plan has no door to the outside. |
| `room.unreachable` | A room cannot be reached from an outside door. Field `rows`. |
| `room.not_enclosed`, `room.mixed`, `room.misclassified`, `room.unsatisfiable` | The pieces do not make the room the plan declares. |
| `rooms.unknown_purpose`, `rooms.letter_unused` | A `rooms` entry names a purpose that does not exist, or a letter no cell uses. |
| `support.missing`, `stairs.unmatched` | An upper floor has nothing under it; a stair does not meet another. |
| `housing.capacity`, `housing.unknown_kind` | A dwelling has too few beds for its kind. |

The loader reports a blueprint that fails as `file:line:column: error: ...`; `validate-mod` shows the same.

## The player's blueprints are a mod

In build mode, **Save as blueprint** writes the plan you have drawn to `mods/player_blueprints/blueprints/<id>.jsonc` in the game's user folder, with a generated `mod.json` the first time. The folder is a mod like any other, loaded last, after the base game and the other mods, by the same loader and checks:

```json mod.json
{ "id": "player_blueprints", "name": "The player's blueprints", "version": "0.1.0", "dependencies": ["base"] }
```

- **One blueprint, one file.** The editor holds one blueprint per file.
- **A file the loader cannot take** (a syntax error, an unknown piece) is left out and named, with its file, line, field and cause; the other blueprints still load. The same text in a mod you write is an error that stops that mod.
- **The blueprint editor** opens a saved plan as its text (`rows`, `legend`, `levels`) beside a live preview; each change is checked again with the checks above and every problem is listed with its line and field. Save is refused while a problem would stop the plan reading as a building.
- **Sharing**: copy the plan's `.jsonc` file into a mod of your own, or copy the whole `player_blueprints` folder. A save records `player_blueprints` in its list of mods when you used it; load the save without the folder and the load report names what is affected (the plans the save holds are still in the save).
