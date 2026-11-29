# Release: builds, the platform layer, crash reports, the Steam page, and 1.0

Status: design, before any Phase 8 code, on top of f2530c3.
Plan refs: locked decisions (Godot 4.7.x .NET; PC first, Windows and Linux; no web build; no public builds until 1.0), §2.11 (local logs; the crash zip with the log, the last autosave, the content and mod manifest and system info; the F8 report; nothing sent without consent; licences: OFL fonts, a third-party list, audio CC0, royalty-free or commissioned), §5 (Steam page; 1.0).
Decisions: D7 (when the Steam page goes up), D9 (crash reports), D10 (Steam features).

## 1. Goals
1. Reproducible Windows and Linux builds from CI, smoke-booted, with the content cache built in.
2. A platform layer so the game runs the same with or without Steam.
3. Crash reports that help and never send without consent.
4. A Steam page and a release checklist that ends in 1.0.

## 2. What exists and what is new
| Today (f2530c3) | Phase 8 |
|---|---|
| `Game/Diagnostics/GameDiagnostics.cs`, `BugReportScreen.cs` (the crash zip, F8), `--smoke`, `--selftest` | **extended:** the upload by D9; the version in every report |
| Godot export presets (development) | **new:** release presets; CI export jobs; `Game/Platform/IPlatform.cs` with `SteamPlatform` and `NoPlatform` |
| licence files for the font | **new:** `THIRD_PARTY.md` (code, fonts, audio, any art) |

## 3. Rules

### 3.1 Builds (RL-1)
- **Targets:** Windows x86_64 and Linux x86_64, from the Godot 4.7.2 .NET export templates. The Deck runs the Linux build.
- **CI builds** from a tag: the content cache prebuilt, the version stamped (`1.0.0` and the commit), debug tooling (`DevConsole`, debug verbs) compiled out.
- **Smoke:** each export boots `--smoke` and `--selftest` headless in CI (Windows and Linux).
- **Size:** the depot under 2 GB; audio and art binaries from Git LFS.

### 3.2 The platform layer (RL-1)
- `IPlatform`: user name, achievements, cloud for settings, the overlay's state, and the Deck's suspend signal. `NoPlatform` does nothing.
- `SteamPlatform` wraps a maintained .NET Steamworks binding with a licence that allows shipping. If Steam is not running, the game runs on `NoPlatform`.
- **Achievements** (D10 (a), decided 29 Nov 2026): 30, content (`achievement`), read from the chronicle, the hero's ambition record, the `ending` section and the lairs (ambition steps, endings, slain legends, a siege held, battles won, wealth). Ironman shows a mark on them, nothing more. They are shown in the game with or without Steam.
- **Cloud:** settings only (D10). Saves stay local; they reach 400 MB.

### 3.3 Crash reports (RL-1)
- The crash handler (today) makes the zip. **D9 (c), decided 29 Nov 2026:** a setting "always send", asked once; nothing is sent until the player says yes, and the setting can be turned off in Settings. The zip is uploaded (HTTPS) to an endpoint the owner of the build sets, empty by default: with no address nothing is sent and the zip stays local. Section 7 has the limits.
- Every report carries the version, the commit, the OS, and the mod manifest. The save in the zip is the last autosave only.
- A report never includes the player's account name or paths outside `user://` (they are redacted, as Phase 3 does for logs).

