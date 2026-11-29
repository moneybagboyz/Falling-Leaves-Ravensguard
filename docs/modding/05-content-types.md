# 5. Content types

A definition's `"type"` says what kind of thing it is. The game has 169 types; each is a record in the game's code (`src/Ravensguard.Content/Defs/`), and the JSON Schemas the tool exports (`export-schemas`) are made from those records, so the schema of a type is always exactly what the loader accepts: its property names, their types, which are required, and the enumerated values. Open `types/<type>.schema.json` in an editor with the schema configured and it will complete and check as you type; or read the record in the source, whose comments say what each property means and in what unit.

Two kinds of type:

- **Collections** have many definitions: goods, recipes, landmarks, blueprints. A mod adds to them with new ids, replaces one by [overriding](03-load-order-and-overrides.md) its id, or changes one with a [patch](04-patches-and-migrations.md).
- **Settings rows** have exactly one definition (the table marks them "settings row"): the game's tuning numbers, such as `farming_settings` or `tax_policy_defaults`. A mod changes a number with a patch on the row's id; there is no use adding a second row.

Adding a definition is not always enough for the game to use it. A new `good` is found by the markets, the recipe books and the save tables. A new `landmark` is placed in new worlds by the landmark placer. A new `fair` needs a feast the calendar has. A new `culture` is only used by worlds that pick it. Each type's comment in the source says who reads it; the tables below give the base game's file to copy from.

## A few types, with real definitions


A **good**: a bulk or counted commodity. Prices are in mites per kilogram (per piece for a `"unit": "piece"` good); `spoil_class` names a row of the spoilage table (a reference, checked at load); `tags` are free text the rules read (`food`, `staple`).

`content/base/goods/goods.jsonc`:

```jsonc base
[
  { "type": "good", "id": "bread", "name": "Bread", "class": "bread", "state": "solid", "bulk_litres_per_kg": 1.5, "base_price_mites_per_kg": 40.0291, "food_measures_per_kg": 0.80, "spoil_class": "bread", "target_cover_days": 2, "tags": ["food", "staple"] }
]
```

A **spoil class**: how much of a good is lost a day, in parts per million, by kind of store.

`content/base/goods/spoilage.jsonc`:

```jsonc base
[
  { "type": "spoil_class", "id": "bread",       "house_ppm": 250000 }
]
```

A **craft recipe**: `components` is a list of alternatives lists (each inner list is the goods that can fill one slot), `steps` are timed, `results` say what comes out.

`content/base/crafting/recipes_basic.jsonc`:

```jsonc base
[
  {"type": "craft_recipe", "id": "bake_flatbread", "name": "Bake flatbread", "category": "food", "skill": "Baking", "difficulty": 10, "using": ["oven_or_hearth"], "learn": {"known_by_all": true}, "proficiencies": [{"id": "cookery", "time_mult_pm": 1400, "skill_penalty": 5}], "adds_kg": 0.25, "components": [[{"good": "flour", "kg": 0.5}], [{"good": "water", "litres": 0.25}]], "steps": [{"id": "bake", "minutes": 20, "critical": true}], "results": [{"good": "flatbread", "kg": 0.7}]}
]
```

A **crime**: whether it is cried out and what bounty it carries.

`content/base/law/crimes.jsonc`:

```jsonc base
[
  {"type": "crime", "id": "theft",             "cry": true,  "bounty_flat": 100,  "bounty_value_x": 2}
]
```

A **forage item**: what a sweep of the woods finds in a season, as a share (per mille) of the sweep.

`content/base/travel/forage.jsonc`:

```jsonc base
[
  { "type": "forage_item", "id": "wild_herbs", "name": "Wild herbs", "good": "vegetables", "seasons": ["Spring"], "share_pm": 500, "medicinal": true }
]
```

A **room type**: what the building code recognises a room as, by the pieces in it (`requires` lists tags of pieces and how many).

`content/base/build/rooms.jsonc`:

```jsonc base
[
  { "type": "room_type", "id": "market",     "name": "Market square","purpose": "market",    "priority": 35, "min_area": 12, "requires": [{ "tag": "market_stall", "min": 2 }] }
]
```

