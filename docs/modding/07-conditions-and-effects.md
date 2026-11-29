# 7. Conditions and effects

The game's data says *when* something applies with **conditions** and *what happens* with **effects**. They are deliberately a small, typed, closed vocabulary, not a scripting language: a mod cannot invent a condition or an effect (that needs code, [page 11](11-not-moddable-yet.md)), but it can use every one the game has, anywhere a `conditions` or `effects` list is accepted. An id the game does not know is an error naming the file and line: `bark 'x': unknown condition id 'no_such_thing'`.

## Where they go

- `conditions`: a list on barks, systemic lines, road encounters, dialogue choices, ambition steps and a few other types. Every condition in the list must hold.
- `effects`: a list on a dialogue node, run when the node is reached.
- Each entry is an object `{ "id": ..., "args": { ... } }`. Arguments are text, even numbers (`"value": "20"`); a condition with no arguments needs no `args`.
- The loader checks every `conditions` and `effects` list found anywhere in a definition, so a misspelling is caught at load, not in play.

A real use, the base game's farmer bark (a bark when the speaker is a farmer, by day):

```jsonc base
[
  {"type": "bark", "id": "work.farmer.a", "key": "B_WORK_FARMER_A", "radius_m": 8, "cooldown_s": 60, "duration_s": 3, "channel": "ambient", "conditions": [{"id": "speaker_job_is", "args": {"job": "farmer"}}, {"id": "daytime"}]}
]
```

Conditions with arguments, as the base game writes them:

```jsonc fragment
[
  { "id": "speaker_job_is", "args": { "job": "smith" } },
  { "id": "mood_below", "args": { "value": "-20" } },
  { "id": "season_is", "args": { "season": "winter" } },
  { "id": "weather_is", "args": { "state": "Overcast" } },
  { "id": "relationship_tier", "args": { "tier": "stranger" } },
  { "id": "terrain_near", "args": { "kind": "woodland", "within_m": "60" } },
  { "id": "hungry_year" }
]
```

Effects, as the base game's dialogues write them:

```jsonc fragment
[
  { "id": "set_flag", "args": { "flag": "mentor_met" } },
  { "id": "give_item", "args": { "item": "lantern", "count": "1" } },
  { "id": "add_trust", "args": { "pm": "80" } },
  { "id": "add_rumour", "args": { "kind": "road_bandits", "place": "nearest_forest" } },
  { "id": "start_contract", "args": { "kind": "deliver" } },
  { "id": "end_dialogue" }
]
```

`start_contract` takes a `kind` from a closed list (the kinds of odd job a speaker can offer, plus the onboarding script's own two); another value is an error: `effect 'start_contract' has kind 'x', which is not one of deliver, farmwork, first, guard, haul, loan, tendshop`.

## An ambition from the vocabulary

An ambition's steps are lists of conditions, each with its own rule for progress in the game. This ambition uses three conditions the base game's ambitions use, with the same arguments, and opens one of the base game's goals:

```jsonc
[
  { "type": "ambition", "id": "example_a_name_in_the_vale", "tier": "start", "opens": ["win_a_name"], "name": "A name in the vale",
    "description": "Be known in the district before you are known anywhere else.",
    "steps": [
      { "id": "find_a_patron", "name": "Find a patron", "description": "Someone with a banner must vouch for you.",
        "conditions": [ { "id": "knows_person", "args": { "kind": "lord", "min_trust": "20" } } ] },
      { "id": "earn_a_horse", "name": "Earn a warhorse", "conditions": [ { "id": "has_item", "args": { "item": "horse_war" } } ] },
      { "id": "win_renown", "name": "Win renown", "description": "Be spoken of well in the district.",
        "conditions": [ { "id": "has_reputation_at_least", "args": { "scope": "district", "value": "40" } } ] }
    ] }
]
```

## The vocabulary

This list is generated from the game (`dotnet run --project tools/Ravensguard.WorldTool -c Release -- vocabulary`) and a test checks it against `BaseVocabulary`, so it is exactly what the loader accepts. The ids are in groups in the source (`src/Ravensguard.Content/BaseVocabulary.cs`): the first dozen are the general ones, then the road, then talk, then the ambitions' tree. A condition's arguments are read by the system that evaluates it; the base game's own definitions are the best reference for what each takes (search `content/base` for `"id": "<name>"`).

<!-- vocabulary:begin -->
Conditions (`{ "id": ... }` in a `conditions` list):

- `has_proficiency`
- `has_item`
- `has_coin_at_least`
- `has_followers_at_least`
- `is_in_place_kind`
- `owns_building`
- `knows_person`
- `season_is`
- `near_fire`
- `has_reputation_at_least`
- `completed_contract_count`
- `has_rank`
- `road_tier_at_most`
- `danger_at_least`
- `terrain_near`
- `hero_party_strength_below`
- `holy_day_within`
- `chronicle_within`
- `lords_land`
- `near_tavern`
- `evening`
- `daytime`
- `night`
- `rain_within`
- `storm_within`
- `river_crossing`
- `heavy_rain`
- `gate_or_bridge`
- `hungry_year`
- `deep_woodland`
- `war_within_km`
- `weather_is`
- `forage_stock_at_least`
- `hero_is_armed`
- `warband_near`
- `speaker_job_is`
- `speaker_job_class`
- `mood_below`
- `mood_above`
- `relationship_at_least`
- `relationship_tier`
- `is_kin`
- `time_of_day_is`
- `knows_rumour_kind`
- `hero_is_bloody`
- `hero_wealth_visible`
- `speaker_has_need`
- `feast_today`
- `flag_set`
- `speaker_is_shopkeeper`
- `speaker_is_child`
- `speaker_sex`
- `market_dear`
- `unrest_high`
- `alarm_near`
- `in_combat`
- `hero_is_ragged`
- `rumour_hop_is`
- `rumour_via`
- `rumour_garbled`
- `holds_fief_rank`
- `rules_realm`
- `founded_faction`
- `dynasty_generations`
- `slew_monster`
- `owns_works_tier`
- `holds_guild_office`
- `holds_church_office`
- `owns_relic`
- `wealth_at_least`
- `leads_men_at_least`
- `won_battles`

Effects (`{ "id": ..., "args": { ... } }` in an `effects` list):

- `start_contract`
- `give_item`
- `add_rumour`
- `set_flag`
- `add_trust`
- `end_dialogue`

Closed argument values:

- `start_contract` argument `kind`: `guard`, `haul`, `deliver`, `tendshop`, `farmwork`, `first`, `loan`
<!-- vocabulary:end -->
