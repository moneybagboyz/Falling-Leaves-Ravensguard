# Builds, the platform layer and crash reports

How a release build is made, how the game runs under Steam or without it, and how crash reports are sent. The rules are in `docs/specs/phase8/16-release.md` (section 7 says what P8-RL-1 built); this page is the how-to.

## 1. Making a build

Needs the .NET 10 SDK, the **Godot 4.7.2 .NET** editor binary and its **export templates** (`Godot_v4.7.2-stable_mono_export_templates.tpz`, installed through Editor, Manage Export Templates, or unzipped into `~/.local/share/godot/export_templates/4.7.2.stable.mono` on Linux and `%APPDATA%\Godot\export_templates\4.7.2.stable.mono` on Windows).

```
tools/release/build.sh --godot /path/to/Godot_v4.7.2-stable_mono_linux.x86_64 --target all --version 1.0.0 --out build
```

| Step | What it does |
|---|---|
| stamp | `tools/release/stamp.py` writes `src/Ravensguard.Game/build_info.json` (`version`, `commit`, `date`). The version is `--version` (a tag such as `v1.0.0` is accepted), else the `VERSION` file. The file is git-ignored and packed into the export (`include_filter`); the game reads it as `res://build_info.json` (`Diagnostics/BuildStamp.cs`). Every save header and every report carries the version; the commit is in every report. A run from the editor has no stamp and reads as `0.4.0-dev`. |
| content cache | `WorldTool content-cache <dir>` loads `content/base` once with a cache folder. The build puts the result in `content_cache/` next to the game, and the first start copies it into `user://content_cache` (`NewGameServices.SeedContentCache`), so the content is not validated again on the player's machine. |
| import, export | `godot --headless --import`, then `--export-release "Linux"` and `"Windows Desktop"` (presets in `src/Ravensguard.Game/export_presets.cfg`; the export builds `src/Ravensguard.Game/Ravensguard.Game.sln`, which only has the Godot configurations, with the `ExportRelease` configuration, so `DEBUG` is not defined). |
| ship | Next to the game: `content/base` (the game reads it from there), `content_cache/`, `localization/en.csv` (the self-test reads the English rows from it; the package has only the compiled translation), `THIRD_PARTY.md`, `OFL-PixelifySans.txt`, `THIRD_PARTY_AUDIO.md`, `VERSION`. |
| smoke | The Linux export is run headless: `--smoke`, then `--selftest`; either one logging `SCRIPT ERROR`, `Unhandled exception`, `FAILED` or `ERROR` fails the build. The Windows export is smoked the same way in the workflow, on a Windows runner, with `Ravensguard.console.exe`. |

Outputs: `build/linux/Ravensguard.x86_64` (+ `.pck`, `data_Ravensguard.Game_linuxbsd_x86_64/`) and `build/windows/Ravensguard.exe` (+ `Ravensguard.console.exe`). About 175 MB each; the depot limit is 2 GB.

**CI.** `.github/workflows/release.yml` runs on a `v*` tag, or by hand with a version. A Linux job and a Windows job each export, smoke and upload a workflow artifact kept 14 days. **Nothing is published**: no release page, no Steam upload (no public build before 1.0). The Godot zip and the templates are checked against SHA-256 values at the top of the file; change them with `GODOT_VERSION`. The ordinary `ci.yml` job already builds, tests and smokes the editor build on every push.

**What a release build leaves out.** Defined `DEBUG` is the line: `UI/DevConsole.cs`, `Debug/SimInspector.cs` and `DevContext.RegisterBuiltins` (the dev verbs) are inside `#if DEBUG`, and `App.cs` creates them only there. No code writes `SourceReason.DevOnly`. The dev staging calls the smoke makes (`DebugIndustry` and the like) refuse outside a debug build, so the export smoke skips the steps that need them (`Phase3Smoke`). Test RL-2 holds all of this.

**Licences.** `THIRD_PARTY.md` (root) lists the engine, the runtime, the libraries, the font and the art; the audio has its own table. Both go next to every build. A new library, font or audio file needs its row in the same commit.

## 2. The platform layer

`Ravensguard.Sim/Platform/IPlatform.cs`: the user name, achievements, a small cloud (read and write a named text), the overlay state and the Deck's resume signal. Backends:

| Backend | When | Notes |
|---|---|---|
| `NoPlatform` | tests; a build outside Steam; Steam not running; `--no-platform`; `--smoke` and `--selftest` | every call says no; the game keeps its own achievements and settings and plays the same |
| `MemoryPlatform` | tests only | the fake store; records unlocks and cloud files, can switch the cloud off |
| `SteamPlatform` (`Game/Platform/SteamPlatform.cs`) | the build names an app id (`ravensguard/steam_app_id` in `project.godot`, 0 now) and Steam runs | Steamworks.NET 2024.8.0 (MIT, from NuGet, added to the Game project). Compiled and read here, **not run**: it needs a Steam client and an app id |