A **bark**: an ambient line. `conditions` come from the [vocabulary](07-conditions-and-effects.md). `key` is a text key, which a mod cannot add yet ([page 9](09-text-and-localisation.md)).

`content/base/dialogue/barks.jsonc`:

```jsonc base
[
  {"type": "bark", "id": "work.farmer.a", "key": "B_WORK_FARMER_A", "radius_m": 8, "cooldown_s": 60, "duration_s": 3, "channel": "ambient", "conditions": [{"id": "speaker_job_is", "args": {"job": "farmer"}}, {"id": "daytime"}]}
]
```

A **game species**: an animal that can be hunted and butchered, by where and when it lives and what its carcass gives.

`content/base/travel/game.jsonc`:

```jsonc base
[
  { "type": "game_species", "id": "hare", "name": "Hare", "mass_kg": 4, "weight_pm": 300, "biomes": ["Grassland", "TemperateForest", "Steppe", "Taiga", "RiverValley"],
    "butcher": { "muscle": { "good": "meat_fresh", "share_pm": 440, "recover_pm": 1000 }, "skin": { "good": "hide_raw", "share_pm": 70, "recover_pm": 1000 }, "fat": { "good": "tallow", "share_pm": 40, "recover_pm": 600 }, "bone": { "good": "bone", "share_pm": 120, "recover_pm": 750 }, "organs": { "good": "offal", "share_pm": 60, "recover_pm": 1000 } } }
]
```


A **landmark** and a **blueprint** have an example of their own: the example mod's `landmarks/landmarks.jsonc` and `blueprints/fair_booth.jsonc`, and [page 8](08-blueprints.md) for blueprints.

## Every type

The table is the loader's own list. A test checks it against the game's type registry, so a type added to the game is added here.


### Goods, items and crafting

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `good` | A commodity or counted piece (bread, iron, a lute) | 148 | `content/base/goods/goods_production.jsonc` |
| `spoil_class` | How fast a good rots, by kind of store | 19 | `content/base/goods/spoilage.jsonc` |
| `quality_tiers` | The one scale of item quality (settings row) | 1 | `content/base/goods/quality.jsonc` |
| `material` | A material with its mechanical numbers (iron, oak, a tissue) | 44 | `content/base/materials/tissues_v2.jsonc` |
| `container` | A sack, chest, barrel or other holder | 9 | `content/base/items/containers.jsonc` |
| `weapon_shape` | A weapon's shape and edge numbers | 33 | `content/base/items/weapons.jsonc` |
| `armour_shape` | A piece of armour or clothing | 46 | `content/base/items/armour.jsonc` |
| `shield_shape` | A shield | 4 | `content/base/items/shields.jsonc` |
| `improvised` | Anything with a shape that is not a weapon, used as one | 12 | `content/base/combat/improvised.jsonc` |
| `ammo` | An arrow or bolt | 5 | `content/base/combat/ranged.jsonc` |
| `launcher` | A bow or crossbow | 2 | `content/base/combat/ranged.jsonc` |
| `craft_recipe` | A crafting recipe (components, steps, results) | 197 | `content/base/crafting/recipes_vehicles.jsonc` |
| `craft_station` | A workstation and the qualities it gives | 36 | `content/base/crafting/requirements.jsonc` |
| `craft_tool` | A tool and the qualities it carries | 26 | `content/base/crafting/requirements.jsonc` |
| `craft_settings` | Crafting and guild numbers (settings row) | 1 | `content/base/crafting/guilds.jsonc` |
| `requirement_set` | A reusable set of recipe requirements | 5 | `content/base/crafting/requirements.jsonc` |
| `proficiency` | A way of working that speeds a recipe | 48 | `content/base/crafting/proficiencies.jsonc` |
| `manuscript` | A written work that teaches recipes | 8 | `content/base/crafting/proficiencies.jsonc` |
| `guild` | A craft guild | 3 | `content/base/crafting/guilds.jsonc` |
| `recipe` | A production recipe of a business station (older shape of craft_recipe) | 0 | no base rows |
| `artefact_names` | Name lists for named artefacts | 9 | `content/base/names/artefacts.jsonc` |

