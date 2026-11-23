# Internal API and data contracts

<summary>
Application-owned contracts with current implementation notes and explicit full-product
extensions; proposed signatures are not SDK methods. Keep graph edits atomic, recognition
topology-based with explicit stereochemical identity where supported, samples immutable in
identity, and saved discoveries versioned. Engine and vendor APIs belong only in adapters;
selection is owned by INTEGRATIONS.
CHEMISTRY owns the target generative model and coverage. Its contracts below are planned;
current serialized schemas remain documented separately until a tested migration lands.
</summary>

<types>
Notation is language-neutral pseudocode, not an SDK API or mandated implementation language.
IDs are stable strings; collections are immutable snapshots at service boundaries.

```text
Atom              { id, element }
Bond              { id, atomA, atomB, order }
WorkspaceSnapshot { revision, atoms[], bonds[] }
ModelSnapshot     { atoms[], bonds[] }                 # one connected component
Recognition       { status, compoundId?, atomMapping? }
CompoundDefinition{ id, graph, conformer, behaviorProfileId?, sourceRefs[], reviewState }
BehaviorProfile   { id, kind, operatingEnvelope, conditionPresets[], facts[], sourceRefs[] }
Fact              { key, value, unit, conditions, sourceRef, reviewState }
Conditions        { temperatureK, pressurePa }
SampleSnapshot    { id, compoundId, model, conditions, behaviorState, profileVersion }
DiscoveryEntry    { schemaVersion, entryId, createdUtc, catalogVersion, modelSnapshots[],
                    sampleSnapshots[], observationKey, benchLocalPoses[] }
                    (benchLocalPoses keeps its name; since 2026-10-25 poses are relative to the
                    workspace frame, which is placed with the old bench pose formula)
```

Current implementation has 118 `element` values. The original 21 values (CHEM01/06/07/08)
retain their enum positions, and the remaining elements are appended so saved numbers keep their
meaning. Since G1 (2026-10-30): `Atom.Charge` is explicit; `Bond.Kind` is
Covalent (`order` 1–3) or Ionic (association, `order` 0, opposite explicit charges). Validation,
join previews and `GraphCommand.SetCharge` use `Domain/Chemistry.cs` (`LocalStates` rule version 1,
`ChemistryRules`, `ChemistryAnalysis`); joins never change charge. `LegacyIonic.Migrate` derives
pre-G1 charges once from metal links. Specified stereo (G3, 2026-10-31): `MolecularGraph.Stereo` holds
`StereoSpec { Kind (Tetrahedral | Alkene), Atoms[4], Sign ±1 }` (tetrahedral: center + three neighbor ids, sign of
the reference triple product; alkene: a-B=C-d, +1 cis), set or cleared only by `GraphCommand.SetStereo`. A graph keeps
a spec only while it still describes a stereogenic unit (`StereoRules`: four single-bonded neighbors in distinct
symmetry classes, or a C=C outside rings of seven or fewer atoms with two distinct substituents per end), so edits
that break the unit drop it and Undo restores it. Recognition (2026-11-01): a catalog entry's optional `stereo` must
be specified identically in the model under some isomorphism; an entry without stereo matches any configuration;
stereo-specific entries win; a model fitting only those while unspecified is `StereoUnspecified`. F02/F03/F07/F11 require explicit
versioned extensions for selected elements, bond orders, charge and stereochemical identity.
Preserve CHEM01 for legacy models; never reinterpret existing saves under new rules silently.
`reviewState`: Draft or Verified. Verified means every value, unit, condition and teaching
claim was checked against its cited reliable source and matches it, with the result recorded
(see `<content_verification>`). Dev builds may enable experiments from Draft content. Release
builds must fail the build if any shipped experiment depends on Draft content.
`Recognition.status`: Incomplete, Recognized, or Unsupported. None is a stability estimate.
Units: K and Pa internally; convert to °C only for display. Conformer units must be explicit.
Facts distinguish sourced measurements from authored illustration parameters.
</types>

<generative_chemistry_contracts>
Planned CHEM11 additions; names describe responsibilities, not mandatory interfaces/classes:

