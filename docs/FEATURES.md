# Features and scientific scope

<summary>
Deliver a complete, polished XR molecule sandbox: hands-first building and taking apart of
molecules, substantial verified content, tools that reveal behavior, finished presentation,
accessibility, dependable persistence, and device-validated releases. F01-F18 define the
release scope (F10 lessons are deferred to a later version). ROADMAP schedules delivery.
Features are platform-neutral; capability requirements are owned by INTEGRATIONS.
CHEMISTRY specifies the generative chemistry model and its implementation/validation plan.
</summary>

<product>
Audience: chemistry-curious newcomers and returning explorers who learn by manipulating molecules.
Focus: a chemistry molecule sandbox whose depth comes from responsive, repeatable interaction.
Core loop: take atoms → connect → manipulate → separate/recombine → inspect → keep building.
Save and compare work at any point, including unfinished or uncatalogued structures. Chemistry
generates behavior; catalog membership never unlocks construction or geometry. Samples,
conditions, reactions and explanations are supporting tools, optional within the user's flow.
The journey is first launch, mode selection, short skippable interaction onboarding, the open sandbox, an
organized discovery collection, settings/help, resume, and recovery. There is no required
lesson path. Success: users build without coaching, feel the satisfaction of a molecule
snapping together, explain what changed, and come back to build more.

The Toolkit presents six labeled instruments in two rows of three. These are the Periodic table,
Construction cradle, Why Lens, Sample chamber, Comparison stand and Reaction station. The Sample
chamber combines the Matter Maker pad and conditions controls. Ask Dr. Mole, Save discovery,
Browse discoveries and Bring back models are direct hand-menu actions. Each instrument has a
persistent name and a selected description explaining its immediate use.
</product>

<features>
These are release requirements. Current code and historical evidence remain in STATUS and
CONTRACTS; the requirements below must not be read as already implemented.