### 3.4 The Steam page and release checklist (RL-2)
- **The page** (D7 recommends "coming soon" about six months before 1.0; a first version at about month 5 with that month's screenshots, made final here): the store's current capsule and library images, 5 or more 1920x1080 screenshots and a trailer captured from `--autoplay` scenes, the capsule art drawn through the art pipeline in the game's style, a short and a long description, the content descriptors (violence, slavery), and system requirements from PF-1 (recommended: the reference PC; minimum: what holds 30 fps in a 300-person bubble).
- **No playable build** before 1.0 (locked): no demo, no festival build, no playtest app.
- **The release checklist** (in `docs/release/checklist.md`): the code and bug check passed; OV-1 to OV-9 green; the nightlies green; the fun check and tester round 3; `THIRD_PARTY.md` complete; every string read; the save promise (a 1.0 save loads in every 1.x) tested; the store page's text and images final; the build uploaded to a private branch and played once on each OS and the Deck; then made public.

### 3.5 Integer math notes
None in the sim.

## 4. Saves
The save header's `gameVersion` becomes the release version (`1.0.0`). No other change.

## 5. Golden tests
| Id | Name | Asserts |
|---|---|---|
| RL-1 | Builds | CI exports both targets from a tag; each boots `--smoke` and `--selftest` |
| RL-2 | No dev code | a release build has no `DevConsole`, no debug verbs and no `SourceReason.DevOnly` path |
| RL-3 | No platform | with Steam absent the game runs on `NoPlatform` to the title screen and through the smoke |
| RL-4 | Achievements | each achievement unlocks from a scripted chronicle event and only from it |
| RL-5 | Crash consent | a forced crash makes the zip and asks; "no" sends nothing (a test endpoint sees no request) |
| RL-6 | Redaction | a report contains no user name and no path outside `user://` |
| RL-7 | Licences | every bundled font, library, audio and art file has a row in `THIRD_PARTY.md` |
| RL-8 | Requirements | the store's requirements match `docs/perf/reference-pc.md` |
| RL-9 | Save promise | a save from the release candidate loads in the 1.0 build byte-identical on re-save |
| RL-10 | Checklist | the checklist file has every item ticked with its date before the 1.0 tag |

## 6. Parts and gates
| Part | Scope | Gate | Months |
|---|---|---|---|
| P8-RL-1 builds, platform and crash reports | exports, CI, `IPlatform`, Steam, achievements, cloud, crash upload, redaction | RL-1 to RL-6 | 0.7 |
| P8-RL-2 the Steam page and checklist | the page, its assets, requirements, the checklist, the save promise | RL-7 to RL-10 | 0.5 |

## 7. Built (P8-RL-1): builds, the platform layer, achievements, crash upload

How to use all of it is in `docs/release/builds.md`. This section is what was decided and built.

**Builds (RL-1).** `src/Ravensguard.Game/export_presets.cfg` (Windows Desktop, Linux; x86_64; the `.pck` beside the executable), `src/Ravensguard.Game/Ravensguard.Game.sln` (the export needs a solution with the Godot configurations), `tools/release/build.sh` and `stamp.py`, `.github/workflows/release.yml` (a `v*` tag or a hand run; a Linux job and a Windows job; artifacts kept 14 days, nothing published), the `VERSION` file, `build_info.json` (stamped, git-ignored, read by `BuildStamp`), `WorldTool content-cache` and the first-start seeding of `user://content_cache`. A real Linux export and a real Windows export were made here with the 4.7.2 .NET templates; the Linux one booted `--smoke` and `--selftest` clean. What a real export found and fixed: no solution file for the export; `DevContext.RegisterBuiltins` named `SimInspector` (now inside `#if DEBUG`); three loaders read `res://../../content/base` (now `StreetView.ContentDir()`, which also looks in `<exe>/content/base`); the self-test and the smoke read repository files and staged dev verbs a release export does not have (they read the copies the build ships, and skip the staged steps). The Windows export was made but not run (no Windows machine); the workflow smokes it on a Windows runner.

**No dev code (RL-2).** `UI/DevConsole.cs`, `Debug/SimInspector.cs` and the dev verbs (`DevContext.RegisterBuiltins`) are inside `#if DEBUG` and `App.cs` creates them only there; no code writes `SourceReason.DevOnly`. The staged `Debug*` hooks of the street view stay (they refuse unless `OS.IsDebugBuild()`, and nothing in a release build calls them but the smoke). Not done: compiling those hooks out too (they are woven into `StreetView`'s partial files; the refusal at the top of each is the guard).

**The platform layer (RL-3).** `Ravensguard.Sim/Platform`: `IPlatform` (name, availability, user name, overlay state, resume signal, achievements, cloud read and write, `Pump`), `NoPlatform`, `MemoryPlatform` (the tests' fake store), `PlatformChooser` (a backend that does not start is the null platform) and `AchievementSync`. `Game/Platform/SteamPlatform.cs` is a **real backend over Steamworks.NET 2024.8.0** (MIT; it could be fetched from the default NuGet feed and is in the Game project), started only when `ravensguard/steam_app_id` is set and Steam runs. It is compiled, not run: it needs a Steam client and an app id (the steps are in `docs/release/builds.md`). The Deck's suspend signal is the resume callback only (Steam tells a game it resumed; the API has no suspend callback). The store's account name is added to the redactor.

**Achievements (RL-4).** 30 rows in `content/base/achievements`, in five groups (ambition 10, ending 6, legend 6, war 4, fortune 4). A trigger is one of `ambition_steps`, `ambition_done`, `ambitions_done`, `great_done`, `ending`, `monster_slain`, `monsters_slain`, `chronicle` (a count of entries of a chronicle type: `siege_abandoned` for a siege held) or `condition` (the conditions of the ambitions' vocabulary, read against the hero's `AmbitionFacts`: wealth, battles won, a guild office, a fief). `AchievementWatch.Take` reads the world and writes nothing (the same shape as `ManualWatch`); `AchievementRules.Earned` is pure and returns ids in order; the game looks every ten real seconds at the barrier. Earned ones are kept in the profile (`user://profile/achievements.json`), **not in the save**: they are derived from the world, so the save stays v8 with no new key and no golden moved. A hidden one (endings, three slain legends) keeps its text until earned. The text is `ach_t_<id>` and `ach_d_<id>` (family `ach_`, 74 rows with the screen's). The list is a tab of the Settings screen, reachable from the title and in a run. A toast shows each unlock; the platform is told each unlock and, at start, everything already earned.

**Cloud (D10).** `SettingsCloud`: the portable settings (everything but `display/`) and a time stamp, as `settings.json`; the newer side wins at start; a save writes through. No save, no consent file and no report ever goes to the cloud.

**Crash reports (RL-5, RL-6).**
- *The choice.* `UploadChoice` Unasked, Always or Never, in `user://profile/crash_upload.json`. The question (`CrashUploadScreen`) comes at the title after a crash when an address is set and nothing was answered; it says plainly what the zip holds. Esc is No. The Privacy tab of Settings has the switch (greyed, with a note, when there is no address).
- *The address.* `ravensguard/crash_report_url` (build setting) or `crash_report_url.txt` (beside the game, or in `user://`; a file wins). Empty in the repository. `https` only; `http` only for the local machine.
- *What is sent.* The existing report zip, crash and hang kinds only (never F8 reports). The upload runs at the **next start**, not in the crash handler (a process that has just crashed is not trusted with the network).
- *The limits (left to this part).* 25 MB per upload; over it, the zip loses its heaviest optional files in the order full save, autosave, replay trace, replay starts, screenshot (`left_out.txt` names them), and one that is still over stays local. 3 tries a run, waits of 2 s and 8 s, 60 s a try; retry on no answer, 408, 429 and 5xx; a 4xx ends it. 3 launches of failures end a report. At most 3 reports a launch, the newest first, none older than 14 days. The result of each is `<zip>.upload.json`.
- *Redaction (RL-6).* `Redactor.RedactReport` over every text of a report, `report.json` included: home and user name to `~`, the store account name to `~`, the folder `user://` to its engine name, every other directory path to `<path>/` (the file name stays), `res://` kept. `ConsentText.Version` is 2 (the statement no longer says nothing is ever uploaded).
- *Tests.* A fake transport; no test touches a real address. TR-8 (no network reference) now names one allowed file, `HttpCrashTransport.cs`.

**Tests (all in `Release/ReleaseTests` unless named).** RL-1 the presets, the workflow, the scripts and the version are in place (and a real export was made by hand: see above); RL-2 the dev code is compiled out and nothing writes `DevOnly`; RL-3 no store means `NoPlatform`, and settings and achievements work (the game's self-test checks it too); RL-4 each of the 30 unlocks from a scripted fact and only from it, nothing is earned from empty facts, the read changes nothing, the book is sticky and a damaged file loads as empty; RL-5 a forced crash makes a zip, "unasked" and "no" send nothing (the fake endpoint sees no request), "yes" sends once, no address sends nothing, plus the limits, retries and kinds; RL-6 a whole report scanned for the user name, the account name and any path outside `user://`. The string audit passes with two new families (`ach_`, `cru_`) and their freeze lines.

**Not done.** Steam itself was not run (no client, no app id). The first crash of a player who has not agreed to report files leaves plain files, not a zip, so there is nothing to send until the next one (a yes also turns on report zips). The question is asked only after a crash, so a player who never crashes never sees it (the Settings switch is always there). The Windows export was not run. The player is not told the result of an upload (it is in the log).
