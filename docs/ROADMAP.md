# Roadmap: features for the 2026-11-15 release

<summary>
Revised 2026-10-30. The release is a complete, polished molecule sandbox on PICO and Quest,
due 2026-11-15. The sandbox and its hand interaction are the product; guided lessons (F10) are
a later version. This file lists what is being built for each feature, in priority order, and
when it is due. FEATURES owns the requirements, STATUS records what is actually done, and
BUILD_AND_TEST owns the T0-T14 gates every feature must pass on each target.
CHEMISTRY G1-G4 now define the generative chemistry dependency of the core sandbox. Catalog
entries identify/describe/validate structures; they do not enable their shapes or interactions.
</summary>

<priorities>
1. Interaction feel: building and taking apart molecules with hands must be fast, precise and satisfying.
2. Sandbox depth: reusable chemistry generates geometry for supported named and unnamed builds;
   extend local-environment coverage, with reference compounds used to verify it.
3. Presentation: Dr. Mole, art, audio and feedback make every action feel alive.
4. Reliability and access: nothing is lost, everyone can use it, both headsets ship.
</priorities>

<features>
"Have" summarizes STATUS; "Build" is the remaining work for the release.

<core_sandbox>
Due: feature complete 11-04; tuned from device runs through 11-14.
The new chemistry model is not implemented. G1/G2 are on the critical path; retain the date as
a target, flag its risk in STATUS, and do not claim the catalog-driven solver already satisfies it.

| Feature | Have | Build |
| --- | --- | --- |
| F03 Model construction | Join/detach feedback, multiple bonds, legacy ionic links, undo and redo, chemistry-specific join rejection reasons, expanded octets with electronegative partners, coordinate bonds (Lewis adducts, transition-metal complexes, metal carbonyls) with 5-7 domain and coordination shapes, rule-based names (ionic, binary molecular, complexes) with charge-balance suggestions, labels; any multi-atom model relaxes through the G2 solver (ideal VSEPR classes, sourced radii from content, double-bond planarity, small-ring angles; edited models only; joins snap to a free site); cradle ring close/remove; specified stereo (tap to fix/mirror/clear); controller-stick one-hand rotation; inspection scale: a view-only magnified copy (2-4x, capped at 25 cm radius) beside the user, opened from a Magnify button over a held model (11-07) | CHEMISTRY G1/G2: local-state validation, explicit charge/ionic migration, cached open sites, bounded general geometry and catalog-independent settling; G3: torsion/rings/stereo. Distinct whole-model rotation/inspection-scale and conformation controls; one-handed alternatives; presets through the same solver; device tuning (D04). Never overload two-hand detach with scaling. |
| F02 Periodic table | 118-element table with atomic numbers, group and period numbers, category colors and a color key that highlights one family; every element buildable under whole-table rules (S18, C06, C14, C16, C17); element panel with animated Bohr model and up to eight states; cards after a 3 s hover; search by name, symbol or atomic number (11-07) | Device check of the 118-tile frame cost (log line "[DrMole] Frames:") |
| F01 XR laboratory | Free-floating workspace, palm-menu bench toggle, PICO table detection with digital-bench fallback, Toolkit free placement; virtual lab room and Settings > Access > Surroundings MR/VR switch preserving the workspace; Load Lab restores the bench; Toolkit Tidy up (11-07) | Palm-menu switch (needs a bubble icon); VR comfort on device; recenter keeps layout |
| F15 Interaction access | Settings for workbench, menu hand, water tour, labels, volume; Access page: large text, reduced motion, seated posture, short reach, hints, work height; Room and view page: caption size (11-07) | Full controller path for every sandbox action; handedness, seated/standing, height/reach, text and caption size, reduced motion, non-color cues everywhere |

</core_sandbox>

<sandbox_tools>
Due: feature complete 11-09; content Verified by 11-12.

| Feature | Have | Build |
| --- | --- | --- |
| Chemistry coverage and reference catalog | 42 Verified compounds, 4 authored reactions; fixed legacy rules and sourced conformers | Inventory shipped local environments first; complete G3 coverage and held-out model validation. Catalog entries provide names, measured facts and reference geometry for FEATURES families (shape, isomer/chiral comparisons and authored reactions). Additions must not add compound-specific solver branches. Source entries and parameters separately (CONTRACTS). |
| F04 Matter Maker | Samples from recognized catalog models; samples for every catalog compound; not-in-catalog explanation with formula, name and same-formula compounds (11-07) | Device check |
| F05 Conditions chamber | Temperature with phase changes for water and 8 catalog liquids boiling inside the 10-110 °C dial; the field draws the sample's own molecule; water pressure 25-101.325 kPa from NIST Antoine fits with a sealed-chamber assumption and 1 atm reset (11-07) | Pressure for other liquids once their fits are sourced |
| F06 Why Lens | Stereo sample inspection, motion, dock/pluck/return; live inspection of any workspace model (lone pairs, polar bonds, qualitative polarity, attraction types, hydrogen-bond hints, est. vs ref. angles) | Device check of the stencil overlays in both eyes and card readability (D04/D05). Numeric partial charges or electron density require a validated model/data; schematic illustrations are labeled. Follow CHEMISTRY coverage. |
| F07 Structural comparison | Ethanol vs dimethyl ether stand; any two catalog compounds, same-formula pairs, mirror images with CIP R/S and E/Z (11-07) | Chiral catalog entries with sourced data |
| F11 Reactions | Reaction station: 4 equations, atom ledger, react/undo; animated bond breaking and re-forming (11-07) | Every new catalog reaction |

