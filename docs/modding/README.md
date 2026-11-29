# Modding Falling Leaves: Ravensguard

This guide is for players who want to change the game or add to it. Every part of the game that is data is a mod of the same kind: the base game is itself a mod (`content/base`), and yours is loaded by the same loader, with the same checks, after it.

What a mod is: a folder of text files. No program, no compiler. What a mod can change is data: goods, recipes, buildings, landmarks, fairs, laws, numbers. What it cannot change is code: new kinds of rule, new screens, new simulation systems (see [what is not moddable yet](11-not-moddable-yet.md)).

Everything in this guide is checked against the real loader. The examples are real content from `content/base` (marked as such), or the example mod `mods/example_harvest_fair`, and a test (`ModdingGuideTests`) loads every example in the guide over the base game and checks it against the schemas, so a stale example fails the build.

| Page | What it covers |
|---|---|
| [1. Getting started](01-getting-started.md) | Make a mod, put it where the game finds it, see it load |
| [2. The mod folder](02-mod-folder.md) | `mod.json`, content files, JSON with comments, ids |
| [3. Load order and overrides](03-load-order-and-overrides.md) | Which mod wins, the conflict report, the cache |
| [4. Patches and migrations](04-patches-and-migrations.md) | Change one value; rename an id without breaking saves |
| [5. Content types](05-content-types.md) | All 168 types, with one real example of the commonest |
| [6. The Phase 8 systems](06-phase8-systems.md) | What a mod can add for wildlife, fishing, gambling, bees, contests, minstrels, town walls, castles and harbours |
| [7. Conditions and effects](07-conditions-and-effects.md) | The closed vocabulary, generated from the game |
| [8. Blueprints](08-blueprints.md) | Buildings as text, and the player blueprint mod |
| [9. Text and keys](09-text-and-localisation.md) | Names and lore in a mod; what needs a string key |
| [10. Testing and saves](10-testing-and-saves.md) | `validate-mod`, the schemas, what a save does without your mod |
| [11. Not moddable yet](11-not-moddable-yet.md) | C# scripts, new strings, new rules |

The example mod, `mods/example_harvest_fair`, adds two goods, a recipe, a landmark and a blueprint, overrides one fair, patches another, and migrates a renamed id. It is not loaded unless you copy it into the mods folder.

No Steam Workshop at 1.0: a mod is a folder, shared by copying the folder.