| ID | Feature | Complete release behavior |
| --- | --- | --- |
| F01 | XR laboratory | Free-floating workspace by default with an optional, adjustable MR workbench (palm-menu toggle), plus a finished immersive VR laboratory. Tools come from a Toolkit, are free-placed, and rest on the bench or detected table when released over it. Manual placement is always available; supported surface detection, occlusion and remembered placement enhance MR with explicit recovery. PICO's existing table/digital-bench chooser remains usable when the bench is on. |
| F02 | Periodic table | All 118 elements have readable sourced reference cards, search/filter and contextual explanations. Buildable elements have dispensers and verified construction rules: 21 elements (CHEM06 nonmetals, Ge/As/Te, and Li/Na/K/Mg/Al as ions under CHEM08); expand by verified local-state/parameter coverage and sandbox value. Reference-only status describes actual capability, not a permanent product cap or catalog prerequisite. |
| F03 | Generative model construction | Join, detach, move, rotate, explore conformation, inspect, undo/redo, reset, load presets and compare structures with clear previews and one-handed alternatives. Shared local chemistry rules generate connection sites and geometry for supported named and unnamed structures (CHEM11 / CHEMISTRY); preserve explicit double/triple bonds, ionic associations, charge and stereochemical identity. The solver never edits topology. Preserve graph/save semantics through explicit migration. |
| F04 | Matter Maker | Generate independent samples for every supported catalog experiment from recognized models on the Sample chamber's integrated pad. Communicate readiness, supported conditions and failure recovery persistently. Permit a deliberate new sample after changing or replacing the source model. Explain model-to-sample generation and preserve independent sample identity. |
| F05 | Conditions chamber | Temperature and pressure exploration in the combined Sample chamber with verified operating envelopes and explicit apparatus assumptions, covering solid/liquid/gas behavior where the authored profile supports it. Expose controls according to the selected profile and label a fixed reference sample with its conditions. Water is the introduction; additional substances have meaningful controls and reversible demonstrations. |
| F06 | Why Lens | Comfortable stereo inspection of editable structures and samples, dock/pluck/return, molecular motion and clearly distinguished intermolecular interactions. Model-derived shape/lone-pair/polarity explanations work wherever the chemistry model supports them, independently of naming. Legends distinguish estimates, illustrations and measured reference facts; absent parameters never produce invented numeric results. |
| F07 | Structural comparison | Editable side-by-side models, separate samples, atom inventories, geometry and property explanations. Preserve the ethanol/dimethyl ether reference comparison and add comparisons across the catalog, including chirality with explicit stereochemical identity. |
| F08 | Discovery Cabinet | Persistent, browsable collection with titles, observations, conditions, sources, search, rename, delete confirmation and replay. Page beyond six visible specimen cards; six is a shelf layout, not a total save limit. Preserve unsaved work and recover failed/corrupt saves. |
| F09 | Dr. Mole guidance | Short skippable interaction demonstrations, contextual hints, voiced guidance with complete captions, skip/replay and progressive help. Enter the sandbox directly. Ask Dr. Mole gives on-demand help and visible choices for taking atoms, taking models apart, inspection and making samples. Preserve palm-menu actions, tooltips and automatic sample creation when the user places a model on the integrated Matter Maker pad. |
| F10 | Experiment library (later version) | Deferred 2026-10-30: guided lessons and challenges are not release scope. The implemented first slice (STATUS 2026-10-27) stays in code without further investment and must not gate, crowd or distract from the sandbox. |
| F11 | Authored transformations | Verified reaction demonstrations with explicit reactants/products, atom and charge accounting, and explanations separating reactions from phase changes. These are virtual educational experiments, not instructions for real-world chemical handling. |
| F12 | Return visits | Save the sandbox workspace, discoveries and settings; resume or start fresh without accidental loss. Show what the user has built and found so far without blocking exploration. |
| F13 | Finished visual identity | Cohesive lab assets, Dr. Mole character/animation, materials, lighting, particles, readable spatial typography, molecular representations and transitions. Remove user-visible placeholder/debug art and broken stereo effects. |
| F14 | Audio and feedback | Spatial action feedback, ambience, background music, character voice and supported controller haptics; independent volume controls, mute and captions. Required information remains available without audio or haptics. |
| F15 | Accessibility and settings | Seated/standing use, handedness, one-handed operation, reach/height controls, text size (Normal, Large, Largest on the main Settings page) and caption sizing, non-color cues, reduced motion, audio settings and discoverable help. Text in fixed panels grows with the text size until its space is full, then fits rather than overlapping. Hands complete every essential flow; controllers are a fully usable alternate input path. |
| F16 | Session reliability | Clean startup, loading, pause/resume, mode transitions, focus/recenter/tracking recovery, save migration, low-storage handling and safe exit. Failures preserve committed work and give actionable recovery. |
| F17 | Spatial integration | Surface-aware MR placement (bench and tool resting on detected tables), supported depth occlusion and persistent placement of the bench and tool layout with permissions, reset/forget and stale-room recovery. Capability absence uses manual placement and readable rendering; no vendor service becomes a shared startup dependency. |
| F19 | Electron view | A remembered on/off view (title Settings and palm menu) that draws every model's electrons from the shared local-state rules: a faint core shell per atom, a cloud per sigma/pi pair, lone pair, open-site electron or d/f group, with one dot per valence electron. Joining, breaking, order and charge edits and Undo show electrons moving between groups. Counts are exact under the bookkeeping; positions are VSEPR-placed illustrations, not computed densities (CHEMISTRY "Electron view"). |
| F18 | Release and support | Tested PICO and Quest packages, target-specific performance/comfort evidence, signed install/update paths, credits/licenses, privacy/help information, accurate distribution metadata and a reproducible release checklist. |
| F20 | Interface languages | English and Simplified Chinese for every label, guide caption, hint, message and chemistry content text, with standard Chinese element and compound names. The headset's Simplified Chinese system language selects Chinese on first launch; a start-screen button named in both languages and the first row of Settings switch it at any time, re-rendering open labels in place, and the choice is remembered. Every panel fits in both languages at every text size. Element symbols, formulas and typed text stay as written (CONTRACTS `<translations>`). |
</features>

