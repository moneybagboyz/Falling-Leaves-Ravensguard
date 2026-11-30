# Third-party software, fonts, audio and art

This list ships with the game. Test RL-7 (`ReleaseChecklistTests`) fails if a bundled font, a NuGet package of the game, or an art file under `src/Ravensguard.Game/assets/` has no row here, or if a row says `TBD`.

Format: one table row per item, with the path or package name in backticks in the first column.

## Engine and runtime

| Item | Source | Licence | Notes |
|---|---|---|---|
| Godot Engine 4.7.2 (.NET) | godotengine.org | MIT | with its bundled third-party components; the engine's own `COPYRIGHT.txt` ships with the export |
| .NET 10 runtime | dot.net | MIT | |
| Steamworks SDK redistributable (`steam_api64.dll`, `libsteam_api.so`, inside the Steamworks.NET package) | partner.steamgames.com | Steamworks SDK Access Agreement | Valve Corporation; redistributable only by a Steamworks partner, in a build that runs under Steam. Loaded only when the build names a Steam app id and Steam runs; otherwise the game runs on the null platform and never touches it (R6.4) |

## Code libraries (NuGet)

| Package | Version | Licence | Notes |
|---|---|---|---|
| `MessagePack` | 3.1.12 | MIT | the save format (plan section 2.11) |
| `Steamworks.NET` | 2024.8.0 | MIT | Riley Labrecque and contributors; the Steam platform backend (P8-RL-1, `docs/release/builds.md`) |

The tests, the art pipeline and the world tools use other packages (xUnit and similar). None of them is in a build.

## Fonts

| File | Source | Author | Licence | Notes |
|---|---|---|---|---|
| `src/Ravensguard.Game/assets/fonts/PixelifySans.ttf` | github.com/eifetx/Pixelify-Sans | The Pixelify Sans Project Authors | SIL OFL 1.1 | the licence text ships as `src/Ravensguard.Game/assets/fonts/OFL.txt` |

## Audio

Audio rows are kept in `src/Ravensguard.Game/assets/audio/THIRD_PARTY_AUDIO.md` (one row per file, checked by AU-8; only CC0, royalty-free or commissioned). At the time of writing no audio file is bundled. The credits screen prints both lists.

## Art

All art in `src/Ravensguard.Game/assets/art/` is made in this project by `tools/Ravensguard.Art` from the code and data in `art/` and a palette of about 48 colours (`art/palette.jsonc`). No third-party art is bundled. If any art is commissioned, or any piece is made with outside tools, its row goes below with the artist, the terms and a file of the terms.

| Item | Source | Author | Licence | Notes |
|---|---|---|---|---|
| `src/Ravensguard.Game/assets/art/*.png` (atlases `terrain`, `terrain2`, `field`, `items`, `mini`, `objects`, `overlays`, `props`, `roofs`, `rig`, `people`, `vehicles`, `vparts`, `season_ramps`, `monsters`, `war`, `roofset`, `roof_cells`, `roof_houses`, `logo`; the icon `icon`) | `tools/Ravensguard.Art` | the project's authors | project-owned | generated; not committed after build as baked atlases are build outputs (plan section 2.11) |
| `src/Ravensguard.Game/assets/spike/*.png` | `tools/Ravensguard.Art` | the project's authors | project-owned | Phase 0 spike art; removed from the release export if unused |

## Content and text

The game's content (`content/base`) and its text (`localization`) are the project's own.
