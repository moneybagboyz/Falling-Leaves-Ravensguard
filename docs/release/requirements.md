# System requirements for the store page (RL-8)

The store's requirements must match `docs/perf/reference-pc.md` (written by P8-PF-1's run on the user's machine; it does not exist yet). Until it does, every number below is **not measured** and the store page must not go final. When PF-1 has run, change each Status to `measured` and give the date and the build in the Source column.

The reference PC is plan section 2.11: 6-core CPU, RTX 3060-class GPU, 16 GB RAM, 1080p, 60 fps.

| Row | Recommended | Minimum | Status | Source |
|---|---|---|---|---|
| OS | Windows 10 or 11 64-bit; a current 64-bit Linux | same | not measured | Godot 4.7.2 .NET export targets (spec 16 section 3.1); test on both |
| CPU | 6 cores, a 2021-class desktop part | 4 cores | recommended: plan 2.11, not measured; minimum: derived | tick budgets: 8 ms live tick at 20 Hz, 150 ms hour, 500 ms season |
| Memory | 16 GB | 8 GB | recommended: plan 2.11; minimum derived from the "10-year save in at most 6 GB" budget | PF-1 to measure |
| Graphics | RTX 3060-class, 1080p, 60 fps | integrated or older discrete GPU, 1080p, 30 fps in a 300-person bubble | recommended: plan 2.11; minimum: not measured | the spec's rule: "minimum is what holds 30 fps in a 300-person bubble" |
| Storage | 4 GB for the game | same | not measured | depot target under 2 GB (spec 16 section 3.1); saves up to 400 MB each (150 MB after 10 years near home); leave room for several |
| Input | keyboard and mouse | same | decided (D5) | no controller at 1.0 |
| Network | none to play; crash reports only if the player chose "always send" (D9) | same | decided | |
| Notes | an SSD is advised: a new world takes up to 60 s to generate; save under 3 s, load under 10 s (plan 2.11) | | not measured | PF-1 |

## How the minimum is found (for PF-1's helper and the user)
1. Run the PF-1 script on the reference PC: every section 2.11 row, a 300-person bubble and the 2,000-soldier battle.
2. Run the same on one weaker machine (the user's older laptop or a 4-core test box) with the default battle size; the minimum is the weakest machine on which the 300-person bubble holds 30 fps, the tick holds 25 ms and the season holds 500 ms.
3. If the 2,000-soldier battle misses on the reference PC, the default battle size drops (OV-1's rule) and the store text's army wording is softened; see `store-page.md`.
4. Copy the measured rows here and into the store form on the same day; RL-8's check is that these rows and the reference file agree.

## Linux
The Linux row says "64-bit Linux with Vulkan-capable drivers" once a build has been booted on a named distribution; name it here when it has (the CI smoke is headless and proves boot, not drivers).
