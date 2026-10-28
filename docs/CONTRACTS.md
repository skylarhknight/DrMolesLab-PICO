# Internal API and data contracts

<summary>
Application-owned contracts with current implementation notes and explicit full-product
extensions; proposed signatures are not SDK methods. Keep graph edits atomic, recognition
topology-based with explicit stereochemical identity where supported, samples immutable in
identity, and saved discoveries versioned. Engine and vendor APIs belong only in adapters;
selection is owned by INTEGRATIONS.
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

Current implementation: `element` is H/C/O (CHEM01) plus the CHEM06 nonmetals N, F, Si, P, S, Cl, Se, Br, I, B, appended to the enum so saved numbers keep their meaning, and `order` is 1. These are schema/rule-set
constraints of existing code, not the release catalog ceiling. F02/F03/F07/F11 require explicit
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

<operations>
Signatures name application services. Extend concrete types to satisfy the full feature
contracts; current operations below are not an exhaustive ceiling on supported functionality.

| Operation | Result and behavior |
| --- | --- |
| GraphEditor.Apply(command, expectedRevision) | EditResult: new workspace or typed failure. Commands: AddAtom, RemoveAtom, AddBond, RemoveBond, AddModel, Restore, Undo, Reset. Restore replaces the whole workspace with a validated saved graph in one revision (fresh IDs, undoable). |
| CompoundCatalog.Recognize(model) | Recognition plus mapping from runtime atom IDs to catalog atom IDs. Graph-isomorphic copies match regardless of order or pose. |
| SampleService.Create(model, presetId) | New independent SampleSnapshot only for a recognized model and a compatible profile allowed by the build mode (Verified in release). |
| SampleService.SetTemperature(sampleId, temperatureK) | Updated conditions/behavior, or UnsupportedOperation/OutOfRange. Does not edit model topology. |
| DiscoveryService.Save(entry) | SaveResult with entry ID or typed failure. No false success toast. |
| DiscoveryService.Load(entryId) | Validated entry or typed failure; never partially replace the active session. Implemented (F08, 2026-10-22) in `Assets/DrMole/Application/Discovery.cs`: Save validates first and raises `DiscoverySaved` only after the store write succeeds; current capacity 6, replacing the oldest needs explicit confirmation. F08 replaces that product limit with a paged collection and explicit capacity/storage errors; never evict entries silently. The cabinet rebuilds samples first, then applies `GraphCommand.Restore`, and rolls the samples back if either step fails. |
| PlacementAdapter.ResolveSurface(cancel) | Asynchronous SurfaceResult with pose/bounds/status; unsupported or denied resolves to manual placement. Implemented (F01, 2026-10-21) as polled `ISurfaceSource` (`Assets/DrMole/Application/Placement.cs`): `Start`/`Stop` replace `cancel`, `State` + `Planes` replace SurfaceResult, and `SurfacePicker.TryPick` chooses the reachable table. |

</operations>

<mutation_rules>
GraphEditor rejects self-bonds, duplicate bonds, missing endpoints, and edits beyond the
model's verified rule set. Existing H/C/O graphs retain CHEM01's restricted connection rules; CHEM06 adds limits only for new elements. RemoveAtom also removes incident bonds in the same transaction.
Incomplete models are allowed; structural validity is separate from catalog recognition.
Joining preserves existing IDs. Cutting splits connectivity without destroying atoms.
AddModel loads an in-app preset, validates its graph, and remaps IDs to avoid collisions;
it is not an arbitrary-file import feature.
Undo restores prior content but increments revision; old previews remain stale.

Only one commit changes a workspace revision. Expected-revision mismatch leaves state
unchanged. One application execution context serializes GraphEditor commands; poses can update
independently. Marshal asynchronous adapter callbacks into that context. Recognition
recomputes after topology changes, not every rendered frame.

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
source: general wikis, forums, AI-generated text, vendor marketing.

For each Fact or claim: open the cited source, confirm the value, unit and conditions match,
and register the source in `docs/SOURCES.xml` with a check date. Numeric values match the
source within its stated precision. Where reliable sources disagree, use the most authoritative
one and note the spread. Teaching text must not claim more than its source supports (CHEM03-05).
Record `verifiedBy`, `verifiedUtc` and the source IDs on the content entry. If anything fails
to match, the entry stays Draft and the mismatch goes into STATUS.
Changing a value or claim resets the entry to Draft until it is checked again.
</content_verification>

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

Lab session (`lab-session.json`, `LabSessionRecord` schema v2, same bond `order` change, F12 subset): `schemaVersion`, `savedUtc`,
`experiment` (one entry in the discovery shape above, id `session`, validated the same way before Load Lab
restores it) and `tools[{tool (ToolId name), x, y, z, yaw}]` relative to the workspace frame. One slot,
auto-saved every 10 s while a lab runs, on pause/focus loss/quit and on Main menu; a write whose content
(ignoring `savedUtc`) matches the last one is skipped. Same atomic replace and `.bak` as discoveries.
Settings live in PlayerPrefs (`drmole.workbench`, `drmole.lefthanded`, `drmole.intro`, `drmole.namelabels`, `drmole.volume`).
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
| Expanded chemistry | Version each rule set, graph identity and behavior profile. Specify supported elements/bond orders/charge/stereochemistry and recognition equivalence; legacy H/C/O fixtures must retain their meaning. Every shipped definition passes content verification. |
| Conditions and reactions | Add pressure control with explicit envelopes and apparatus constraints. Reactions use authored reactant/product mappings, atom/charge conservation and separate identities/events; do not mutate an old sample by editing its source model. Unsupported operations preserve state. Authored reactions first slice implemented 2026-10-28 (see below); pressure not started. |
| Experiment library | Stable experiment/objective IDs, prerequisites, permitted controls, verified claims, hint/replay state and completion from committed events. Progress must not lock sandbox access. Implemented first slice 2026-10-27 (see below). |
| Collection | Page/search/rename/delete discoveries without a six-entry ceiling. Confirm deletion, never silently replace entries, report resource limits, and preserve existing entries during migration. |
| Session/settings/progress | Versioned settings, lesson progress and recoverable workspace/session snapshots distinct from named discoveries. Save atomically, define checkpoint/resume semantics and test interruption and low-storage failures. |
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