### Production, land and the economy

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `business` | A kind of business, its stations, staff and recipes | 40 | `content/base/production/businesses.jsonc` |
| `extraction` | A mining, quarrying, felling or hunting job | 17 | `content/base/production/extraction.jsonc` |
| `resource_settings` | Carcass and mine numbers (settings row) | 1 | `content/base/production/extraction.jsonc` |
| `prospect_rules` | Prospecting and mineral rights (settings row) | 1 | `content/base/production/prospecting.jsonc` |
| `ownership_rules` | Owned businesses, shares and stalls (settings row) | 1 | `content/base/production/ownership.jsonc` |
| `chain` | An industry chain of stages | 3 | `content/base/production/industry/chains.jsonc` |
| `stage_kind` | One stage of an industry chain, and its tiers | 17 | `content/base/production/industry/chains.jsonc` |
| `industry_settings` | Industry numbers (settings row) | 1 | `content/base/production/industry/chains.jsonc` |
| `large_building_rules` | Large buildings (settings row) | 1 | `content/base/production/large_buildings.jsonc` |
| `scale_settings` | Economies of scale (settings row) | 1 | `content/base/production/scale.jsonc` |
| `economy_tuning` | Economy tuning numbers (settings row) | 1 | `content/base/economy/tuning.jsonc` |
| `growth_tuning` | Background growth numbers (settings row) | 1 | `content/base/economy/growth.jsonc` |
| `needs_basket` | What a household of a class eats and wears | 3 | `content/base/economy/needs.jsonc` |
| `spending_rule` | How a household of a role spends its coin | 5 | `content/base/economy/spending.jsonc` |
| `land_rules` | Land and deeds (settings row) | 1 | `content/base/economy/land.jsonc` |
| `money_settings` | Coinage and money (settings row) | 1 | `content/base/economy/money.jsonc` |
| `tax_policy_defaults` | Tax, rent and toll defaults (settings row) | 1 | `content/base/economy/taxes.jsonc` |
| `trade_settings` | Trade screen and hiring numbers (settings row) | 1 | `content/base/economy/trade.jsonc` |
| `customs_rate` | A customs rate by good | 2 | `content/base/rule/customs.jsonc` |
| `crop` | A crop and its field work | 6 | `content/base/farming/crops.jsonc` |
| `farming_settings` | Farming numbers (settings row) | 1 | `content/base/farming/farming.jsonc` |
| `species` | A breed of working or riding animal | 7 | `content/base/animals/species.jsonc` |
| `wagon_rules` | Wagon and chariot numbers (settings row) | 1 | `content/base/siege/wagons.jsonc` |
| `vehicle_blueprint` | A fixed vehicle template | 22 | `content/base/vehicles/templates.jsonc` |
| `vehicle_part` | A part of a vehicle | 75 | `content/base/vehicles/parts.jsonc` |
| `vehicle_tuning` | Rolling resistance by surface (settings row) | 1 | `content/base/vehicles/tuning.jsonc` |
| `vehicle_water` | Vehicles on water (settings row) | 1 | `content/base/vehicles/water.jsonc` |

### Building

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `blueprint` | A building or room template as text rows | 121 | `content/base/blueprints/industry_tiers.jsonc` |
| `build_piece` | A placeable wall, floor, door, fixture or furniture piece | 175 | `content/base/build/pieces.jsonc` |
| `room_type` | A recognised kind of room | 52 | `content/base/build/rooms.jsonc` |
| `culture_style` | How a culture builds (wall and floor choices) | 5 | `content/base/build/styles.jsonc` |
| `construction_rules` | Construction numbers (settings row) | 1 | `content/base/build/construction.jsonc` |
| `contract_rules` | Building contract numbers (settings row) | 1 | `content/base/build/contracts.jsonc` |
| `power_piece` | A machine piece driven by a wheel or shaft | 21 | `content/base/build/power_pieces.jsonc` |
| `water_power_rules` | Water-power numbers (settings row) | 1 | `content/base/build/water_power.jsonc` |
| `fire_upkeep` | Fire upkeep tables (settings row) | 1 | `content/base/fire/upkeep.jsonc` |
| `fuel_class` | A fuel class of the fire rule | 6 | `content/base/fire/fuels.jsonc` |
| `heist_template` | A heist site's template | 13 | `content/base/blueprints/underground/heist.jsonc` |