```text
ChemicalIdentity  { graph, formalCharges, specifiedStereo, ruleVersion }
ChemistryAnalysis { revision, ruleVersion, completeness, localStates[], openSites[],
                    geometrySupport, reasons[], parameterVersion }
GeometryRequest   { identityRevision, parameterVersion, positionsAngstrom[], constraints[] }
GeometryResult    { identityRevision, parameterVersion, positionsAngstrom[], quality,
                    convergence, reasons[] }
```

Extend existing snapshots rather than maintain a parallel mutable graph. Formal charge is
explicit, conserved by join/cut/order edits unless a separate explicit charge command changes
it; that command is undoable. Whole-workspace charge is the sum of atomic charges, independent
of component splits. Bond kind distinguishes covalent bonds from ionic assembly associations;
the latter have no covalent bond order. Preserve legacy ionic transfer bookkeeping only in
the migration/compatibility path. Stereo specifies supported tetrahedral/alkene configurations
with stable atom references, not a raw pose or guessed name.

Graph structural validity, construction completeness, geometry support (`Supported`,
`Approximate`, `Unsupported`), convergence (`Pending`, `Converged`, `BudgetLimited`, `Failed`)
and recognition are independent. An unfinished builder site is not an asserted radical.
Open sites include provisional/ambiguous status and a reason. Unsupported geometry does not
turn an otherwise valid edit into `InvalidGraph`; unknown identity does not block geometry.

Analysis depends only on identity and versioned local parameters. Relaxation additionally
accepts model-space positions and explicit manipulation constraints; these inputs may change
geometry, never chemical identity. Return finite atom-ID-mapped positions for the same revision
or a typed failure. Discard stale results, retain the last finite geometry on failure, and
never report convergence merely because the budget ended. Recognition receives no solver
energy/pose; it compares charge and specified stereo when that identity version supports them.

Charge, stereo or delocalization edits invalidate analysis, recognition and relevant previews
just like connectivity edits. Ordinary pose/scale changes do not. The catalog API must not be
a solver dependency. A property request for an unnamed model returns unavailable; it must
not synthesize a measured fact from the qualitative geometry score.

Migration work: extend discovery v3 and lab-session v2 with an explicit new schema version,
rule/parameter version, formal charges, bond kinds and specified stereo. Do not change those
current versions in documentation as though migration has run. For legacy ionic models,
derive the old per-atom charge exactly once from saved links, then store charges independently;
preserve association membership and explain the new persistence of charge on separation.
Legacy nonionic atoms default to formal charge zero with stereo unspecified, not invented
closed-shell electronic states. Validate all migrated graphs before replacing active state.
Do not reconstruct charge from rendered dots or rerun inference on every load. Preserve
reference facts/profile versions and atom inventory. Stored poses are layout hints, not proof
of stereochemical identity. Protect unsupported newer model/schema versions from overwrite.
Persist committed identity and the last finite pose, not solver work queues; reanalyze after
load. Tests must cover old enum values, ionic splits, partial builds, undo/redo and rollback.
</generative_chemistry_contracts>

<operations>
Signatures name application services. Extend concrete types to satisfy the full feature
contracts; current operations below are not an exhaustive ceiling on supported functionality.

