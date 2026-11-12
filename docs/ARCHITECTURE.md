# Runtime architecture

<summary>
Shared chemistry/application core, shared interaction intent, and thin runtime/platform
adapters. PICO is primary; Quest uses the same product logic with its own build profile.
This is a logical architecture, not a mandated engine, language, or repository migration.
CHEMISTRY defines the planned generative model: domain chemistry drives geometry and connection
assistance; catalog recognition independently supplies identity, verified facts and validation.
</summary>

<dependency_direction>
`Presentation / runtime adapters → application services → domain`

Domain and application contracts contain no engine, OpenXR, PICO, or Meta types.
Adapters implement external-boundary contracts; one composition root selects the target's
providers. Reuse a common OpenXR adapter where supported, but keep vendor extensions and
packaging isolated. Dependency injection can be ordinary construction; no new framework,
backend, distributed event bus, or ECS migration is required.
</dependency_direction>

<modules>

| Module | Responsibility | State it owns |
| --- | --- | --- |
| Domain | GraphEditor/validation, connected components, local chemistry analysis, geometry relaxation, catalog matching, property-profile evaluation | Immutable graph/material values; bounded solver working buffers with no engine types |
| Application | Coordinate graph edits, geometry scheduling, SampleService, DiscoveryService, GuideFlow, sandbox session/settings | Revision-keyed analysis/geometry, sample identities, collection and session state |
| Interaction | Normalize selection, preview, commit/cancel from available hand input | Transient gesture/target state; no chemistry writes |
| Platform/Common | Reusable XR/session integration where supported | Normalized frames, capability/lifecycle state |
| Platform/Pico or Platform/Quest | Target-only extension, permission, surface and distribution integration | Runtime handles/status, never chemical truth |
| Storage | Versioned local saves and recovery | App-private files, not vendor objects |
| Presentation | Models, controls, lens, cabinet, guide, feedback | Root poses, display interpolation and cosmetic previews; one transform owner |
| Content | Local-state/geometry parameters; catalog identity graphs, reference conformers, verified profiles/text | Versioned read-only definitions; catalog poses never drive live relaxation |

</modules>

<layout>
Logical grouping only; map to existing directories and CLI targets, not gratuitous moves.

```text
src/{domain,application,interaction,presentation}/
src/platform/{common,pico,quest}/
src/storage/
content/{elements,compounds,experiments,guidance}/
build/targets/{pico,quest}/           # source profiles; actual paths owned by existing CLI
tests/{unit,integration,platform}/
artifacts/{pico,quest}/              # ignored generated builds, logs, reports
```

Unity mapping (created 2026-10-20): `Assets/DrMole/` with one asmdef per
module so references enforce dependency direction.

| Logical | Unity path | Notes |
| --- | --- | --- |
| domain, application | `Assets/DrMole/Domain/`, `Assets/DrMole/Application/` | asmdef `noEngineReferences: true`; plain C# |
| interaction | `Assets/DrMole/Interaction/` | Intent state machine; refs Application only |
| platform/common | `Assets/DrMole/Platform/Common/` | XRI 3.4 + XR Hands adapters shared by PICO loader and OpenXR |
| platform/pico, platform/quest | `Assets/DrMole/Platform/Pico/`, `Assets/DrMole/Platform/Quest/` | Passthrough, placement, capability specifics only |
| presentation, storage | `Assets/DrMole/Presentation/`, `Assets/DrMole/Storage/` | Local discovery storage implemented in S3; full collection/session extensions planned |
| content | `Assets/DrMole/Content/` | JSON TextAssets; `Translations.cs` loads the F20 language tables (`Resources/DrMoleContent/Translations/`) and translates label text, applied to every TextMeshPro label by `Presentation/LabText.cs` (CONTRACTS `<translations>`) |
| tests | `Assets/DrMole/Tests/EditMode/` | Unity Test Framework |
| build targets | `Assets/Editor/Build/ProjectBuilder.cs`, `Assets/Settings/Build Profiles/` | Existing |

Composition root: one bootstrap component in `Assets/Scenes/LabMain.unity`, reusing the existing
XR Origin rig and hand interactors.

Use the existing language, asset pipeline, dependency locks, and runtime host. One app root,
one active XR session/provider path, one movable lab root. Do not initialize two competing
SDK rigs or loaders. If the repository uses an engine, keep its native asset IDs and build
integration; the custom CLI remains the workflow entry point.
</layout>

<platform_boundary>
The composition root chooses a build target; capability checks determine runtime features.
Do not scatter headset-name branches through product code. Vendor-free contracts normalize
coordinates, timestamps, joint validity and lifecycle before shared interaction sees them.

Only include dependencies/manifests required by the selected profile. A shared standard or
extension supported by both targets is reusable; an extension's vendor prefix alone is not
a reason to duplicate it. Quest must not require PICO-only startup services, and vice versa.
Optional scene detection resolves to manual placement. Missing essential hands/passthrough
uses the INTEGRATIONS capability policy. Mode/input changes are explicit and preserve work;
MR, VR and controller paths must not falsely claim hands or passthrough compliance.
</platform_boundary>