<chemistry_invariants>
CHEM11 (2026-10-30, target design): the shared chemistry model generates bonding assistance,
shape and relaxation independently of the compound catalog. The catalog identifies graphs,
supplies verified facts and validates the model against reference structures. [CHEMISTRY](CHEMISTRY.md)
owns local-state rules, coverage, geometry, interactions and implementation order. Graph validity,
construction completeness, geometry support, recognition and property availability are separate.
No solver changes bonds, charge, stereo or atom inventory implicitly. Scientific estimates are
explicit; transformations/render physics never supply chemical identity. G1-G4 are not implemented
by this decision. CHEM01/06/07/08 below describe legacy rules to preserve/migrate, not the ceiling
or architecture of the new model. CHEM08 link-derived charges must migrate before extending ions.

CHEM01: The original construction rule set covers neutral H/C/O models with explicit hydrogens
and single bonds. Its working limits H=1, C=4, O=2 remain valid only within that model, never
as universal valence or stability rules. No automatic hydrogen creation or bond-energy inference.
Expand through source-verified local states and parameters for elements, bond orders, charge
and stereo (CHEM11), not individual molecule scripts. Do not apply H/C/O limits universally.
CHEM08 already supplies restricted ionic assemblies; radical electronic behavior still needs
its own verified coverage. Preserve scientific correctness and existing saved models.

CHEM02: Recognize structures by labeled connectivity and, where the rule set supports it,
explicit stereochemical identity, never formula alone. A recognized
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

CHEM06: Covalent-nonmetal rule set (2026-10-25). Adds N, P, B = 3; S, Se = 2; F, Cl, Br, I = 1;
Si = 4 connections to the CHEM01 neutral, explicit-hydrogen, single-bond model, from the bonds
needed to complete an octet and electron-deficient BF3 [S21]. H/C/O limits are unchanged, so
CHEM01 graphs and saves read identically. Expanded octets (PCl5, SF6), multiple bonds, charge and
other elements stay outside it. The catalog adds one hydride or halide per new element plus
bromine and carbon tetrachloride, each with a reference-phase profile at 25 °C and 101325 Pa.

CHEM07: Multiple bonds (2026-10-26). A covalent bond has order 1, 2 or 3 and uses that many of each
atom's CHEM01/06 connections, so H and halogens stay single. Recognition matches bond order as part of
labeled connectivity. Charge, formal-charge species (CO, SO2), aromaticity/resonance claims and expanded
octets stay outside it. Ge, As, Te join with their groups' limits (4, 3, 2).

CHEM08: Ionic formula units (2026-10-26). Li, Na, K give 1 electron, Mg 2, Al 3, and link only to
anion formers (H as hydride, F, Cl, Br, I; O, S, Se, Te; N). A metal link is ionic; its order is the
charge transferred, set automatically on joining (Mg + O gives 2) and not changed by a pinch. Metal-metal
links and metals with C, Si, Ge, B, P or As are not modeled. Ionic solids have no molecules: a catalog
entry is one formula unit whose connectivity is forced by the charges, recognized like any graph, with an
authored layout marked `illustration` instead of a measured conformer, and labeled as such.

CHEM09: Solid reference phase (2026-10-26). A reference-phase profile is solid when its sourced melting
point is above the reference temperature; otherwise liquid or gas by its boiling or sublimation point.
The melting point must lie below that transition (loader-enforced). Solids are reference-only; the
chamber still heats water only.

CHEM10: Authored reactions (2026-10-28). Hydrogen (H2, S91/S92) joins the catalog. A reaction lists
reactant and product catalog compounds with counts; the loader proves each element's atom count and the
total ion charge match on both sides. Running one replaces exactly the matched reactant models with new
product models in one undoable edit; samples are untouched. Teaching text claims only the balanced
equation (OpenStax, S93-S95), conservation and identity change: no energy, rate or conditions.
</chemistry_invariants>