| Operation | Result and behavior |
| --- | --- |
| GraphEditor.Apply(command, expectedRevision) | EditResult: new workspace or typed failure. Commands include AddAtom, RemoveAtom, RemoveModel, AddBond, RemoveBond, AddModel, Restore, Undo, Redo, Reset. Restore replaces the whole workspace with a validated saved graph in one revision (fresh IDs, undoable). RemoveModel(atomId) removes the entire connected component containing that atom in one undoable revision. |
| CompoundCatalog.Recognize(model) | Recognition plus mapping from runtime atom IDs to catalog atom IDs. Graph-isomorphic copies match regardless of order or pose. |
| SampleService.Create(model, presetId) | New independent SampleSnapshot only for a recognized model and a compatible profile allowed by the build mode (Verified in release). |
| SampleService.SetTemperature(sampleId, temperatureK) | Updated conditions/behavior, or UnsupportedOperation/OutOfRange. Does not edit model topology. |
| DiscoveryService.Save(entry) | SaveResult with entry ID or typed failure. No false success toast. |
| DiscoveryService.Load(entryId) | Validated entry or typed failure; never partially replace the active session. Implemented (F08, 2026-10-22) in `Assets/DrMole/Application/Discovery.cs`: Save validates first and raises `DiscoverySaved` only after the store write succeeds; current capacity 6, replacing the oldest needs explicit confirmation. F08 replaces that product limit with a paged collection and explicit capacity/storage errors; never evict entries silently. The cabinet rebuilds samples first, then applies `GraphCommand.Restore`, and rolls the samples back if either step fails. |
| PlacementAdapter.ResolveSurface(cancel) | Asynchronous SurfaceResult with pose/bounds/status; unsupported or denied resolves to manual placement. Implemented (F01, 2026-10-21) as polled `ISurfaceSource` (`Assets/DrMole/Application/Placement.cs`): `Start`/`Stop` replace `cancel`, `State` + `Planes` replace SurfaceResult, and `SurfacePicker.TryPick` chooses the reachable table. |

</operations>

<toolkit_presentation>
The presentation layer exposes six inventory cards through `Toolkit.InstrumentIds`. Their stable
`ToolId` values are PeriodicTable, Cradle, WhyLens, ThermalChamber, ComparisonStand and ReactionStation.
ThermalChamber is presented as Sample chamber and owns the MatterMaker pad through `Toolkit.Combine`.
The shared owner handles taking out, positioning, putting away and pausing the complete instrument.
Guide, DiscoveryCabinet and RecoveryTray retain their runtime identities. Hand-menu actions expose
Ask Dr. Mole, Save discovery, Browse discoveries and Bring back models.

Every card has a persistent label. The selected card also supplies its description and current
ownership status. Help topics remain explicit actions. These presentation choices preserve the
F04/F05 sample services, F08 collection services and F10's existing lesson contracts.

`WorkspacePresenter.ModelReleased` reports a deliberate final-hand release after tracking and
disposal validation. Stations can use it to recognize placement intent. A canceled release or a
presenter rebuild supplies no placement intent. Cradle docking activates the current bonds' input
targets immediately. Undocking, cradle movement and tracking loss cancel unfinished bond gestures.
A docked model follows the cradle pose without changing graph identity.

`WorkspacePresenter.BringBackModels()` returns the count of successfully recovered unheld,
undocked models. `RecoveryProblem` explains a placement failure. Recovery allocates clear reachable
positions, preserves complete connected components and retries a crowded automatic return at a
bounded interval. A return location near the user stays valid independently of the original
workspace frame and the legacy tray's visibility.

Element-panel state selection uses the explicit local-state charge. Its displayed selected
electron count is atomic number minus charge. The Bohr model and sourced element properties remain
labeled neutral references from S18. Sample conditions and numerical lens facts continue to require
the catalog/profile source and operating envelope. Estimated geometry and illustrative molecular
motion retain their existing labels.
</toolkit_presentation>

<mutation_rules>
GraphEditor rejects self-bonds, duplicate bonds, missing endpoints, and edits beyond the
model's verified rule set. CHEM11 moves validation to shared local-state analysis; legacy
rules retain their meaning through versioned migration. Preview uses this same analysis,
including bond-order/charge restrictions, and commits revalidate the expected revision.
RemoveAtom also removes incident bonds in the same transaction.
RemoveModel resolves component membership from the graph only after checking the expected
revision captured by the disposal interaction. Missing anchors and stale revisions change
nothing; unrelated components retain their identities. Undo restores the removed atoms,
charges, bonds and stereo exactly. A trash effect runs only after this command succeeds.
Tools use Toolkit.PutAway instead of graph deletion and remain available to take out again.
Incomplete models are allowed; structural validity is separate from catalog recognition.
Joining preserves existing IDs. Cutting splits connectivity without destroying atoms.
AddModel loads an in-app preset, validates its graph, and remaps IDs to avoid collisions;
it is not an arbitrary-file import feature.
Undo restores prior content but increments revision; old previews remain stale.