<state_and_flow>
Target flow: Boot → CapabilityCheck → Mode/ComfortSetup → Placement → Home/Resume →
Sandbox ↔ DiscoveryCollection. First use offers skippable interaction hints within the sandbox;
returning users can resume or explore directly. Pause, settings, help and recovery are available
throughout. Implemented today: Boot → start screen (New Lab / Load Lab / Settings) → Guided
(`GuideFlow.Begin(true)`) or Sandbox; Main menu returns to the start screen (`GuideFlow.Suspend`).
The rest of the target flow is not implemented evidence. MR/VR transitions preserve application state and cancel transient spatial previews.

Input adapter → shared intent preview → GraphEditor validation → atomic commit → feedback.
Disconnected components remain in the workspace. Samples retain independent model snapshots;
later construction edits cannot alter them. GuideFlow advances from committed application
events, not guessed poses or timers. Content loads into immutable definitions; recognition
uses atom labels/connectivity, not insertion order or rendered coordinates.

Planned CHEM11 flow: committed graph/state revision → local chemistry analysis → bounded
geometry relaxation → view interpolation. In parallel logically (not necessarily on a worker),
recognition → name/facts. Neither branch depends on the other's success. Sample creation still
requires recognition and a verified compatible property profile; free construction does not.

Current code (2026-10-30): G1 replaced fixed ceilings and link-derived ionic charge with explicit
charge, bond kind and `Domain/Chemistry.cs` local-state analysis. G2 added `Domain/Geometry.cs`
(`GeometrySolver`) with parameters from `geometry-parameters.json` via `ContentLoader`;
`WorkspacePresenter.RelaxModels` slices it per frame, only components whose identity/connectivity
changed are re-solved, and recognition no longer moves atoms. G3 added `Domain/Stereo.cs` (specified stereo on
the graph, held by the solver) and cradle ring closure/bond removal; recognition compares specified stereo. Still differs: local states are a code table;
cis/trans-but-2-ene are the only stereo-specific entries; G4 tuning has not shipped.
</state_and_flow>

<rendering_and_physics>
Pool model views; use one transform owner per held connected model. Physics assists placement,
not chemical validity or bond breaking. Topology edits rebuild only affected interaction groups.
Finish the Why Lens with a local mask/stencil or bounded secondary representation; ship
an implementation verified for both eyes on target hardware. Do not assume a second scene
camera or engine-specific shader feature is portable. Pool/instance representative particles;
sample and lens consume the same behavior state. Inspection copies never add inventory.
The domain minimizer computes qualitative molecular geometry, independent of Unity rigidbody
physics. Whole-model grabs move a root pose; active deformation constrains selected atoms.
Keep pull-to-detach presentation separate from relaxation so two systems cannot fight for the
same atom pose. Cosmetic strain never becomes chemical energy or a topology mutation.
Cache by graph/state/model version; process dirty components, sleep converged ones and enforce
the scheduling/failure policy in CHEMISTRY. Start in the existing execution context; additional
workers or a new simulation framework require measured need, not anticipated scale.
</rendering_and_physics>

<coordinates_and_persistence>
App spatial contract: meters, right-handed, +Y up, forward -Z; quaternion order x/y/z/w.
Adapters convert engine/runtime coordinates and scale exactly once. Molecular geometry has
separate explicit units and display scale. Save layout relative to the lab root; replace
runtime space/anchor handles with logical poses. Current behavior re-places the bench each
launch. F17 adds persistent placement through platform adapters where supported, with explicit
consent, forget/reset, stale-room detection and a manual fallback. Save logical content separately
from platform anchor identifiers; failed localization must never discard discoveries.

Focus loss, recenter, restore and session changes invalidate previews. Rebase/invalidate
spatial input consistently; never let an origin jump become a bond edit. Save completed
discoveries immediately. Shutdown alone is not a save strategy. Storage failure keeps work
usable and visibly unsaved. CONTRACTS owns schema/transaction details.
</coordinates_and_persistence>

<full_product_evolution>
Extend the existing modules for F11-F18 (F10 lessons deferred); do not create a second application or duplicate chemistry
per mode/target. Content owns verified local parameters, catalog references, property profiles,
overlays and authored transformations; domain algorithms generate molecular geometry.
Application owns sandbox state, collection operations and
recoverable sessions. Presentation owns the lab environment, Dr. Mole, audio, menus and accessibility
views. Platform adapters own capability-specific occlusion, anchors and input integration.

Add concrete contracts alongside each feature and migration, with tests before replacing an
existing rule set or schema. Rendering, physics and optional services never decide chemical truth.
A broader catalog, sandbox tools and polish are required delivery work, not speculative scaffolding.
</full_product_evolution>
