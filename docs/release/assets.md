# Store assets: sizes, shot list, trailer storyboard

The art waits on the user's approval of art style sheet v2 (PP-1, due by month 8; the plan's section 7 fallback is to commission the characters). Capsule art is needed by about month 4 of the page's run-up (D7). This file is the brief, so art drops in when it exists. Nothing here is drawn yet.

Sizes are Valve's published requirements as known on 29 Nov 2026. **Re-check them in Steamworks the day the assets are made;** they have changed before. Keep source files layered and at double size where the file allows.

## 1. Asset list

| Id | Asset | Size (px) | Format | Needs | Status |
|---|---|---|---|---|---|
| A1 | Header capsule | 920 x 430 | PNG or JPG | logo, one scene | needs art |
| A2 | Small capsule | 462 x 174 | PNG or JPG | logo legible at this size | needs art |
| A3 | Main (large) capsule | 1232 x 706 | PNG or JPG | logo, scene | needs art |
| A4 | Vertical capsule | 748 x 896 | PNG or JPG | logo, scene | needs art |
| A5 | Library capsule | 600 x 900 | PNG or JPG | logo, scene | needs art |
| A6 | Library hero | 3840 x 1240 | PNG or JPG | no text; the logo sits in A7 | needs art |
| A7 | Library logo | up to 1280 x 720, transparent | PNG | the title lettering | needs art |
| A8 | Page background | 1438 x 810 (optional) | PNG or JPG | quiet, dark edges | optional |
| A9 | Community and client icons | 184 x 184 (JPG), 32 x 32 (ICO) | JPG, ICO | a mark that reads small | needs art |
| A10 | Screenshots | 1920 x 1080, 5 or more (Steam allows more; use 8 to 10) | PNG | see section 2 | capture after art |
| A11 | Trailer | 1920 x 1080, 30 or 60 fps, H.264 MP4, under 2 minutes | MP4 | section 3 | after art and audio |
| A12 | Short and long text | in `store-page.md` | text | | drafted |
| A13 | Game name and logo lettering | the title "Falling Leaves: Ravensguard" or the short title the user picks | vector | the user's choice of the name on the page | decision |

Rules: capsule art is a drawing in the game's style, made through the art pipeline (palette of about 48 colours, the validator), not a screenshot with a logo pasted on; the logo must be readable on A2. No art on the page may show a feature that is not in the game. If any piece is made with generative tools, it is disclosed on the Steam form and in `THIRD_PARTY.md` (the user decides whether that is allowed).

## 2. Shot list (capture with `--autoplay`, English, 1920 x 1080, final art on)

Each shot is a scripted `--autoplay` scene so it can be taken again after an art change. Show the game, not a mock-up. Avoid text clipping; no developer overlays; no debug verbs.

| # | Shot | What it shows | Selling point |
|---|---|---|---|
| S1 | A village street at dusk | people at work, torch light, smoke | a living place |
| S2 | The hero in a duel with the wound view open | the body and the blow | anatomy combat |
| S3 | A field battle at street zoom with the tactical overlay | hundreds of soldiers, banners | armies |
| S4 | A siege: ladders at the curtain, the hero on the walk | the breach | sieges |
| S5 | Build mode on a half-built hall or harbour | pieces and the plan | building |
| S6 | The market with prices and a trader's ledger | the closed economy | economy |
| S7 | The chronicle or legends view with a long history | generated history | a world with a past |
| S8 | The world map of the continent | generated continent | scale |
| S9 | A family hearth: spouse and children | family and succession | family |
| S10 | A harvest field with seasons turning, or a river ship | seasons, ships | the land |
| S11 | The ambition screen | a life's aim | ambitions |
| S12 | The epilogue page | the ending written from the chronicle | an ending |

Pick 8 to 10 after the art is in. Put S2 or S3 early: the first screenshots show on the store's carousel. If a fight shot shows gore, keep it to what the mature description says.

## 3. Trailer storyboard (about 90 seconds, no voice-over)

Captured from `--autoplay` scenes, cut to the game's own sparse sound (D4: ambient and quiet, music only at key moments, library-licensed). Plain titles in the game's lettering, no claims the game does not meet. No text about other games.

| Time | Picture | Sound | Title card (if any) |
|---|---|---|---|
| 0:00 to 0:08 | fog over a coast, a ship; the map unrolls and the chronicle writes a line | wind, gulls | "A world made, not scripted" |
| 0:08 to 0:20 | village morning: farmers, a mill, a smith; coins pass | bells, hammer, voices | "Every loaf has a baker" |
| 0:20 to 0:32 | the hero builds a house, then a harbour piece by piece | timber, tools | "Build what you need" |
| 0:32 to 0:46 | a duel: the wound view, a parry, a riposte in slow motion | steel, breath; a single music note | "Fight with a body" |
| 0:46 to 1:02 | a host on the road, a field battle, then a siege breach | drums, shouts, horns | "Raise an army. Hold a wall." |
| 1:02 to 1:14 | a wedding; a child; an old hero; an heir takes the keys | fire, a quiet strain | "Your name goes on" |
| 1:14 to 1:24 | the chronicle's long history scrolls; the epilogue page | quiet | "Live a life. See how it ends." |
| 1:24 to 1:30 | the logo, "Coming soon", Windows and Linux marks | one note | the title |

Rules: every scene is a scripted `--autoplay` capture; each caption is checked against the Built notes (`store-page.md`); the trailer ends on the logo and "Coming soon", with no date until the launch date is set; mature content in the trailer matches the descriptors (a cut of a wound, not a lingering one). A 15 second cut (S2, S3, S4, logo) for the store's autoplay is made at the same time.

## 4. What the user must give
1. Approve art style sheet v2 (PP-1), or choose the commission fallback.
2. Pick the name on the page (A13) and approve the logo.
3. Say whether any generative tools may be used for capsule or trailer art.
4. Approve the trailer's cut and the screenshots.
