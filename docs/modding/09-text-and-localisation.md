# 9. Text and keys

The game's own words live in one table, `src/Ravensguard.Game/localization/en.csv`, one row per key, and the game looks every line of its interface, its dialogue, its barks, its manual and its chronicle up by key. That table is part of the game, under a string freeze, and **a mod cannot add rows to it yet**. This page says what a mod can write today because of that, and what it cannot.

## Text a mod writes itself

Some definitions carry their own English text, as plain strings inside the definition. A mod writes these directly, and they show as written:

| Type | Text properties |
|---|---|
| `good`, `fair`, `culture`, `blueprint`, `build_piece`, `craft_recipe`, `forage_item`, `game_species`, `business`, `room_type`, `weapon_shape`, `armour_shape` and most other collections | `name` |
| `landmark` | `name`, `lore`, `lore_unattached`, `lore_keeper_dead` (tokens `{place}`, `{event}`, `{year}`, `{text}`, `{person}`, `{realm}`) |
| `ambition` | `name`, `description` of the ambition and of each step |
| `unique_npc` | `given`, `family` and `byname` (the person's name) |

The example mod's strings are of this kind: `"name": "Harvest loaf"`, and the landmark's lore:

```jsonc fragment
{ "name": "Harvest-home field",
  "lore": "The last sheaf of every harvest is cut here and made into a corn dolly. The people of {place} carry it home in a cart and keep it over the hearth until spring." }
```

A mod's text is shown in English, whatever language the game is set to: there is no table to translate it from. Write it in English, and keep it short; the screens that show it were laid out for the base game's lengths.

## Text that needs a key

Other definitions hold a **key** instead of words, and the key must be a row of the game's table:

- `bark` (`key`), `line` and `dialogue` (`text` of a node and of a choice, in capitals: `D_ST_INTRO`), `hint`, `codex_entry` (its title and body are derived from the id: `man.levy` reads `cx_levy_t` and `cx_levy_b`), `chronicle_type` (`text_key`), `flavour`, `defeat_lesson`, `first_hour` and the onboarding script.

A mod can use these types, and may point them at keys that already exist (a bark that says what the base game's farmer bark says, a dialogue that reuses `D_ONB_BACK` for "Back"), but it cannot give them new words. A key that is not in the table shows as the key itself, in capitals. So a mod that adds a `codex_entry` or a new `dialogue` today adds a page or a line that reads `cx_my_page_t`. Until mods have a table of their own (see [not moddable yet](11-not-moddable-yet.md)), the useful mod types are the ones above that carry their own text, and the ones that carry numbers and ids only: goods, recipes, prices, fairs, laws, blueprints, species, weights, tuning.

## Ids and names

An id is never shown. A name is. Keep ids ASCII `snake_case` and stable (a renamed id needs a [migration](04-patches-and-migrations.md)); change names freely.