### Region, world generation and places

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `worldgen_settings` | Continent generation defaults (settings row) | 1 | `content/base/worldgen/settings.jsonc` |
| `worldgen_history` | History generation defaults (settings row) | 1 | `content/base/worldgen/history.jsonc` |
| `worldgen_region` | Embark-region generation defaults, and the placer versions (settings row) | 1 | `content/base/worldgen/region.jsonc` |
| `weather_settings` | Seasons, fronts and temperature (settings row) | 1 | `content/base/weather/weather.jsonc` |
| `landmark` | An authored place the generator may add to a world | 40 | `content/base/landmarks/landmarks.jsonc` |
| `unique_npc` | An authored person who keeps a place | 30 | `content/base/npcs/unique.jsonc` |
| `site_template` | An underground or ruined site kind | 28 | `content/base/sites/site_templates.jsonc` |
| `site_room` | An underground room template | 37 | `content/base/blueprints/underground/barrows_caves_mines.jsonc` |
| `site_item` | A thing found at a site | 26 | `content/base/sites/loot_tables.jsonc` |
| `site_loot_table` | A loot table of a site | 10 | `content/base/sites/loot_tables.jsonc` |
| `site_monster` | A rare monster's behaviour at a site | 6 | `content/base/sites/monsters.jsonc` |
| `site_trap` | A trap of a site | 7 | `content/base/sites/traps.jsonc` |
| `site_constants` | Exploration numbers (settings row) | 1 | `content/base/sites/constants.jsonc` |
| `body_plan` | A creature's body plan | 9 | `content/base/bodies/monsters.jsonc` |
| `culture` | A culture pack (names, laws, the vice stances) | 4 | `content/base/cultures/cultures.jsonc` |
| `name_pool` | Personal names of a culture | 4 | `content/base/names/names.jsonc` |
| `origin` | A way to begin the game | 8 | `content/base/origins/origins.jsonc` |
| `first_hour` | The first hour of one origin | 8 | `content/base/onboarding/first_hour.jsonc` |
| `onboarding_settings` | First hour and practice yard numbers (settings row) | 1 | `content/base/onboarding/first_hour.jsonc` |

### Travel and the road

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `encounter` | A road encounter | 25 | `content/base/travel/encounters.jsonc` |
| `camp_event` | A night event of a camp | 12 | `content/base/travel/camp.jsonc` |
| `fair` | A feast or fair on the calendar | 4 | `content/base/travel/fairs.jsonc` |
| `forage_item` | What a foraging sweep finds in a season | 6 | `content/base/travel/forage.jsonc` |
| `game_species` | A game animal that can be hunted and butchered | 7 | `content/base/travel/game.jsonc` |
| `travel_settings` | Travel numbers (settings row) | 1 | `content/base/travel/settings.jsonc` |
| `exposure_settings` | Exposure and clothing tuning (settings row) | 1 | `content/base/clothing/exposure.jsonc` |
| `wardrobe` | A starting wardrobe by social class | 3 | `content/base/clothing/wardrobe.jsonc` |

### People, law and society

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `crime` | A kind of crime | 25 | `content/base/law/crimes.jsonc` |
| `punishment` | A punishment table | 19 | `content/base/law/punishments.jsonc` |
| `law_settings` | Law numbers (settings row) | 1 | `content/base/law/settings.jsonc` |
| `deed` | What a chronicle entry does to a person's standing | 60 | `content/base/society/deeds.jsonc` |
| `grievance_kind` | A kind of grievance | 18 | `content/base/society/grievances.jsonc` |
| `family_settings` | Family and lifespan numbers (settings row) | 1 | `content/base/society/family.jsonc` |
| `slavery_rules` | Slavery numbers (settings row) | 1 | `content/base/society/slavery.jsonc` |
| `disease_settings` | Illness and plague numbers (settings row) | 1 | `content/base/disease/plague.jsonc` |
| `illness` | One illness | 5 | `content/base/medicine/illness.jsonc` |
| `treatment` | One treatment | 13 | `content/base/medicine/treatments.jsonc` |
| `medical_aid` | A walking or carrying aid | 3 | `content/base/medicine/aids.jsonc` |
| `medicine_price` | A physician's service and its fee | 12 | `content/base/medicine/prices.jsonc` |
| `medicine_rules` | Physician numbers (settings row) | 1 | `content/base/medicine/prices.jsonc` |
| `pain_relief` | Pain relief of one dose | 3 | `content/base/medicine/relief.jsonc` |
| `healing_table` | The healing table of wounds (settings row) | 1 | `content/base/medicine/healing.jsonc` |
| `doctrine` | The doctrines of a religion | 5 | `content/base/faith/doctrines.jsonc` |
| `religion_template` | The template of a religion | 4 | `content/base/faith/religion_templates.jsonc` |
| `faith_settings` | Faith and church numbers (settings row) | 1 | `content/base/faith/settings.jsonc` |