Only one commit changes a workspace revision. Expected-revision mismatch leaves state
unchanged. One application execution context serializes GraphEditor commands; poses can update
independently. Marshal asynchronous adapter callbacks into that context. Recognition
recomputes after topology changes, not every rendered frame.
CHEM11 also recomputes after explicit charge/stereo edits. A geometry step does not increment
the identity revision, add undo entries or change samples. Construction previews and solvers
must never infer spontaneous reactions, charge transfer or bond breaking from distance.

ModelSnapshot used to generate a sample must be one complete recognized component.
Each sample retains a deep immutable model copy. Unsupported controls return an error;
never fabricate a default profile. Profile evaluation is deterministic for its inputs.
The water animation may use authored transition progress, labeled non-quantitative.
</mutation_rules>

<content_verification>
Replaces human chemistry sign-off (STATUS D03, 2026-10-20). An agent or a person can verify.

Reliable sources: NIST (WebBook, CODATA, CCCBDB), IUPAC, CRC Handbook, PubChem, peer-reviewed
literature and peer-reviewed open textbooks (OpenStax), and for qualitative teaching claims, ACS
or RSC educational material. Not acceptable as the only
source of a fact or claim: general wikis, forums, AI-generated text, vendor marketing.
Translations are not sources: the verified English entry is the claim, and its translation
(including AI-generated translation) ships with it without a separate review (`<translations>`).

For each Fact or claim: open the cited source, confirm the value, unit and conditions match,
and register the source in `docs/SOURCES.xml` with a check date. Numeric values match the
source within its stated precision. Where reliable sources disagree, use the most authoritative
one and note the spread. Teaching text must not claim more than its source supports (CHEM03-05).
Record `verifiedBy`, `verifiedUtc` and the source IDs on the content entry. If anything fails
to match, the entry stays Draft and the mismatch goes into STATUS.
Changing a value or claim resets the entry to Draft until it is checked again.
Apply the same process to reusable chemistry parameters and qualitative claims, with model
version, environment coverage and validation fixtures. Verification of a source is distinct
from validation of an algorithm. Reference conformers serve as test data, not runtime targets.
Keep calibration and held-out validation fixtures separate; record errors against both.
</content_verification>

<translations>
Interface languages (F20): English (source) and Simplified Chinese (`zh-Hans`). Code, content, saves
and logs keep English; a language is a table keyed by that English text, applied to each label at
layout time (`LabText`, a TextMeshPro text preprocessor), so a label's `.text` stays English.

```text
Resources/DrMoleContent/Translations/{language}-interface.json   UI, guide, rules, platform messages
Resources/DrMoleContent/Translations/{language}-content.json     element/compound names, captions,
                                                                  experiments, reactions, facts
{ language, entries[{ en, translation }] }
```

A key is a whole label, a line, the text between layout tags (`<b>`, `<size>`, `<color>`; `<sub>`/`<sup>`
stay inside the text), a `·`-separated part, or a run of whole sentences; the longest known form wins
and unknown text stays English (logged once in dev builds). Placeholders: `{0}` any tag-free text
within one sentence, itself translated (names, comma/semicolon lists); `{0:n}` a number; `{0:s}` shown
as typed (search queries); `{0:t}` one word that has its own entry (built names such as `di{0:t}`).
The loader rejects duplicate keys and translations that drop, add or retype a placeholder. Element
symbols and formulas are never translated.

AI-generated translation is accepted for every entry, including verified content, and ships without a
separate review or Draft state; it does not change the English entry's review state or sources. Edit
or add English content and its translation together: EditMode `TranslationTests` fails when any
displayed content text lacks an entry, and `GlyphCoverageTests` when a translation uses a character
outside the bundled Noto Sans SC subset (GB 2312 plus every table character; regenerate the subset
when a new character is needed). Chinese glyphs render from that font through a runtime atlas.

