# Runtime architecture

<summary>
Shared chemistry/application core, shared interaction intent, and thin runtime/platform
adapters. PICO is primary; Quest uses the same product logic with its own build profile.
This is a logical architecture, not a mandated engine, language, or repository migration.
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
| Domain | Graph validation, connected components, curated matching, behavior evaluation | Immutable graph/material values |
| Application | GraphEditor, SampleService, DiscoveryService, GuideFlow | Revision, sample identities, notebook operations, progression |
| Interaction | Normalize selection, preview, commit/cancel from available hand input | Transient gesture/target state; no chemistry writes |
| Platform/Common | Reusable XR/session integration where supported | Normalized frames, capability/lifecycle state |
| Platform/Pico or Platform/Quest | Target-only extension, permission, surface and distribution integration | Runtime handles/status, never chemical truth |
| Storage | Versioned local saves and recovery | App-private files, not vendor objects |
| Presentation | Models, controls, lens, cabinet, guide, feedback | View transforms and previews |
| Content | Source-verified graphs, geometry, profiles, sourced text | Read-only definitions |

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
| presentation, storage | `Assets/DrMole/Presentation/`, `Assets/DrMole/Storage/` | Storage starts in S3 |
| content | `Assets/DrMole/Content/` | JSON TextAssets |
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
uses the INTEGRATIONS capability policy, not a false success or automatic controller mode.
</platform_boundary>

<state_and_flow>
Boot → CapabilityCheck → Placement → Guided → Sandbox. Unsupported/recovery states preserve
session data and explain unavailable features. Returning users can skip the replayable intro.

Input adapter → shared intent preview → GraphEditor validation → atomic commit → feedback.
Disconnected components remain in the workspace. Samples retain independent model snapshots;
later construction edits cannot alter them. GuideFlow advances from committed application
events, not guessed poses or timers. Content loads into immutable definitions; recognition
uses atom labels/connectivity, not insertion order or rendered coordinates.
</state_and_flow>

<rendering_and_physics>
Pool model views; use one transform owner per held connected model. Physics assists placement,
not chemical validity or bond breaking. Topology edits rebuild only affected interaction groups.
Prototype the Why Lens with a local mask/stencil or bounded secondary representation; select
an implementation verified for both eyes on target hardware. Do not assume a second scene
camera or engine-specific shader feature is portable. Pool/instance representative particles;
sample and lens consume the same behavior state. Inspection copies never add inventory.
</rendering_and_physics>

<coordinates_and_persistence>
App spatial contract: meters, right-handed, +Y up, forward -Z; quaternion order x/y/z/w.
Adapters convert engine/runtime coordinates and scale exactly once. Molecular geometry has
separate explicit units and display scale. Save layout relative to the lab root; replace
runtime space/anchor handles with logical poses. Re-place the bench each launch; persistent
room anchors are outside baseline scope.

Focus loss, recenter, restore and session changes invalidate previews. Rebase/invalidate
spatial input consistently; never let an origin jump become a bond edit. Save completed
discoveries immediately. Shutdown alone is not a save strategy. Storage failure keeps work
usable and visibly unsaved. CONTRACTS owns schema/transaction details.
</coordinates_and_persistence>
