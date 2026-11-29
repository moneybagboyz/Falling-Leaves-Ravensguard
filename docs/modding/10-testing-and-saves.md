# 10. Testing a mod, and what a save does with it

## The three tools

All three are commands of the `WorldTool` in the repository (`tools/Ravensguard.WorldTool`). With or without the leading dashes (`validate-mod` and `--validate-mod` are the same).

| Command | Does |
|---|---|
| `validate-mod <dir> [--with <dir>]...` | Loads the base game, then each `--with` mod, then `<dir>`, and runs every check the game runs (parsing, types, required properties, references, vocabulary, item qualities, dialogue graphs, migrations). Prints every error and warning as `file:line:column: severity: message`, the list of overrides, and a summary line. Exits 0 when the mod loads, 1 when it does not, 2 for a bad command line. It never uses the cache. |
| `export-schemas <dir>` | Writes the JSON Schemas: `content.schema.json` (a whole content file: an array of definitions of any type, plus `patch` and `migration`), `mod.schema.json` (`mod.json`) and `types/<type>.schema.json` (one definition of one type). |
| `vocabulary` | Prints the condition and effect ids as Markdown ([page 7](07-conditions-and-effects.md)). |

A broken copy of the example mod shows what the errors look like (a good that names a spoil class that does not exist, a fair with a text where a number goes, and a blueprint file with a syntax error):

```text
mods/broken/blueprints/fair_booth.jsonc:3:13: error: Invalid JSON: ',' is an invalid start of a value. LineNumber: 2 | BytePositionInLine: 12.
mods/broken/travel/fairs.jsonc:5:104: error: fair 'harvest_festival': The JSON value could not be converted to System.Int32. Path: $.days | LineNumber: 0 | BytePositionInLine: 92.
mods/broken/goods/goods.jsonc:4:191: error: good 'harvest_loaf'.spoil_class: unknown spoil_class id 'no_such_spoil'
mods/broken/travel/fairs.jsonc:5:3: warning: fair 'harvest_festival' from mod 'example_harvest_fair' overrides definition from mod 'base'
Overrides (the later mod wins):
fair 'harvest_festival': 'example_harvest_fair' overrides 'base'
FAILED: mod 'example_harvest_fair' has 3 error(s) (1 warning(s)).
```

Every error names a file, a line and a column (the property's, where there is one), the type and id, and the cause. A syntax error carries the parser's own message. Errors come before warnings.

## Using the schemas in an editor

Export once, then tell the editor which schema reads which file. In Visual Studio Code, in the workspace's `.vscode/settings.json`:

```json fragment
{
  "json.schemas": [
    { "fileMatch": ["**/mod.json"], "url": "./schemas/mod.schema.json" },
    { "fileMatch": ["mods/**/*.jsonc"], "url": "./schemas/content.schema.json" }
  ],
  "files.associations": { "*.jsonc": "jsonc" }
}
```

The schema follows the loader exactly: an unknown property is flagged (the loader refuses it), a required property that is missing is flagged, and enumerated values are listed. A schema cannot know the things only the whole content can: whether the good you name exists, whether a recipe's mass is sensible, whether a blueprint's rooms are reachable. For those run `validate-mod`.

## Try it in the game

1. Put the mod in the game's `mods` folder ([getting started](01-getting-started.md)) and start the game. Content is read the first time the game needs it after it starts (and again after a blueprint is saved), so restart the game after you edit a mod.
2. Look at the log for lines beginning `[mods]`: each warning of a mod that loaded, and each mod that was left out with its whole report.
3. Look for your content: your plan in the plan library, your landmark in a new world (landmarks are placed when a world is made; an existing world does not gain one).

## What a save does with your mod

A save records which mods it was made with and their versions. When a save is loaded, the game compares that list with what is installed and the content it was made with, and shows a **load report** before anything loads. A missing mod does not refuse a save by itself: goods and recipes it made are written off or moved, by name, and listed. A save is refused only when it cannot be loaded faithfully, for example when the missing mod changed what world generation makes, and then the report names the cause (`Cannot load: ...`).

Here is the example mod's report: a world was made with `example_harvest_fair`, a household chest holds 4,000 g of `harvest_loaf`, and the save is loaded without the mod:

```text
The game content changed since this was made.
Missing mod: example_harvest_fair (version 1.0.0). What it added is no longer in the game.
Content table 'good' changed since this save (no longer in the game: corn_dolly, harvest_loaf); the save was mapped onto it by name.
Warning: goods no longer in the game were written off (quantity in grams, or pieces): harvest_loaf 4,000. Their ledger columns went with their stock, so the mass and coin audits stay exact.
The world, its history and its people still regenerate exactly as saved.
```

What this tells you, line by line:

- **Missing mod** names the mod and the version the save was made with.
- **The table that changed** names what is no longer in the game, and says the save was matched to the content *by name*, not by position, so removing one good does not shuffle the others.
- **The warning** names what was written off and how much. Mass and money are conserved: the stock leaves the books together with its columns.
- The last line says the world's own layers (land, history, people) still come out identically. The load is not refused.

The same save loaded **with** the mod has nothing to report. A mod added to an old save is listed as `New mod not in this save: <id> (<version>).`, and a mod of another version as `Mod changed: <id> (made with <a>, installed <b>).`

Things that keep a save safe as you change your mod:

- **Never reuse an id for something else.** A saved good named `harvest_loaf` is that good; if you make `harvest_loaf` a different thing, the save's stock follows the name.
- **Rename with a migration** ([page 4](04-patches-and-migrations.md)); the save's stock then moves to the new id and the report says `old -> new`.
- **Do not delete what a save may hold** without a migration to what replaces it: its stock is written off.
- Raising a number with a patch changes the future only; it never rewrites what a save already holds.

Saves stay in the current format (v8): a mod adds content, not save keys.

## A checklist before sharing a mod

1. `validate-mod` exits 0, with no warnings you did not mean (each override is on purpose).
2. A `mod.json` with an `id` of your own, a `version`, `"dependencies": ["base"]` and `"load_after": ["base"]`.
3. Every id has a prefix or a name that is unlikely to clash.
4. Renamed ids have a migration.
5. A new game with the mod starts; a save made with it loads without it, with a report you can read.
6. A short text file beside `mod.json` saying what it does and which game version it was made with.