Layout: a label in a fixed space is boxed with `Shapes.Fit` (`FitLabel`): it takes the text size
setting up to what its box holds, then shrinks (to half at most) to fit the translated text, so
neither a longer translation nor Largest text overlaps a neighbour. A card or bubble sized to its
text measures with `LabText.PreferredSize` (TextMeshPro's `GetPreferredValues(text, …)` skips the
translation). PlayMode `LabelFitTests` visits every panel in both languages at Normal and Largest
and fails on text outside its button, off its board or over another label or button.
</translations>

<events_and_errors>
Application events after successful commits: `WorkspaceChanged(revision)`,
`SampleChanged(sampleId)`, `DiscoverySaved(entryId)`, `GuidanceStepChanged(stepId)`.
Use direct subscriptions and clean them up on teardown; no global string-message bus.

Expected errors: NotFound, InvalidGraph, StaleRevision, UnsupportedStructure, UnverifiedContent,
UnsupportedOperation, UnsupportedCapability, OutOfRange, PermissionDenied, TrackingUnavailable, SaveFailed,
CorruptSave, UnsupportedSaveVersion, Cancelled. A failed command preserves the last valid
state. Surface denial and tracking loss are recoverable statuses, not crash conditions.
</events_and_errors>

<platform_contracts>
Application-owned boundaries; implement with existing equivalents where possible.

```text
CapabilityState { availability, reason? }
Capabilities    { hands, passthrough, surfaceDetection }
HandFrame       { hand, sampleTime, spaceRevision, active, joints[] }
Joint           { id, pose, positionValid, orientationValid, positionTracked, orientationTracked }
InteractionIntent { kind, targetId?, phase, pose?, workspaceRevision, spaceRevision }
SurfaceResult   { availability, pose?, bounds?, spaceRevision, reason? }
```

`availability`: Unknown, Available, Unavailable, Denied, NotReady. A capability being available
does not mean current tracking is valid. Use stable app joint IDs, not vendor enum values.
`pose` uses ARCHITECTURE coordinates; timestamps share a documented monotonic time base.
Unsupported confidence fields remain absent; do not invent confidence from missing data.

| Boundary | Minimum contract |
| --- | --- |
| CapabilityProvider | Report capabilities and changes; distinguish unsupported, denied, not-ready and unknown. |
| HandInputAdapter | Produce normalized frames/validity; never treat inactivity as a release. |
| InteractionIntentSource | Translate valid input to app actions and Preview/Commit/Cancel; SDK callbacks never directly edit graphs. |
| PassthroughAdapter | Request presentation state and report actual state/failure; never return raw camera frames. |
| PlacementAdapter | Return normalized surface candidates when available; handle cancellation and permission denial. `ISurfaceSource`: `SurfacePlane` is world meters with a unit XZ width axis, no vendor types; `Stop` during a pending start stops once it resolves; Denied is final and `Start` never prompts again; `SpaceRevision` increments on recenter and stale cached planes are discarded. Adapters: `PicoSurfaceSource` (plane detection), `QuestSurfaceSource` (always Unavailable), Editor-only `SimulatedSurfaceSource`. |
| LifecycleAdapter | Report focus, session and reference-space changes; increment spaceRevision when mapping changes. |
| StorageAdapter | Read/write versioned bytes with explicit success/failure and app-private path ownership. `IDiscoveryStore` / `FileDiscoveryStore` (both targets): `persistentDataPath/discoveries.json`; write temp file, flush, then `File.Replace` keeping `.bak`; a newer schema leaves the service read-only; a corrupt file is moved to `discoveries.corrupt.json` and the cabinet starts empty. |

Reference-space changes cancel spatial previews. Hand/joint flags required by an action must
be valid; lost tracking cancels rather than commits. Gesture thresholds belong to tested
input profiles, not chemistry. Capability requirements/fallbacks are defined only in
INTEGRATIONS; user-facing recovery is defined in EXPERIENCE.
</platform_contracts>