### Rule, politics and war

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `office` | An office a lord fills | 8 | `content/base/rule/offices.jsonc` |
| `rule_settings` | Rule and income numbers (settings row) | 1 | `content/base/rule/dues.jsonc` |
| `politics_settings` | Diplomacy and AI-lord numbers (settings row) | 1 | `content/base/politics/settings.jsonc` |
| `lord_action` | An action a lord may take | 10 | `content/base/politics/considerations.jsonc` |
| `opinion_kind` | A kind of opinion modifier | 16 | `content/base/politics/opinion.jsonc` |
| `unrest_settings` | Unrest and revolt numbers (settings row) | 1 | `content/base/unrest/settings.jsonc` |
| `army_rules` | Warband numbers (settings row) | 1 | `content/base/war/armies.jsonc` |
| `arms_rules` | Arms and armoury numbers (settings row) | 1 | `content/base/war/arms.jsonc` |
| `troop_role` | A role in a company | 10 | `content/base/war/troops.jsonc` |
| `loadout_template` | A soldier's loadout | 13 | `content/base/war/loadouts.jsonc` |
| `soldier_rules` | Soldiers' constants (settings row) | 1 | `content/base/war/loadouts.jsonc` |
| `bandit_style` | A bandit band's style | 3 | `content/base/combat/bandit_styles.jsonc` |
| `abstract_battle` | Abstract battle constants (settings row) | 2 | `content/base/abstract/battle.jsonc` |
| `count_battle` | Count-battle tables (settings row) | 1 | `content/base/abstract/count_battle.jsonc` |
| `siege_rules` | Siege numbers (settings row) | 1 | `content/base/siege/walls.jsonc` |
| `wall_stat` | The strength of a kind of wall | 8 | `content/base/siege/walls.jsonc` |
| `engine_rules` | Siege-engine numbers (settings row) | 1 | `content/base/siege/engines.jsonc` |
| `engine_stat` | One siege engine | 7 | `content/base/siege/engines.jsonc` |
| `assault_rules` | Assault numbers (settings row) | 1 | `content/base/siege/assault.jsonc` |
| `chariot_rules` | Chariot numbers (settings row) | 1 | `content/base/siege/wagons.jsonc` |
| `sea_rules` | Sailing, sea state and harbours (settings row) | 1 | `content/base/naval/sea.jsonc` |

