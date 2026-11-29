# Localisation: the string audit, the freeze, a pseudo-locale, chronicle grammar, and translations

Status: design, before any Phase 8 code, on top of f2530c3.
Plan refs: §2.7 (strings through `tr()` from Phase 0; generated chronicle text uses localisable templates), §3.6 (flavour lines from localisable templates), §5 Phase 8 (localisation, including generated chronicle text).
Carried in: about 95 `wm_` strings against a budget of 40 (phase-4); the human read of the English strings (Phases 4 and 5, waiting on the user). Decision D6 (languages at 1.0).

## 1. Goals
1. Every player-facing string is a key, and the game runs end to end in a pseudo-locale with nothing English left.
2. Generated text (chronicle, flavour, rumours, epilogues) can agree in gender and number, and choose word forms, in any language.
3. If D6 names languages, they ship complete at 1.0; if not, adding one later is a file and a font.

## 2. What exists and what is new
| Today (f2530c3) | Phase 8 |
|---|---|
| `Game/localization/en.csv` (about 7,600 rows, RFC 4180, checked by `SelfTest.CsvChecks`) | **extended:** a `context` column for translators; `xx.csv` (pseudo); one CSV a shipped language |
| chronicle, flavour and rumour templates with `{tokens}` | **extended:** token forms and select forms (3.3) |
| one bundled OFL pixel font (Latin) | **extended:** fallbacks per script as D6 needs |

## 3. Rules

### 3.1 The audit and freeze (LC-1)
- **The audit:** a scan of the Game and content for text that reaches the screen without a key (literals in `Label.Text`, `string.Format` of English, enum names). Each is fixed or listed as allowed (debug only).
- **Budgets:** each screen's string family keeps its budget; the watch family (`wm_`) is cut from about 95 to 40 or its budget is raised with a reason.
- **The freeze** (about month 8.3): after it, a new or changed English row needs a reason in the commit and goes into the next batch.
- **The human read** of the English rows happens before the freeze (waiting on the user).
- **Context:** every row gets a short note for translators (where it shows, what its tokens are, its length limit in pixels at 1x).

### 3.2 The pseudo-locale
- `xx` is generated from English: accented letters, brackets at both ends, and **35% longer** text.
- CI runs the `--autoplay` screenshot pass in `xx` at 960x540 and 1280x800. A string that is clipped or still plain English fails.

### 3.3 Grammar in templates (LC-2)
- **Token forms:** `{person}` takes forms the language defines, for example `{person.gen}` (the possessive). Each language file defines its forms for names from the generated name tables (a suffix rule by ending, plus exceptions).
- **Select forms:** `{person.gender|m:...|f:...}` and `{count.plural|one:...|few:...|many:...|other:...}` with the CLDR plural categories for each language.
- **Authoring rule for English** (so translators can follow): put names in positions that need no inflection where possible; never build a sentence from two half-sentence keys.
- Templates are checked: every token resolves, every select has an `other`, every language's plural set matches CLDR's.

### 3.4 Fonts
- The bundled pixel font covers Latin, Latin Extended-A and the punctuation the pseudo-locale uses.
- A language in another script (for example Simplified Chinese) needs an OFL pixel font with that coverage at 12 and 16 px, shipped with its licence. The check lists every code point of a CSV that its font lacks.

### 3.5 Translations (LC-3, only if D6 names any)
- **Batches:** batch 1 at about month 5 (every row then), batch 2 at the freeze (the rows changed since), back by about month 9.5.
- A shipped language must be complete: a missing key falls back to English, is counted in the load report, and fails the language's CI check.
- Size: about 90,000 English words now (rows, the Codex, dialogue, templates), about 100,000 at the freeze.