<persistence_v1>
Schema v3 (`DiscoveryFile`, 2026-10-27): `schemaVersion`, `introCompleted`, `completedExperiments[]` (F10 experiment IDs), `entries[]` of `{ id, createdUtc, title,
observation, workspace{atoms[{id, element, x, y, z}], bonds[{id, a, b, order}]}, samples[{station (Chamber|StandA|StandB),
compoundId, profileId, profileVersion, temperatureK, pressurePa, model}], sourceRefs[] }`. Positions are meters
relative to the bench; each sample keeps its own model snapshot. v2 adds bond `order` (CHEM07; ionic
links carry the charge transferred, CHEM08) and the CHEM07/08 elements. v3 adds `completedExperiments`
(F10 progress, written through the same atomic replace). v1 files read with every bond single and v1/v2 files
with no completed experiments; a file newer than v3 reports NewerVersion and is never overwritten.

Discovery schema v4 / lab session v3 (G1, 2026-10-30): atom `charge`, bond `kind` (`Covalent`|`Ionic`;
ionic `order` 0) and file `ruleVersion` (`LocalStates.RuleVersion`). Older files migrate their ionic links
once on read (ids/poses kept; legacy partial assemblies keep their old charge, e.g. Mg+ with one Cl-, and
analysis reports them Unsupported until the user edits them); a newer schema or rule version is NewerVersion.
Bundled content schema 2 stores the same explicit fields; schema 1 content migrates on load.
Rule version 2 (2026-11-04): bond `kind` may also be `Coordinate` (order 1, `a` the donor, `b` the Lewis acid);
local states may have several rows per element and charge (expanded octets gated by partner element), and d-block
ions coordinate instead of forming ionic links. Rule-version-1 files read unchanged (they hold none of these); a
rule-version-2 file is NewerVersion to a rule-version-1 build.
Discovery schema v5 / lab session v4 (G3, 2026-10-31): each model may carry `stereo[{kind, atoms[4], sign}]`;
older files read as unspecified. A malformed entry marks the file corrupt; one that no longer fits its graph is dropped.
Discovery schema v6 (F12, 2026-11-07): `foundCompounds[]`, catalog compound IDs the user has built (join, ring
closure, bond order or stereo edit) or made by a reaction at least once, in order; prepared models never count.
Schema 1-5 files read as none found and are written forward as v6 on the next save. A newer or read-only file is
never overwritten; the compound still counts for the session.
Lab session v5 (F17, 2026-11-07): `bench{on, digital, x, y, z, yaw}` relative to the workspace frame. Load Lab restores
a digital bench at that pose (confirmed) before the tools; a bench that was on a detected table searches again.
Schema 1-4 sessions have no bench and follow the Workbench setting.
Lab session v6 (F17, 2026-11-07): `roomAnchor`, the headset's id for a spatial anchor at the lab's spot (frame pose
without the work-height offset); empty when none. New Lab anchors the lab where it opens; Load Lab opens in front of the
user, then moves the frame, floating tools and a digital bench rigidly to the anchor when the headset finds it; when it
does not (another room, a reset map, an erased anchor) the lab stays in front, says so, anchors the new spot and erases
the stale anchor. A late result never moves a different lab. Settings > Room and view > Forget spot erases the anchor and
clears the id from the saved lab. Schema 1-5 sessions have none.
Lab session schema 7 adds `labName` (up to 24 typed characters) and `guideCheckpoint` (a tutorial step name).
Load Lab restores a tutorial checkpoint after restoring the workspace and tools. Sessions from schema 1–6 and
unrecognized checkpoints open in Sandbox. The new-lab name and mode choice only replace the saved slot after
the player starts the lab and it saves.

The six-instrument Toolkit keeps lab-session schema 7 and all existing `ToolId` enum values and
serialized names. On load, legacy MatterMaker and ThermalChamber placements resolve to the combined
Sample chamber. If both are saved, the ThermalChamber placement takes precedence. With only a
MatterMaker placement, the owner pose is offset by the pad's local position so the pad returns to
its former saved position and yaw. New saves write the visible owner once. Guide, DiscoveryCabinet
and RecoveryTray placements remain readable. Molecule identity, sample ownership and the chemistry
save schemas retain their existing migration rules.

