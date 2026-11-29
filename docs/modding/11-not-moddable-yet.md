# 11. Not moddable yet

A mod is data. These are what it cannot do today, and what to do instead.

| You want | Why not | Instead |
|---|---|---|
| A new rule, a new kind of event, a new system, a script | There are no C# script mods. They come after 1.0. | Tune the numbers of the settings rows with patches ([page 5](05-content-types.md)); use the conditions and effects there are ([page 7](07-conditions-and-effects.md)). |
| A new condition or effect id | The vocabulary is closed on purpose: each id has code behind it. | Combine the existing ones. |
| New words: dialogue, barks, codex pages, hints, the chronicle's sentences, interface text | The string table (`en.csv`) belongs to the game and is frozen; a mod has no table of its own. | Reuse existing keys, or write the mod's own text in the types that hold it ([page 9](09-text-and-localisation.md)). |
| A translation of a mod's text | There is no string table for a mod. | Not yet. |
| A new feast or a new kind of contest | The calendar and the contest kinds (`archery`, `wrestling`) are in code. | Patch an existing fair's days, purse and demand. |
| A new fishing, hunting or hive behaviour | What a trap catches, where a herd goes and how a hive yields are in code. | Change the goods, the pieces and the recipes around them ([page 6](06-phase8-systems.md)). |
| New art, sounds or music | The game's art and audio are not read from mods. | Nothing: the rows that name sounds (`audio_event`, `ambience`, `music`) refer to the game's own files. |
| A new save key | Saves stay v8 and a mod adds none. | A mod's goods and rows are saved by name in the tables the save already has. |
| A different file format | The loader reads `.json` and `.jsonc` only. | |
| Workshop download | No Steam Workshop at 1.0. | A mod is a folder; share it by copying. |
| Changing the base game's files | The base game is read-only to a mod. | Override or patch from your own mod. |

What a mod can already do is a great deal: every good, recipe, building plan, landmark, fair, culture law, species, weight, price and tuning number in the game is content in `content/base`, and a mod written today replaces or extends any of it.
