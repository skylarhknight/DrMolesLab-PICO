# Internal API and data contracts

<summary>
Proposed application-owned contracts, not existing SDK methods or implemented code.
Keep graph edits atomic, recognition topology-based, samples immutable in identity, and
saved discoveries versioned. Engine and vendor APIs belong only in adapters; selection is
owned by INTEGRATIONS.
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
```

`element` supports only the F02 active set; `order` is 1 for the baseline.
`reviewState`: Draft or Reviewed. Only Reviewed profiles enable experiments.
`Recognition.status`: Incomplete, Recognized, or Unsupported. None is a stability estimate.
Units: K and Pa internally; convert to °C only for display. Conformer units must be explicit.
Facts distinguish sourced measurements from authored illustration parameters.
</types>

<operations>
Signatures name proposed services. Implement the smallest concrete types that satisfy them.

| Operation | Result and behavior |
| --- | --- |
| GraphEditor.Apply(command, expectedRevision) | EditResult: new workspace or typed failure. Commands: AddAtom, RemoveAtom, AddBond, RemoveBond, AddModel, Undo, Reset. |
| CompoundCatalog.Recognize(model) | Recognition plus mapping from runtime atom IDs to catalog atom IDs. Graph-isomorphic copies match regardless of order or pose. |
| SampleService.Create(model, presetId) | New independent SampleSnapshot only for a recognized model and reviewed compatible profile. |
| SampleService.SetTemperature(sampleId, temperatureK) | Updated conditions/behavior, or UnsupportedOperation/OutOfRange. Does not edit model topology. |
| DiscoveryService.Save(entry) | SaveResult with entry ID or typed failure. No false success toast. |
| DiscoveryService.Load(entryId) | Validated entry or typed failure; never partially replace the active session. |
| PlacementAdapter.ResolveSurface(cancel) | Asynchronous SurfaceResult with pose/bounds/status; unsupported or denied resolves to manual placement. |

</operations>

<mutation_rules>
GraphEditor rejects self-bonds, duplicate bonds, missing endpoints, and edits beyond CHEM01's
restricted connection rules. RemoveAtom also removes incident bonds in the same transaction.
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

<events_and_errors>
Application events after successful commits: `WorkspaceChanged(revision)`,
`SampleChanged(sampleId)`, `DiscoverySaved(entryId)`, `GuidanceStepChanged(stepId)`.
Use direct subscriptions and clean them up on teardown; no global string-message bus.

Expected errors: NotFound, InvalidGraph, StaleRevision, UnsupportedStructure, UnreviewedContent,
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
| PlacementAdapter | Return normalized surface candidates when available; handle cancellation and permission denial. |
| LifecycleAdapter | Report focus, session and reference-space changes; increment spaceRevision when mapping changes. |
| StorageAdapter | Read/write versioned bytes with explicit success/failure and app-private path ownership. |

Reference-space changes cancel spatial previews. Hand/joint flags required by an action must
be valid; lost tracking cancels rather than commits. Gesture thresholds belong to tested
input profiles, not chemistry. Capability requirements/fallbacks are defined only in
INTEGRATIONS; user-facing recovery is defined in EXPERIENCE.
</platform_contracts>

<persistence_v1>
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
The schema is vendor-neutral; automatic transfer of saves between headsets is not implemented
or required. Test the same fixture through both storage adapters; a shared schema is not sync.
</persistence_v1>