### Fighting

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `combat_calibration` | Resolver tunables (settings row) | 1 | `content/base/combat/calibration.jsonc` |
| `melee_tuning` | Real-time fight tunables (settings row) | 1 | `content/base/combat/calibration.jsonc` |
| `mounted_tuning` | Mounted combat tunables (settings row) | 1 | `content/base/combat/mounted.jsonc` |
| `morale_rules` | Morale in a fight (settings row) | 1 | `content/base/combat/morale.jsonc` |
| `captivity_rules` | Defeat, captivity and ransom (settings row) | 1 | `content/base/combat/captivity.jsonc` |
| `combat_stance` | A combat stance | 6 | `content/base/combat/stances.jsonc` |
| `fight_kit` | What a group fights with | 19 | `content/base/sites/monsters.jsonc` |
| `weather_combat` | Weather effects in a fight | 10 | `content/base/combat/weather_mods.jsonc` |
| `battle_order` | An order kind | 23 | `content/base/battle/orders.jsonc` |
| `battle_rules` | Formation layer constants (settings row) | 1 | `content/base/battle/formations.jsonc` |
| `bubble_rules` | Battle bubble constants (settings row) | 1 | `content/base/battle/bubble.jsonc` |
| `cavalry_rules` | Cavalry constants (settings row) | 1 | `content/base/battle/cavalry.jsonc` |
| `formation_shape` | A formation's layout and pace | 11 | `content/base/battle/formations.jsonc` |
| `captain_rule` | A captain's rule | 17 | `content/base/battle/captains.jsonc` |
| `wound_library` | The hash-consed wound templates | 1 | `content/base/abstract/wound_library.json` |
| `wound_table` | One cell of the wound tables | 77 | `content/base/abstract/wound_tables.json` |
| `wound_table_meta` | The wound tables' header | 1 | `content/base/abstract/wound_tables.json` |
| `wound_templates` | Recorded wounds by outcome (none in the base game) | 0 | no base rows |
| `heist_lock` | A lock quality | 5 | `content/base/heists/locks.jsonc` |
| `heist_settings` | Heist numbers (settings row) | 1 | `content/base/heists/settings.jsonc` |

### Talk, text and the manual

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `dialogue` | An authored dialogue of a unique person | 30 | `content/base/dialogue/unique/rival_brother_cuthred.jsonc` |
| `line` | A systemic spoken line | 302 | `content/base/dialogue/lines.jsonc` |
| `bark` | An ambient line | 122 | `content/base/dialogue/barks.jsonc` |
| `rumour_type` | What a chronicle entry means to gossip | 82 | `content/base/dialogue/rumours.jsonc` |
| `talk_settings` | Talk, mood and rumour numbers (settings row) | 1 | `content/base/dialogue/rumours.jsonc` |
| `chronicle_type` | A chronicle entry type | 471 | `content/base/chronicle/types.jsonc` |
| `flavour` | A piece of flavour prose | 481 | `content/base/combat/flavour/consequence.jsonc` |
| `codex_entry` | A page of the manual | 140 | `content/base/codex/world.jsonc` |
| `defeat_lesson` | What a defeat teaches | 35 | `content/base/codex/lessons.jsonc` |
| `hint` | A one-line contextual hint | 55 | `content/base/onboarding/hints.jsonc` |

### Behaviour, ambitions, audio

| Type | What it is | Rows in the base game | Look at |
|---|---|---|---|
| `schedule` | A day plan | 8 | `content/base/behaviour/schedules.jsonc` |
| `utility_profile` | The utility scorer's tuning (settings row) | 1 | `content/base/behaviour/utility.jsonc` |
| `crowd_tuning` | Market and crowd tuning (settings row) | 1 | `content/base/behaviour/crowd.jsonc` |
| `odd_job_tuning` | Odd job tuning (settings row) | 1 | `content/base/behaviour/crowd.jsonc` |
| `contract_kind` | A kind of work contract | 44 | `content/base/contracts/kinds.jsonc` |
| `contract_settings` | Contract numbers (settings row) | 1 | `content/base/contracts/kinds.jsonc` |
| `ambition` | A goal with milestones | 30 | `content/base/ambitions/ambitions.jsonc` |
| `achievement` | An achievement, earned from the world's own record (P8-RL-1) | 30 | `content/base/achievements/achievements.jsonc` |
| `autopilot_settings` | Autopilot numbers (settings row) | 1 | `content/base/autopilot/settings.jsonc` |
| `activity` | How the autopilot trains a skill | 4 | `content/base/autopilot/activities.jsonc` |
| `means` | A means the autopilot may use | 29 | `content/base/autopilot/means.jsonc` |
| `audio_event` | A sound hook | 22 | `content/base/audio/events.jsonc` |
| `ambience` | An ambience row | 36 | `content/base/audio/ambience.jsonc` |
| `music` | A piece of music for a state | 3 | `content/base/audio/music.jsonc` |


Two types have no rows in the base game: `recipe` (the older production recipe shape; new recipes are `craft_recipe`) and `wound_templates`. They load, but there is nothing to copy from.

Type names also reserved by the loader: `patch` and `migration` ([page 4](04-patches-and-migrations.md)).