Behavior profiles (F05, 2026-11-07) may carry `pressure{minPa, maxPa, sourceRef, antoine[{minK, maxK, a, b, c}]}`
(liquid-vapor only; log10(P/bar) = A - B/(T/K + C)). The boiling point at pressure P is the profile's measured
transition at its reference pressure plus fit(P) - fit(reference); each fit is used at most 0.5 K beyond its stated
range and the load fails when no fit covers the range ends or the reference pressure. Water: 25-101.325 kPa (S14).
Credits (`credits.json`, schema 1, F18): generated by `tools/credits/generate_credits.py` from SOURCES.xml; every
source cited by shipped content must appear (CreditsTests).

Geometry parameters (`geometry-parameters.json`, geometry schema 1, G2 2026-10-30): `parameterVersion`,
`radiusUnit` (`pm` only), `radiusSourceRef`, `radii[{symbol, singleBond, doubleBond, tripleBond}]` (0 = not
listed; a missing order falls back to the next lower one), `associationUnit` (`illustration`), `associationLength`
and `overlapFactor` (tuning). Parameter version 2 (F06, 2026-11-03) adds required `polarBondDifference` (0.4, a
positive electronegativity difference from which the Why Lens calls a covalent bond polar) and `polaritySourceRef`
(C10). Parameter version 3 (2026-11-03) adds required `vanDerWaalsUnit` (`pm`), `vanDerWaalsRadii[{symbol, radius}]` for
H/N/O/F and `vanDerWaalsSourceRef` (C12), and `hydrogenBondMinAngle` (110 degrees) with `hydrogenBondSourceRef` (C13):
a hydrogen-bond hint needs H...acceptor below the radius sum and donor-H...acceptor at least that angle. Every buildable element needs exactly one row with a positive single-bond radius;
anything else fails the content load. Saved poses are only a warm start: geometry is re-solved on load, so saves
do not record the parameter version.

Lab session (`lab-session.json`, `LabSessionRecord` schema v2, same bond `order` change, F12 subset): `schemaVersion`, `savedUtc`,
`experiment` (one entry in the discovery shape above, id `session`, validated the same way before Load Lab
restores it) and `tools[{tool (ToolId name), x, y, z, yaw}]` relative to the workspace frame. One slot,
auto-saved every 10 s while a lab runs, on pause/focus loss/quit and on Main menu; a write whose content
(ignoring `savedUtc`) matches the last one is skipped. Same atomic replace and `.bak` as discoveries.
Settings live in PlayerPrefs (`drmole.workbench`, `drmole.lefthanded`, `drmole.intro`, `drmole.namelabels`, `drmole.volume`;
2026-11-07 adds `drmole.effectsvolume`, `drmole.ambiencevolume`, `drmole.muted`, `drmole.haptics`, `drmole.celebrations`,
`drmole.virtuallab`, `drmole.workheight`; F15/F17 add `drmole.captionsize` (0-2: 1x, 1.25x, 1.5x guide captions),
`drmole.occlusion` (default on) and `drmole.rememberspot` (default on); 2026-11-22 adds `drmole.musicvolume`
(0-1 in 10% steps, default 0.8)).
Store versioned JSON in app-private persistent storage via the storage adapter
[A01](SOURCES.xml). Use serializable data records compatible with the actual runtime;
do not serialize engine objects or assume framework-specific dictionary/polymorphism support.
Validate schema, finite numbers, IDs, graph rules,
catalog/profile compatibility, and source references before restoring.

Write a temporary file, flush/close, then replace the current file while retaining a
last-known-good backup; verify replacement behavior on Android. Corrupt/newer schemas
must not be overwritten silently. Restore through a validated session transaction,
reconstructing runtime objects and resolving transforms relative to the newly placed bench.
Atom IDs stay unique across restored models. Do not serialize live SDK objects or credentials.
The schema is vendor-neutral; automatic transfer of saves between headsets is not implemented.
Test the same fixture through both storage adapters; a shared schema is not sync. A future
transfer/sync feature must define conflict handling and consent without weakening offline storage.
</persistence_v1>

<full_product_extensions>
Required design/implementation work, not claims about available methods or a migration already run:

