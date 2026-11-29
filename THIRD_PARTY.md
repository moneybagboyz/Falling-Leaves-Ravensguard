# Third-party software, fonts, audio and art

This list ships with the game. Test RL-7 (`ReleaseChecklistTests`) fails if a bundled font, a NuGet package of the game, or an art file under `src/Ravensguard.Game/assets/` has no row here, or if a row says `TBD`.

Format: one table row per item, with the path or package name in backticks in the first column.

## Engine and runtime

| Item | Source | Licence | Notes |
|---|---|---|---|
| Godot Engine 4.7.2 (.NET) | godotengine.org | MIT | with its bundled third-party components; the engine's own `COPYRIGHT.txt` ships with the export |
| .NET 10 runtime | dot.net | MIT | |
| Steamworks binding | to be named by P8-RL-1 | TBD | must allow shipping; row filled when RL-1 chooses it (R6.4) |

## Code libraries (NuGet)

| Package | Version | Licence | Notes |
|---|---|---|---|
| `MessagePack` | 3.1.12 | MIT | the save format (plan section 2.11) |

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
| `src/Ravensguard.Game/assets/art/*.png` (atlases `terrain`, `terrain2`, `field`, `items`, `mini`, `objects`, `overlays`, `props`, `roofs`, `rig`, `people`, `vehicles`, `vparts`, `season_ramps`) | `tools/Ravensguard.Art` | the project's authors | project-owned | generated; not committed after build as baked atlases are build outputs (plan section 2.11) |
| `src/Ravensguard.Game/assets/spike/*.png` | `tools/Ravensguard.Art` | the project's authors | project-owned | Phase 0 spike art; removed from the release export if unused |
