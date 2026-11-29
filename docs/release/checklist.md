# Release checklist: from the "coming soon" page to 1.0

Spec: `docs/specs/phase8/16-release.md` (section 3.4, gate RL-10). Rule: **no item is ticked without its date** (`- [x] R1.1 text (2027-03-04)`); before the 1.0 tag every item is ticked or carries a struck-through reason from the user. A test (`ReleaseChecklistTests`) reads this file.

How dates are given: "T" is the day of the 1.0 tag. The user fixes the calendar; this file has only offsets (section 12). All offsets are proposals.

Related documents: builds, CI, crash reports and the platform layer are in `docs/release/builds.md` (written by P8-RL-1); the page text is `docs/release/store-page.md`; the requirements are `docs/release/requirements.md`; art and trailer are `docs/release/assets.md`; the licence list is `THIRD_PARTY.md`.

## 1. Gate map (RL-1 to RL-10)

| Gate | What | Where it is done | Owner |
|---|---|---|---|
| RL-1 | Builds: CI exports both targets from a tag; `--smoke` and `--selftest` | `docs/release/builds.md` | P8-RL-1 |
| RL-2 | No dev code in a release build | `docs/release/builds.md` | P8-RL-1 |
| RL-3 | No platform: the game runs on `NoPlatform` | `docs/release/builds.md` | P8-RL-1 |
| RL-4 | Achievements unlock from a scripted chronicle event only | section 8 below; `docs/release/builds.md` | P8-RL-1 |
| RL-5 | Crash consent: "no" sends nothing | section 9 below; `docs/release/builds.md` | P8-RL-1 |
| RL-6 | Redaction: no user name, no path outside `user://` | section 9 below; `docs/release/builds.md` | P8-RL-1 |
| RL-7 | Licences: every bundled file has a row in `THIRD_PARTY.md` | section 6; test `ReleaseChecklistTests` | P8-RL-2 |
| RL-8 | Requirements match `docs/perf/reference-pc.md` | section 4; `docs/release/requirements.md` | P8-RL-2 |
| RL-9 | Save promise: a release-candidate save loads in the 1.0 build, byte-identical on re-save | section 7 | P8-RL-2 |
| RL-10 | This file: every item ticked with its date before the tag | the whole file | P8-RL-2 |

## 2. Page prerequisites (D7: "coming soon", about T minus 6 months)
- [ ] R2.1 Style sheet v2 approved by the user (PP-1), or the commission fallback chosen
- [ ] R2.2 The name and logo chosen (`docs/release/assets.md`, A13)
- [ ] R2.3 Capsule art A1 to A9 made (needed about T minus 8 months)
- [ ] R2.4 Screenshots S1 to S12 captured with `--autoplay`, 8 to 10 chosen
- [ ] R2.5 Trailer cut and approved (`docs/release/assets.md`, section 3)
- [ ] R2.6 Store text read against the Built notes: `docs/release/store-page.md`
- [ ] R2.7 Content descriptors entered; age-rating questionnaire done once the content is final
- [ ] R2.8 Tags entered (20) and re-checked against the live list
- [ ] R2.9 A Steamworks partner account, the app fee paid, tax and bank details done (the user)
- [ ] R2.10 Page submitted for Valve's review; "coming soon" published (offsets in section 12)
- [ ] R2.11 No playable build, demo, festival build or playtest app on the page (locked)

## 3. Builds and testers
- [ ] R3.1 CI exports Windows and Linux from a tag (RL-1)
- [ ] R3.2 A release build has no `DevConsole`, debug verbs or `SourceReason.DevOnly` path (RL-2)
- [ ] R3.3 The game runs with Steam absent (RL-3)
- [ ] R3.4 Depot under 2 GB; audio and art binaries in Git LFS
- [ ] R3.5 Tester round 1 done and its notes read
- [ ] R3.6 Tester round 2 done and its notes read
- [ ] R3.7 Tester round 3 (P8-G1) done; the "why" question asked
- [ ] R3.8 The fun check (plan section 6) passed
- [ ] R3.9 The release candidate uploaded to a Steam private branch, played once on Windows and once on Linux

## 4. Requirements (RL-8)
- [ ] R4.1 PF-1 has run on the user's machine and `docs/perf/reference-pc.md` exists
- [ ] R4.2 Every row in `docs/release/requirements.md` is marked `measured` with a date
- [ ] R4.3 The store form's requirements copy those rows

## 5. The close-out gate and the string freeze
- [ ] R5.1 The code and bug check (plan section 6) passed, written in `docs/reviews/phase-8.md`
- [ ] R5.2 OV-1 to OV-9 green (`docs/specs/phase8/00-phase8-overview.md`, section 5)
- [ ] R5.3 The nightlies green: the war soak (ten worlds), the war-load soak, the 100-year soak, the OV-2 life
- [ ] R5.4 The adversarial UI and UX review (P8-UX-1) done and its findings closed
- [ ] R5.5 Every string read by the user: the one batch of English edits is made and logged in `freeze_log.csv` (rules in `docs/specs/phase8/12-localisation.md`, section 7)
- [ ] R5.6 String freeze: no change to a frozen family without a logged reason after R5.5; `StringAuditTests` green
- [ ] R5.7 Every ratchet (D11) listed in `docs/reviews/phase-8.md` with its gap, none hidden
- [ ] R5.8 The "coming soon" text and tags re-read against the final build; no claim without a Built note

