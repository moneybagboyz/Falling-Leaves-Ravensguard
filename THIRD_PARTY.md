# Third-party software and assets

Falling Leaves: Ravensguard ships with the pieces below. Each row names the thing, its version, its author, its licence and where the licence text is. This file goes into every build next to the game (`tools/release/build.sh`).
The audio has its own table, `src/Ravensguard.Game/assets/audio/THIRD_PARTY_AUDIO.md`, checked in CI by the audio licence test (every file one row; CC0, royalty-free or commissioned only).

## Engine and runtime

| Name | Version | Author | Licence | Where the text is |
|---|---|---|---|---|
| Godot Engine (.NET build) | 4.7.2 | Juan Linietsky, Ariel Manzur and contributors | MIT | https://godotengine.org/license and the engine's own `--license` text; its third-party notices ship inside the engine binary |
| .NET runtime and libraries | 10.x | Microsoft and contributors | MIT | https://github.com/dotnet/runtime/blob/main/LICENSE.TXT |

## Libraries (NuGet)

| Name | Version | Author | Licence | Where the text is |
|---|---|---|---|---|
| MessagePack for C# | 3.1.12 | Yoshifumi Kawai and contributors | MIT | https://licenses.nuget.org/MIT |
| Steamworks.NET | 2024.8.0 | Riley Labrecque and contributors | MIT | https://licenses.nuget.org/MIT |
| Steamworks SDK redistributable (`steam_api64.dll`, `libsteam_api.so`, in the Steamworks.NET package) | the package's | Valve Corporation | Steamworks SDK Access Agreement (redistributable only by a Steamworks partner, in a build that runs under Steam) | https://partner.steamgames.com |

The Steam library is loaded only when the build names a Steam app id and Steam runs; without it the game runs on the null platform and never touches it.
The tests, the art pipeline and the world tools use other packages (xUnit and similar). None of them is in a build.

## Fonts

| Name | Version | Author | Licence | Where the text is |
|---|---|---|---|---|
| Pixelify Sans | as bundled in `assets/fonts/PixelifySans.ttf` | The Pixelify Sans Project Authors (https://github.com/eifetx/Pixelify-Sans) | SIL Open Font License 1.1 | `assets/fonts/OFL.txt`, shipped as `OFL-PixelifySans.txt` |

## Audio

No audio file ships yet (the engine plays tones it makes at run time). Every file added gets a row in `THIRD_PARTY_AUDIO.md` and, when its licence asks for it, a line here.

## Art

All art is made by the project: drawn and baked by the art pipeline in this repository (`tools/Ravensguard.Art`, `art/`). No third-party image is bundled.

## Content and text

The game's content (`content/base`) and its text (`localization`) are the project's own.