| Area | Required contract and acceptance |
| --- | --- |
| Generative chemistry | Implement CHEMISTRY G1-G4 and the contracts above. Version local rules, parameters, graph identity and profiles; preserve legacy models. Geometry works without recognition; catalog entries require no molecule-specific solver code. Every shipped parameter/reference definition passes verification and the model passes separate validation. |
| Conditions and reactions | Add pressure control with explicit envelopes and apparatus constraints. Reactions use authored reactant/product mappings, atom/charge conservation and separate identities/events; do not mutate an old sample by editing its source model. Unsupported operations preserve state. Authored reactions first slice implemented 2026-10-28 (see below); pressure not started. |
| Experiment library | Deferred to a later version (FEATURES F10). Implemented first slice 2026-10-27 (see below) is retained; keep its schema readable but add no new lesson contracts for release. |
| Collection | Page/search/rename/delete discoveries without a six-entry ceiling. Confirm deletion, never silently replace entries, report resource limits, and preserve existing entries during migration. |
| Session/settings/progress | Versioned settings and recoverable sandbox workspace/session snapshots distinct from named discoveries. Save atomically, define checkpoint/resume semantics and test interruption and low-storage failures. |
| Spatial/mode state | MR/VR/input changes cancel pending previews while preserving chemistry and progress. Anchors remain adapter-owned, with reset/forget and localization failure; manual placement always works. |
| Presentation/accessibility | Shared settings/events for captions, text size, reach, reduced motion, hint level and audio; no domain dependence on visual/audio assets. |

F10 first slice (2026-10-27). Content: `lab-content.json` `experiments[]` of `{ id, title, question,
prerequisites[], challenge, objectives[{ id, kind, compounds[], phase?, text, hints[3] }], explanation,
sourceRefs[], reviewState, verifiedBy, verifiedUtc }`. `ContentLoader` rejects missing/duplicate experiment or
objective IDs, unknown compounds or prerequisites, objectives without text, a `phase` on anything but Sample,
and any hint count other than three. Draft experiments appear in `DraftEntries()`, so release builds refuse them.
Objective kinds (`ObjectiveKind`), each met only by committed events: Build (every listed compound recognized
among workspace models at once), Sample (a sample of each listed compound, in `phase` when given), Compare (samples
of all listed compounds at once), Lens (Why Lens used while the listed sample exists) and Save (a discovery saved
while the objective is current). `ExperimentRunner` (`Assets/DrMole/Application/Experiments.cs`) keeps the
workspace and samples on Start, so satisfied state objectives pass at once; Lens and Save never count earlier
events. Prerequisites only suggest an order. Completion calls `DiscoveryService.MarkExperimentCompleted`; a
refused or failed write is reported (`ProgressProblem`) and the card stays unmarked. A running experiment is not
part of `lab-session.json`: Load Lab, Replay intro and Main menu end it.

F11 first slice (2026-10-28). Content: `lab-content.json` `reactions[]` of `{ id, title, reactants[{ compound,
count }], products[{ compound, count }], explanation, sourceRefs[], reviewState, verifiedBy, verifiedUtc }`.
`ContentLoader` rejects missing/duplicate IDs, unknown compounds, counts below 1, empty sides, no sourceRefs,
and any reaction whose atoms of each element or total ion charge differ between sides (`ReactionLedger.Balanced`,
counted from the catalog graphs). Draft reactions appear in `DraftEntries()` as `reaction:<id>`.
`GraphCommand.Replace(removeAtomIds, addModels)` removes atoms and adds product graphs in one revision
(all-or-nothing, so one Undo restores the reactants; `EditResult.IdMaps` gives one id map per product).
`ReactionService` (`Assets/DrMole/Application/Reactions.cs`) matches exactly each reactant's count among
recognized candidate models (extras untouched), applies one Replace and raises `ReactionRun`; a shortfall
changes nothing and names what is missing. Samples are independent and never edited. Objective kind React
(`reaction` field, required and only on React) completes only on a run of that reaction while it is current.

Update concrete types, serialization schema, errors, migrations and fixtures with each feature.
Load v1 saves without silent data loss; unsupported newer schemas remain protected. Storage
failures must never report a successful save or erase the last known good state. No placeholder
schema or speculative service is necessary merely to document the expanded scope.
</full_product_extensions>
