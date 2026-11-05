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
| F03 Model construction | Join/detach feedback, multiple bonds, legacy ionic links, undo and redo, chemistry-specific join rejection reasons, expanded octets with electronegative partners, coordinate bonds (Lewis adducts, transition-metal complexes, metal carbonyls) with 5-7 domain and coordination shapes, rule-based names (ionic, binary molecular, complexes) with charge-balance suggestions, labels; any multi-atom model relaxes through the G2 solver (ideal VSEPR classes, sourced radii from content, double-bond planarity, small-ring angles; edited models only; joins snap to a free site); cradle ring close/remove; specified stereo (tap to fix/mirror/clear) | CHEMISTRY G1/G2: local-state validation, explicit charge/ionic migration, cached open sites, bounded general geometry and catalog-independent settling; G3: torsion/rings/stereo. Distinct whole-model rotation/inspection-scale and conformation controls; one-handed alternatives; presets through the same solver; device tuning (D04). Never overload two-hand detach with scaling. |
| F02 Periodic table | 118-element table with atomic numbers, group and period numbers, category colors and a color key that highlights one family; every element buildable under whole-table rules (S18, C06, C14, C16, C17); element panel with animated Bohr model and up to eight states; cards after a 3 s hover | Text search by name or symbol; device check of the 118-tile frame cost (log line "[DrMole] Frames:") |
| F01 XR laboratory | Free-floating workspace, palm-menu bench toggle, PICO table detection with digital-bench fallback, Toolkit free placement | Immersive VR laboratory environment; explicit MR/VR switch that preserves the workspace; tools rest cleanly on bench or table; recenter keeps layout |
| F15 Interaction access | Settings for workbench, menu hand, water tour, labels, volume; Access page: large text, reduced motion, seated posture, short reach, hints | Full controller path for every sandbox action; handedness, seated/standing, height/reach, text and caption size, reduced motion, non-color cues everywhere |

</core_sandbox>

<sandbox_tools>
Due: feature complete 11-09; content Verified by 11-12.

| Feature | Have | Build |
| --- | --- | --- |
| Chemistry coverage and reference catalog | 42 Verified compounds, 4 authored reactions; fixed legacy rules and sourced conformers | Inventory shipped local environments first; complete G3 coverage and held-out model validation. Catalog entries provide names, measured facts and reference geometry for FEATURES families (shape, isomer/chiral comparisons and authored reactions). Additions must not add compound-specific solver branches. Source entries and parameters separately (CONTRACTS). |
| F04 Matter Maker | Samples from recognized catalog models | Samples for every catalog compound; clear "not in catalog" explanation with what the model is |
| F05 Conditions chamber | Temperature with phase changes for water and 8 catalog liquids boiling inside the 10-110 °C dial; the field draws the sample's own molecule | Pressure control with stated apparatus assumptions and verified envelopes (e.g. water boiling point at reduced pressure) |
| F06 Why Lens | Stereo sample inspection, motion, dock/pluck/return; live inspection of any workspace model (lone pairs, polar bonds, qualitative polarity, attraction types, hydrogen-bond hints, est. vs ref. angles) | Device check of the stencil overlays in both eyes and card readability (D04/D05). Numeric partial charges or electron density require a validated model/data; schematic illustrations are labeled. Follow CHEMISTRY coverage. |
| F07 Structural comparison | Ethanol vs dimethyl ether stand | Compare any two catalog models; isomer and mirror-image comparison with explicit R/S identity |
| F11 Reactions | Reaction station: 4 equations, atom ledger, react/undo | Every new catalog reaction; animated bond breaking and re-forming instead of an instant swap; clear contrast with a phase change |

</sandbox_tools>

<collection_and_return>
Due: feature complete 11-08.

| Feature | Have | Build |
| --- | --- | --- |
| Compound log (new, under F08) | Recognition of catalog compounds | Optional short recognition celebration and collection entry; browsing can suggest discoveries. Never lock tools, emphasize a completion checklist over building, or make unnamed/unfinished work less saveable. |
| F08 Discovery Cabinet | Up to 60 discoveries in pages of six (newest first), Find, Edit mode rename and confirmed delete via a poke keyboard, save/restore, unsaved-work prompt, corrupt-file recovery | Device check of keyboard and card reach; replay of a discovery's conditions beyond reopening |
| F12 Return visits | Auto-saved lab, Load Lab on the start screen | Resume or start fresh without loss; show compound log progress on return |
| F16 Session reliability | Atomic discovery saves, corrupt-file handling | Pause/resume, focus and tracking-loss recovery mid-build, save migration, low-storage handling, safe exit |

</collection_and_return>

<presentation>
Due: character and audio integrated 11-09; final assets by 11-12.

| Feature | Have | Build |
| --- | --- | --- |
| F09 Dr. Mole guidance | New Lab opens the sandbox; in-sandbox hints for take/join/move/detach/undo with cues and a take demonstration; contextual help for the held model; water tour optional (palm menu, setting); tooltips, palm menu | Voiced lines with captions (needs D07); progressive help levels beyond hide/show |
| F13 Visual identity | Functional materials and theme | Dr. Mole character with idle, point, talk, celebrate and demonstrate animations; finished lab art, element colors, lighting, particles for phase changes and reactions, readable spatial typography; no placeholder or debug visuals |
| F14 Audio and feedback | Some molecule feedback, master volume | Sounds for snap, break, rejected join, sample, boil, react; ambience; controller haptics; independent volumes and mute; no required information carried by audio or haptics alone |

</presentation>

<spatial_and_release>
Due: F17 by 11-10; F18 by 11-14.

| Feature | Have | Build |
| --- | --- | --- |
| F17 Spatial integration | PICO surface placement | Depth occlusion where supported; remembered bench/tool layout with reset/forget and stale-room recovery; manual placement always works |
| F18 Release and support | Signed PICO and Quest release builds | Device, performance and comfort evidence per target; signed install and update; credits/licenses, privacy and help; distribution metadata (D06) |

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