<scope_boundary>
Scientific fidelity is a release requirement, not a reason to restrict the app to three
compounds. Each supported experiment uses verified structures, properties, conditions and
teaching claims. Unsupported structures remain editable and are explained truthfully;
unknown properties are never invented. Quantitative simulation claims require a validated
model and accuracy evidence. Conceptual demonstrations clearly identify their abstractions.
A fixed-pressure chamber and a variable-pressure apparatus must state different assumptions.
The geometry minimizer is qualitative and bounded; first-principles quantum chemistry,
reactive molecular dynamics and universal property prediction are not dependencies of this
design. This is an implementation choice with explicit fidelity, not a reduction to a demo.

Pressure controls, polarity/electron explanations, authored reactions, chirality, additional
molecules and immersive VR are now in the release scope. Previous blanket deferred/excluded
lists are retired. Guided lessons and challenges (F10), multiplayer, accounts/cloud sync, AI
tutoring, imports, isotope/radiation lessons and raw-camera features are possible product extensions, not prohibited categories;
this revision does not silently make them dependencies of the complete offline laboratory.
Select such extensions by user value and define their behavior, data handling, scientific
validation and acceptance gates before implementation. No account, backend or network service
is necessary to complete the core laboratory journey.
</scope_boundary>

<content_release>
Release content must make every one of these concepts explorable in the sandbox: the
needed elements, verified compounds, tools and in-context explanations (element panel, labels,
Why Lens, overlays, station boards). Guided lessons are not required. The model and reference
catalog together must support the full set; water/ethanol/dimethyl ether alone do not satisfy
release. Catalog growth alone cannot satisfy generative geometry. Select exact reference compounds,
source IDs and rule/profile dependencies in the content inventory before implementing them.
A family is complete only when its shipped entries are Verified and pass T10.

| Family | Required learning experience |
| --- | --- |
| Elements and bonds | Navigate the periodic table, construct supported models and explain their connection rules. |
| Molecular geometry | Build and manipulate supported catalogued and uncatalogued structures, observe general shape/relaxation rules, and compare estimates against verified reference geometry. |
| States of matter | Explore solid/liquid/gas, evaporation and boiling with intact molecules where applicable. |
| Temperature and pressure | Compare independent condition changes within stated apparatus assumptions and verified envelopes. |
| Intermolecular behavior | Use polarity/electron and attraction overlays to explain supported property differences. |
| Isomers and chirality | Distinguish identical formulas with different connectivity and stereochemical arrangements. |
| Chemical change | Follow authored reactant/product transformations and conservation, distinguished from phase change. |
| Open exploration | Build anything supported, compare, vary conditions, save a discovery and reopen it. |

Each concept needs available materials, supported controls, visible observations, an
explanation with source references, reset/undo and save integration.
Learning-family coverage is a completion floor, not a maximum catalog size.
</content_release>

<definition_of_done>
The app is complete only when release features F01-F18 (excluding deferred F10), CHEM11 and
every content family are delivered, the entire
first-launch-to-return-visit journey works, and BUILD_AND_TEST T0-T14 pass for their applicable
targets. Validate both MR and VR, hands and controllers, novice and returning-user flows,
and accessibility settings. Capability-specific enhancements may be N/A only with a recorded
hardware reason and a passed equivalent fallback; missing implementation is not N/A.

No placeholder assets, dead actions, unexplained unsupported states, unresolved release-blocking
crashes, data loss or comfort defects remain. All shipped chemistry is Verified. PICO and Quest
have separate real-device, performance, signing and update evidence. Record outstanding defects
and target limitations honestly; a successful build, emulator smoke test
or finished water loop alone cannot satisfy this definition.
</definition_of_done>