## 6. Licences (RL-7)
- [ ] R6.1 `THIRD_PARTY.md` has a row for every font, library, audio file and art file bundled
- [ ] R6.2 Audio: every file has its row in `src/Ravensguard.Game/assets/audio/THIRD_PARTY_AUDIO.md` (AU-8); licences only CC0, royalty-free or commissioned
- [ ] R6.3 The OFL text ships beside the font (`src/Ravensguard.Game/assets/fonts/OFL.txt`)
- [ ] R6.4 Godot and .NET and the Steamworks binding named, with their licences and the binding's licence allowing shipping
- [ ] R6.5 The list is reachable in the game (credits or the about screen) and in the depot

## 7. Saves and migration (RL-9)
- [ ] R7.1 The save header's `gameVersion` reads `1.0.0` in the tagged build
- [ ] R7.2 A save from the release candidate loads in the 1.0 build and re-saves byte-identical
- [ ] R7.3 Saves from every earlier development format that testers hold load through `SaveMigrator` or give a readable report
- [ ] R7.4 A save with a missing mod loads with the readable report (OV-8)
- [ ] R7.5 The 10-year save is under 150 MB and the cross-continent save under 400 MB; save under 3 s, load under 10 s on the reference PC (PF-1)
- [ ] R7.6 The promise written down: a 1.0 save loads in every 1.x; the first 1.x change that touches the save format ships a migration and a test before it ships at all

## 8. Achievements and cloud (D10)
- [ ] R8.1 About 30 achievements defined, each from the chronicle and the `ending` section only (RL-4)
- [ ] R8.2 Each achievement's name, text and icon made and read; icons drawn in the game's style
- [ ] R8.3 Achievements created in Steamworks and published with the build
- [ ] R8.4 Ironman marks them and nothing more
- [ ] R8.5 Steam Cloud on for settings only; saves are excluded; the cloud quota set small (settings are kilobytes)
- [ ] R8.6 Tested: a second machine gets the same settings; Steam off gives `NoPlatform` and no error

## 9. Crash reports (D9: always send, asked once)
- [ ] R9.1 On the first crash the game asks once: "Send crash reports automatically?" with what a report holds; the answer is stored; the default with no answer is no
- [ ] R9.2 The setting can be turned off in settings at any time; "no" sends nothing (RL-5)
- [ ] R9.3 Redaction: no player or account name, no path outside `user://` (RL-6)
- [ ] R9.4 Every report carries the version, the commit, the OS and the mod manifest; the save in it is the last autosave only
- [ ] R9.5 The endpoint is the user's, over HTTPS, with a size limit and a retention period; the privacy text on the store page and in the game says what is sent
- [ ] R9.6 The privacy policy URL is on the store page if Valve's form asks for one

## 10. Steamworks and the store review lead times
Lead times are Valve's published figures as known on 29 Nov 2026 (about 3 to 5 working days for each review; a "coming soon" page must be public for at least two weeks before the release date; the release date is set after the build is approved). **Re-read Valve's current documentation when each step starts.** Plan with margins of twice these.
- [ ] R10.1 The store page review passed (assume 1 week)
- [ ] R10.2 The "coming soon" page public at least 2 weeks before any release date is shown (assume 4 weeks)
- [ ] R10.3 The build review passed (assume 1 week); resubmitted after any fix
- [ ] R10.4 The release date set in Steamworks only after R10.3
- [ ] R10.5 Depots and launch options set: Windows and Linux; the Linux launch tested through the Steam client
- [ ] R10.6 Steam store-page review of the achievement and cloud settings done
- [ ] R10.7 The private branch with the release candidate is promoted to the default branch (make it public) on launch day only after R3.9

## 11. The 1.0 tag
- [ ] R11.1 Every item above ticked with a date (RL-10)
- [ ] R11.2 The release candidate equals the tagged build (the same commit, the same content hash)
- [ ] R11.3 The tag `1.0.0` created; CI builds from it
- [ ] R11.4 Patch notes and the known-issues list written
- [ ] R11.5 The store page "coming soon" flips to the release page

## 12. The calendar (the user fixes the dates)

| Event | Proposed offset from the 1.0 tag (T) | Date |
|---|---|---|
| Capsule art needed | T minus 8 months (about month 4 of Phase 8) | to be fixed |
| Page submitted for review | T minus 6.5 months | to be fixed |
| "Coming soon" public (D7) | T minus 6 months (about month 5 of Phase 8) | to be fixed |
| Trailer final | T minus 3 months, updated with the final art | to be fixed |
| Tester round 3 | T minus 2 months | to be fixed |
| Release candidate, private branch | T minus 3 weeks | to be fixed |
| Build review | T minus 2 weeks | to be fixed |
| Launch date set (needs a page public 2 weeks or more) | T minus 2 weeks | to be fixed |
| 1.0 tag and launch | T | to be fixed |

Phase 8 ends about month 10.9 (overview, step 5), so the page goes up at about month 5.

## 13. After 1.0 (free updates; none is promised on the store page)
- Controller and Steam Deck support (D5: moved to after 1.0): the pad rows of the Controls tab, `docs/specs/phase8/13-controller-and-steam-deck.md`, the Deck profile, the Deck verification
- C# script mods (data mods ship at 1.0; scripts after)
- Languages other than English (D6), as free updates: the pseudo-locale and the template grammar are built
- Anything cut by the overrun rule (D12)
- The blueprint editor for players, if P8-MD-2 is cut
- The remaining D11 ratchets, tightened one at a time
