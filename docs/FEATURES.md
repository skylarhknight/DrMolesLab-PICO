# Features and scientific scope

<summary>
The proposed product connects model construction, material behavior, and explanation.
Implement F01-F09 in STATUS order. Only curated structures generate samples; a broad
periodic table does not imply a general chemistry simulator. Features are platform-neutral;
capability requirements are owned by INTEGRATIONS.
</summary>

<product>
Audience assumption: chemistry-curious newcomers without prior XR experience.
Core loop: take atoms → build → generate sample → change conditions → inspect → save/compare.
Success: users can act without coaching and explain what changed after the experiment.
</product>

<features>

| ID | Feature | Minimum behavior |
| --- | --- | --- |
| F01 | Tabletop lab | Reachable, adjustable bench; manual placement always available. Adapt to detected surfaces only when supported and permitted. PICO: auto-picks a reachable table and asks "Use this table"; "Use digital bench" (free-standing virtual bench in passthrough) is always offered and is the fallback. |
| F02 | Atom Cabinet | H/C/O dispensing rack; inspect element cards. Broader periodic table is reference-only and visibly distinguishes unavailable elements. |
| F03 | Model construction | Join, detach, move, inspect, undo, and reset. Incomplete or unsupported structures remain editable. |
| F04 | Matter Maker | Generate a separate material sample from a recognized connected model. Explain model-to-sample generation, not real synthesis. |
| F05 | Thermal chamber | Authored, reversible water liquid/vapor demonstration within source-verified conditions. Temperature and pressure assumptions stay visible. |
| F06 | Why Lens | Spatially reveal representative molecules; pluck one enlarged read-only inspection copy, then return it. |
| F07 | Same atoms, different structure | Compare ethanol and dimethyl ether using prepared editable models, an unchanged atom inventory, and separate samples. Comparison stand: Load comparison places both models; Make A / Make B create reference samples at 25 °C, 101.325 kPa (ethanol liquid, dimethyl ether gas; no temperature control). |
| F08 | Discovery Cabinet | Save and reopen an experiment/comparison locally, including models, conditions, observation, and sources. Six specimen-card slots; a card appears only after a successful save; pulling a card out reopens it, offering to save unsaved work first. |
| F09 | Dr. Mole guidance | Short contextual demonstrations and captions; skippable/replayable water introduction followed by open experimentation. Steps continue Compare → Save discovery → Sandbox; the current station is marked (ring plus "Here"), a ghost atom demonstrates taking an atom, and returning users go straight to free play. |

</features>

<chemistry_invariants>
CHEM01: The construction rules cover neutral H/C/O models with explicit hydrogens and single
bonds. Working connection limits are H=1, C=4, O=2 within this limited model, not a universal
valence or stability rule. No automatic hydrogen creation, ions, radicals, or bond-energy inference.

CHEM02: Recognize structures by labeled connectivity, never formula alone. A recognized
structure still needs a behavior profile (Verified for release builds) before it can generate a sample.
An unsupported graph is not necessarily chemically impossible or unstable.

CHEM03: Water's molecules remain intact during liquid/vapor changes. Evaporation can occur
below boiling; gas is not inherently visible smoke. Lens particles and accelerated timing
are explanatory representations, not physically scaled measurements. [S10](SOURCES.xml)

CHEM04: Ethanol (CH3-CH2-OH) and dimethyl ether (CH3-O-CH3) share C2H6O. At the comparison's
25 °C and 101325 Pa reference conditions, show liquid ethanol and gaseous dimethyl ether.
This phase assignment follows their reference phase-change data. Editing a model is not
converting an existing material sample. [S11, S12](SOURCES.xml)

CHEM05: Keep intramolecular bonds visually distinct from intermolecular attractions. Never
present an incomplete structure as an explosion trigger. All property values, geometry,
units, conditions, and teaching claims require provenance and verification against reliable
sources (CONTRACTS `<content_verification>`).
</chemistry_invariants>

<scope_boundary>
Water gets thermal controls; comparison substances initially get reference-condition
samples only. The chamber is a conceptual fixed-pressure apparatus, not a sealed rigid
vessel with silently constant pressure. No quantitative molecular dynamics or general
reaction/phase prediction is promised.

Deferred: pressure piston, electron/polarity overlays, authored reactions, chirality,
additional molecules. Excluded from this product baseline: radiation, isotopes,
arbitrary imports, all-element simulation, AI tutoring, multiplayer, backend accounts,
raw camera analysis, and real-world chemical procedures. Do not scaffold these features
until explicitly promoted into scope.
</scope_boundary>