</sandbox_tools>

<collection_and_return>
Due: feature complete 11-08.

| Feature | Have | Build |
| --- | --- | --- |
| Compound log (new, under F08) | Recognition of catalog compounds; compound log with first-build celebration and start-screen progress (11-07) | Device check |
| F08 Discovery Cabinet | Up to 60 discoveries in pages of six (newest first), Find, Edit mode rename and confirmed delete via a poke keyboard, save/restore, unsaved-work prompt, corrupt-file recovery | Device check of keyboard and card reach; replay of a discovery's conditions beyond reopening |
| F12 Return visits | Auto-saved lab, Load Lab on the start screen; compound log progress on the start screen; saved bench (11-07) | Device check |
| F16 Session reliability | Atomic discovery saves, corrupt-file handling; visible autosave failures, lasting notices, startup problem board (11-07) | Device pause/resume and tracking-loss runs |

</collection_and_return>

<presentation>
Due: character and audio integrated 11-09; final assets by 11-12.

| Feature | Have | Build |
| --- | --- | --- |
| F09 Dr. Mole guidance | New Lab opens the sandbox; in-sandbox hints for take/join/move/detach/undo with cues and a take demonstration; contextual help for the held model; water tour optional (palm menu, setting); tooltips, palm menu; progressive help levels (11-07) | Voiced lines with captions (needs D07) |
| F13 Visual identity | Functional materials and theme | Dr. Mole character with idle, point, talk, celebrate and demonstrate animations; finished lab art, element colors, lighting, particles for phase changes and reactions, readable spatial typography; no placeholder or debug visuals |
| F14 Audio and feedback | Some molecule feedback, master volume; cues for reject, sample, boil, react, save, buttons; room tone; controller haptics; effects/ambience levels, mute, vibration (11-07) | Character voice (D07); device audio and haptics check |

</presentation>

<spatial_and_release>
Due: F17 by 11-10; F18 by 11-14.

| Feature | Have | Build |
| --- | --- | --- |
| F17 Spatial integration | PICO surface placement; bench pose in the saved lab, table re-search on load; room anchors (PICO and Quest) with Forget spot and stale-room recovery; soft depth occlusion of models on PICO (11-07) | Device checks of anchors and occlusion; Quest depth needs the Unity Meta OpenXR package ("Meta Quest: Occlusion"), not installed; occlusion of tools (Lit materials) |
| F18 Release and support | Signed PICO and Quest release builds; Help, privacy, credits and sources pages (11-07) | Device, performance and comfort evidence per target; signed install and update; distribution metadata (D06) |

</spatial_and_release>

<later_versions>
Not in the 2026-11-15 release: F10 guided lessons and challenges, curriculum paths, multiplayer,
accounts/cloud sync, AI tutoring and imports. The implemented F10 slice stays in code untouched;
whether its menu entry is visible in the release is D08.
</later_versions>
</features>

<schedule>

| Date | Target |
| --- | --- |
| 10-31 | G1 coverage/schema design and legacy fixtures established; F02 panel integrated; both signed builds pass; reference/parameter sources selected |
| 11-03 | First Quest and PICO device runs; interaction thresholds measured |
| 11-04 | Core sandbox including G1/G2 complete; unnamed-model geometry and manipulation validated (at risk until measured) |
| 11-08 | Collection and return features complete |
| 11-09 | G3 coverage/stereo/overlays, sandbox tools, Dr. Mole and audio integrated |
| 11-10 | Every release feature implemented |
| 11-12 | Content and asset freeze; all shipped chemistry Verified |
| 11-14 | G4 and release candidate: T0-T14 pass per target, no release-blocking defects |
| 11-15 | Release |

Device runs repeat every two to three days from 11-03. A slipped date is recorded in STATUS;
features are not dropped to meet it.
G1 precedes charge/stereo persistence and G2 integration; G2 precedes final feel/performance
tuning; G3 reuses the same solver. Art, accessibility and existing tool reliability can advance
independently. Do not grow the catalog as a substitute for proving these dependencies.
</schedule>

<needs_from_user>
- 11-02: Dr. Mole art and voice source (D07).
- 11-03: Quest model/OS and device access; PICO external tester booked for each run.
- 11-08 to 11-10: five first-time testers (T8).
- 11-14: release keystores and distribution route per target (D06).
- Any time: D08, show or hide the retained Experiments menu entry.
</needs_from_user>