`PlatformChooser.Choose` takes the store backend only when it starts; a missing native library, a Steam that is not running or a thrown error is the null platform, logged, not an error. `PlatformHost.Pump()` runs the store's callbacks once a frame; `PlatformHost.Shutdown()` closes it.

**To switch Steam on (steps for the owner, after the store page exists, D7):**
1. Put the Steam app id in `ravensguard/steam_app_id` (project settings) in the release build. For a local try, a `steam_appid.txt` with the id next to the executable also works with Steam running.
2. Make the 30 achievements in Steamworks (Stats and Achievements). The API names are in `content/base/achievements`: the id with its dots as underscores, upper case (`ach.first_step` is `ACH_FIRST_STEP`), or the `platform_id` of the row. A test (`RL4`) holds that they are all different.
3. Turn on Steam Cloud for the app and add one file name, `settings.json`, with a small byte limit (a few KB; the game writes about 1 KB). Nothing else is ever written to the cloud.
4. Ship the native library with the build: the Steamworks.NET package carries `steam_api64.dll` (Windows) and `libsteam_api.so` (Linux) under `runtimes/<rid>/native`; the export puts them in `data_Ravensguard.Game_*`. Check they sit next to the game, and that the licence row in `THIRD_PARTY.md` fits the Steamworks agreement you signed.
5. Run the build under Steam on both systems and on the Deck; look at the overlay, an unlock (the game also tells the store everything already earned at each start, `AchievementSync`), and the cloud file in the Steam client. Then update the "not run" note here.

**Achievements** are content (`achievement`, `content/base/achievements/achievements.jsonc`; the name and the text are `ach_t_<id>` and `ach_d_<id>` in `en.csv`). They are read from the world, never written to it (`AchievementWatch`), every ten real seconds from the barrier, and kept in `user://profile/achievements.json` (not in the save: the save stays v8 and is untouched). The list is the **Achievements** tab of the settings screen, with or without Steam; an Ironman unlock carries a mark.

**Cloud** is the settings only: `SettingsCloud` packs the portable settings (everything but the `display/` section) with a time stamp into `settings.json`; the newer side wins at start; a save writes through. Saves stay local.

## 3. Crash reports

Nothing is sent unless **both** hold: the build has an upload address, and the player chose "always send". The address is empty in the repository.

- **Address.** `ravensguard/crash_report_url` in `project.godot` (a build setting), overridden by the first line of `crash_report_url.txt` next to the executable or in `user://` (a line starting with `#` is a comment). Only `https://` is accepted, and `http://` only for the local machine (a test server). Anything else is "not set". The owner's server must accept `POST` of `application/zip`, with the headers `X-Report-Id` and `X-Game-Version`, and answer 2xx; the game reads nothing else from the answer.
- **The question.** At the next start after a crash, with an address set and no answer yet, the title shows one question (`CrashUploadScreen`), saying plainly what is in the zip: the last 5,000 lines of the log, the newest autosave, the list of content and mods, the system information; no name and no folder path. "No, keep reports here" is first and is what Esc does. "Yes, always send" turns the setting on, allows report zips to be written, and sends what waits. Asked once; the answer is in `user://profile/crash_upload.json`. **Settings, Privacy** has the same switch (off turns it off at once), and a note when this build has no address (the switch is then greyed).
- **What is sent.** Only crash and hang reports, never an F8 bug report. Up to 3 per launch, the newest first, none older than 14 days.
- **Limits.** 25 MB per zip; a bigger one is cut down (a full save, then the autosave, the replay trace, the replay starts, the screenshot, in that order; `left_out.txt` names them) and, if it is still over, stays local. 3 tries a run with waits of 2 s and 8 s (after a timeout, no answer, 408, 429 or 5xx); 60 s a try; a 4xx is final. A report whose runs failed 3 launches in a row is given up on. The result of each is in `<zip>.upload.json` beside it.
- **Why the next start, not the crash.** After a crash the process is not trustworthy: it writes the zip (or, without consent, plain files) and says where; the upload is done by a healthy process.
- **Redaction.** Every text in a report goes through `Redactor.RedactReport`: home folder and user name become `~`, the store's account name too, where `user://` is on disk becomes `user://`, and every other folder path becomes `<path>/` and the file name (`Foo.cs:line 12` stays). `res://` and `user://` stay. Test RL-6 holds it over a whole report.
- **The one network file** is `Game/Diagnostics/HttpCrashTransport.cs`; test TR-8 holds that no other file in the game, the sim or the content references the network. Tests use a fake transport and never touch a real address.