### 3.6 Integer math notes
- Plural categories use integer rules only (CLDR's operands on whole numbers; game amounts are integers).
- Numbers and money are formatted by language rules (digit grouping, the decimal mark) in the Game.

## 4. Saves
None. Chronicle entries store a type and parameters, never text (as today), so a save reads in any language.

## 5. Golden tests
| Id | Name | Asserts |
|---|---|---|
| LC-1 | No literals | the audit finds no unkeyed player-facing string outside the allowed list |
| LC-2 | Budgets | every string family within its budget, or a logged reason |
| LC-3 | Pseudo-locale | the screenshot pass in `xx` has no clipped and no English string at 960x540 and 1280x800 |
| LC-4 | Context | every row has a translator note and a pixel limit |
| LC-5 | Tokens | every template token resolves for 1,000 generated chronicle entries in each language |
| LC-6 | Selects | gender and plural selects choose the right branch for each CLDR category of a test language |
| LC-7 | Name forms | a test language's possessive rule gives the expected form for 200 generated names |
| LC-8 | Complete | each shipped language has every key; fallbacks counted as 0 |
| LC-9 | Font coverage | every code point in each shipped CSV is in its font |
| LC-10 | Same save, any language | one save's chronicle, epilogue and Codex read in each shipped language with no missing key |

## 6. Parts and gates
| Part | Scope | Gate | Months |
|---|---|---|---|
| P8-LC-1 the audit and freeze | the audit, budgets, context notes, the pseudo-locale in CI, the freeze | LC-1 to LC-4 | 0.6 |
| P8-LC-2 chronicle grammar | token forms, selects, name forms, the template check | LC-5 to LC-7 | 0.6 |
| P8-LC-3 translations | the batches, fonts, completeness (only if D6 names languages) | LC-8 to LC-10 | 0.3 |

LC-2 comes early (step 1) so the epilogue's and the new content's templates are written with its forms.

## 7. Built (P8-LC-1): the audit, the pseudo-locale, the freeze

**What is there.** `Ravensguard.Sim/Core/StringAudit.cs` (families, tokens, the freeze hash), `PseudoLocale.Expand` (`Core/EpilogueExport.cs`), the game's `PseudoTranslation` (`-- --locale xx`) and `Sim.Tests/Localisation/StringAuditTests.cs` (LC-1 to LC-4 and the freeze). The tables are in `src/Ravensguard.Game/localization/audit/` (a `.gdignore` keeps the engine from importing them as translations): `families.csv`, `freeze.csv` and `freeze_log.csv`.

**The audit (LC-1).** Four rules, each a test: (1) every key the code or the content names has a row (a literal in `L.T`/`L.F`/`HeroText.Of`, any literal that begins like a family's keys, and the key fields of the content); (2) every row is named by the code or the content, literally or by a literal beginning that the code completes at run time, and the rest of the key is a word the sources know (an enum member, an id, a kind), or it is generated from content ids (the flavour rows, the Codex pages) or is on a short list with its reason; (3) no English word is written in Game code where the player reads it (a literal given to a control's text, a toast, a title or a list, and a capitalised word returned from a switch arm), outside developer tools (the debug-build blueprint editor, the dev console, spikes, demos); (4) placeholders match their callers (`L.F` with fewer arguments than the row has placeholders throws at run time; `L.T` of a row with `{0}` shows it raw). The table itself: two fields a row, no duplicate or case-only duplicate keys, every key before the first `fl_` line, no empty row, balanced braces, no row that mixes `{0}` and `{name}`. Money words stay with `MoneyTextTests`.

**The numbers at the first audit** (9,121 rows in f630b63): 4 keys with no row (the chronicle note `ch_note_am_retreat` that two army writers name; and `CONTEXT_TRADE`, `CONTEXT_FACTION` and `CONTEXT_VEHICLEDESIGNER`, which the pseudo-locale pass found shown raw on the settings' controls tab: the code builds them from the input contexts, so the pass over the enum is now a test); 2 rows that differed from others only in case (the Ledger's `lg_title` and `lg_search` against the Legends' `LG_` rows; renamed `lg_ledger_*`); the load-report dialog's ten sentences, written in English by the sim (`LoadReport.ToText` now takes the game's table, with the English kept as the fallback for tests and the command line; a refusal's cause is still the save layer's English); 79 unused rows removed (66 left by earlier screens, among them the onboarding debt line, the fire-fighting verbs, the unused dialogue prompts and the old holdings panel lines, and 13 `ch_t_` headings of unrest types that write `ch_ur_` rows); 9 rows were not about the watch and moved out of `wm_` (the practice yard and the tournament, now `YARD_`); the mouse button and modifier words of a key binding (`Ctrl`, `Mouse Left`, `Wheel Up`) were English in code and are now `KEY_` rows; three key hints written as `[Enter]`, `[Esc]` and `[Ctrl+S]` in two dialogue buttons now come from the binding. Net 9,066 rows in 150 families (9,121 at the start, minus 79 unused, plus 24 new; 11 more renamed in place).

**Budgets (LC-2).** A family is the key prefix up to its first underscore (`families.csv` may add longer ones, and the longest wins). Its budget is the number of rows it holds at the freeze, with at most 3 (or 3%) of slack, so rows cannot creep in; a new row in a full family needs the budget raised in the same commit, with a reason in the `reason` column. The watch family `wm_` was 94 rows against a budget of 40: it is 85 now and **keeps a logged reason** instead of a cut (every row is live; merging the why-lines or the stance texts would build sentences from half-sentence keys, which 3.3 forbids). `LC2_TheWatchFamilyIsCutToFortyOrKeepsALoggedReason` holds the reason.

**Context (LC-4).** A row's translator note is built, not written 9,000 times: its family's `where` (the screen or system that shows it), the tokens of its own text (`{0} {1}`, `{place} {days.plural}`), and its limit. The limit comes from the family's `kind`: `button` 220 px, `label` 440, `title` 640, `line` 800 (one line, at 1x and the 16 px text step), `wrap` and `template` 560 (the column the text wraps in; no word may be wider). The check estimates 8 px a character from the bundled font; the real measure is the pseudo-locale pass. The kinds were set at the audit from each family's longest row and from where the code puts it; a row longer than its kind allows fails `LC4_*`, and the fix is a shorter row or a wider kind with a reason.

**The pseudo-locale (LC-3).** `xx` is not a file. It is built at start from `en.csv` (`-- --locale xx`; a development and CI tool, so a release export, which has no `.csv`, does not offer it): each letter becomes an accented one from Latin-1 and Latin Extended-A (every glyph is in the bundled font: a test reads the font's table), guillemets go at both ends (square brackets would be read as BBCode), 35% more characters are added as tildes before the closing guillemet, and placeholders, selects, escapes and BBCode tags stay as they are, so every numbered row still fills. Tests: all 9,064 non-empty rows expand, keep their placeholders, leave no ASCII letter and are 35% longer. **The game pass:** `-- --smoke --locale xx` runs the whole smoke in the pseudo-locale at 960 x 540 with the normal text size (the largest-text pass of AX-3 stays with English), checks that the menu, the settings tabs and the controls overlay have no ASCII word left, and that every screen the smoke opens fits the window. **Known overflow at the freeze** (a header or a button row built as one line, listed in `Phase3Smoke.PseudoKnownOverflow`; the pass fails on a new one and on a listed one that now fits): the Autopilot panel, the controls overlay, the Heist screen, the Bondage screen's bond page and the camp panel. The Ledger, the Crafting screen's tab and filter rows, the vehicle part grid, the Ledger's tab rows and the Bondage and heist titles were fixed by wrapping their rows (`HFlowContainer`) and their labels.

**The freeze.** Frozen at the commit that carries `freeze.csv`: 9,066 rows in 150 families, one hash per family. The English rows were **not** rewritten for tone: the human read of the English is still with the user, and when it happens its edits are one logged batch. **The rule for any change after the freeze** (UX-1, the close-out, any part; nothing is blocked, a change only has to say why):
1. A new, changed or deleted row moves its family's hash. `Freeze_EveryChangedFamilyHasALoggedReason` fails until `freeze_log.csv` has a line `family,new hash,reason,part` for it; the failure prints the lines to add (the hash is the FNV-1a 64 of the family's rows in key order). A reason is at least eight characters and says what changed and why.
2. The commit message has a `Strings:` line naming the keys and the same reason.
3. A new key goes before the first `fl_` line; a full family's budget is raised in `families.csv`, with the reason in its `reason` column; a new prefix is a new `families.csv` row (and a freeze line).
4. The log is the batch list: the rows changed since the freeze are the second translation batch (3.5). Rows in the log are not re-frozen; the last logged hash of a family is the one it must have.
5. A key the code builds at run time needs its producer to stay in the code (the unused-row rule reads it); a row nobody names is deleted, not kept.

**Cut or deferred, with reasons.** (a) Legacy chronicle writers: 156 of the 471 chronicle types were `legacy` (their writers pass an English sentence; only the heading was a row). **P8-CL-3 did the template work for 152 of them:** each is drawn from a `chl_<type>` row by the game's `ChronicleLegacyText` from the entry's subjects, data and the numbers of its stored sentence, and the sim's records are untouched (no golden hash moved); the 4 autopilot types `autopilot_arrived`, `autopilot_attacked`, `autopilot_bigchoice` and `autopilot_injured` are still on the fallback list of `ChronicleLegacyTextTests` (only a sentence the autopilot composed holds their content; the list may only shrink). **Not done:** the legacy English notes of causes (`Cause.Note`) in the Why pane, the Legends viewer's and the world-creation log's titles, and the words a sentence holds that no field carries (a title, a culture, a number written out). (b) Content names (an item, a place, a creature) are data owned by the content file; keying them is P8-LC-3's if D6 names a language. (c) The dev console, spikes, demos, the sim inspector and the debug-build blueprint editor's status lines write English by design (debug builds only). (d) The screenshot pass at 1280 x 800 (LC-3) is not run: the smoke's own window is 960 x 540, the tighter of the two. (e) A `context` column inside `en.csv` and an `xx.csv` file: the notes are derived from the families table, and the pseudo table is built, so neither can fall behind the English; the engine's CSV importer would have read a third column as a language.

