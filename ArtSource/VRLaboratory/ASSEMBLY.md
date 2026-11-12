# Unity assembly of the VR laboratory

Unity 6000.3.25f1 packages the 6.4 × 6.4 × 3 m laboratory as an inactive `Resources/VRLaboratoryRoom` prefab. The player enters at `(0, 0, 0)` facing the fume hood along `+Z`. The XR Origin supplies the floor reference. On first VR entry, `LabMain` loads the room, aligns it to the workspace and brings the existing digital workbench within reach. Its floating 0.90 × 0.50 m enamel surface reuses the approved F07 mesh. The worktop follows the full movement range of the gameplay bench, with matching side pods and a rear ledge inside the furnished area. The game supplies the tools, guide and chemistry objects. [Room design](DESIGN.md) · [Asset register](ASSETS.md) · [FBX exports](UnityExport/README.md)

## Rebuild the room

Run these commands from the repository root with the project open in Unity and Play Mode stopped. `unity command` sends C# to that connected Editor. The **DrMole → VR Laboratory** menu exposes the same import and bake operations.

Import and validate the 62 component assets. The recorded import used these caller and skill flags.

```sh
unity command --project-path . --caller plugin --skill unity-feature-implementation --json eval -- 'DrMole.Editor.VRLaboratoryAssetBuilder.Build();'
```

**Build component assets** copies the 59 static FBXs, three researcher FBXs and four source textures into `Assets/DrMole/Art/VRLaboratory`. The importer checks source hashes, orientation, dimensions, linear vertex colors, material bindings and rigs. The 59 static meshes have secondary lightmap UVs. The character manifest defines the clip boundaries for each of the three skinned meshes. [Import report](../../artifacts/vr-laboratory/asset-import-validation.json)

Save open scenes, then start **Begin isolated lighting bake**.

```sh
unity command --project-path . --json eval -- 'DrMole.Editor.VRLaboratoryBake.BeginBake();'
```

The builder constructs `Assets/DrMole/Art/VRLaboratory/Scenes/LaboratoryAuthoring.unity`, combines static geometry by room zone and material, and starts the Progressive CPU lightmapper. The placement report records component IDs, fitted module scales and room poses. The floating worktop adds one placed F07 to the original 202 logical placements. Keep the authoring scene open while the bake runs. [Layout report](../../artifacts/vr-laboratory/layout-validation.json)

When `UnityEditor.Lightmapping.isRunning` becomes `false`, run **Finish lighting bake and save room**.

```sh
unity command --project-path . --json eval -- 'DrMole.Editor.VRLaboratoryBake.FinishBake();'
```

The builder checks the completed bake, binds static lightmaps and sampled probe lighting, saves `Assets/DrMole/Resources/VRLaboratoryRoom.prefab`, and restores the previous scene setup. **Cancel bake and restore scenes** (`CancelBakeAndRestore()`) handles cancellation. `LabMain` is the first enabled build scene. The authoring scene supplies the lightmap shader variants used by the player. [Bake report](../../artifacts/vr-laboratory/bake-validation.json)

## Review the running scene

To reproduce the ten-image review, set the capture flag and start the PlayMode assembly suite in the same connected Editor. Poll `test_status` until the run completes.

```sh
unity command --project-path . --json eval -- 'UnityEditor.SessionState.SetString("DrMole.VRLabReviewDirectory", "artifacts/floating-workbench/review"); UnityEditor.SessionState.SetBool("DrMole.CaptureVRLaboratory", true);'
unity command --project-path . --json run_tests -- --mode playmode --filter_type assembly --filter DrMole.Tests --async_tests true
unity command --project-path . --json test_status
```

The capture hook runs in `DrMole.Tests.VRLaboratoryTests.PackagedRoom_HasApprovedFamiliesResearchersAndBoundedGeometry`. After setting the flag, the PlayMode Test Runner can also run this case individually.

The test consumes the flag and enters the real `LabMain` twice with representative device-origin poses. It translates and rotates the tracking floor, sets eye height on the camera offset, opens a new VR lab, confirms the digital bench and rests the construction cradle and thermal chamber on its surface through the toolkit. Each posture invokes **Capture running room** (`DrMole.Editor.VRLaboratoryReview.CaptureRuntimeViews()`). The flag, rig transforms and isolated test preferences are restored or cleared after the run. The menu action is also available for inspecting the current posture in an already running VR lab.

| Player posture | Eye above room floor | Workbench top above floor | Workbench center ahead of player |
| --- | ---: | ---: | ---: |
| Standing | 1.65 m | 1.27 m | 0.50 m |
| Seated | 1.20 m | 0.82 m | 0.50 m |

Both postures check visibility of the floating enamel top, its alignment with the gameplay resting plane, concealment of the original legs and tabletop, and confirmed tool placement. Forward views and closeups use the actual player eye and bench transforms. The overview uses a camera 1.75 m behind the entry to include the whole bench and both front researchers. [Measured camera and bench poses](../../artifacts/floating-workbench/review/capture.json)

| Captures | Subject |
| --- | --- |
| [01](../../artifacts/floating-workbench/review/01-standing-forward.png), [02](../../artifacts/floating-workbench/review/02-seated-forward.png) | Standing and seated forward views |
| [03](../../artifacts/floating-workbench/review/03-left-researcher.png), [04](../../artifacts/floating-workbench/review/04-right-researcher.png), [05](../../artifacts/floating-workbench/review/05-rear-researcher.png) | Raccoon measurement, rabbit centrifuge and hedgehog filtration stations |
| [06](../../artifacts/floating-workbench/review/06-wash-and-entry.png), [07](../../artifacts/floating-workbench/review/07-ceiling.png) | Wash bay and rear entry, then ceiling fixtures |
| [08](../../artifacts/floating-workbench/review/08-workbench.png), [10](../../artifacts/floating-workbench/review/10-seated-workbench.png) | Standing and seated workbench closeups |
| [09](../../artifacts/floating-workbench/review/09-laboratory-overview.png) | Overview of the player bench, front researchers and fume hood |

## Researcher performances

| Station | Chemistry work | Idle gestures | Rare event |
| --- | --- | --- | --- |
| Raccoon at the analytical balance | Weighs a sample, writes a result in a notebook | Adjusts goggles, puts a paw to its chin to think | A flask rises off the counter. The raccoon hops, catches it and lowers it. |
| Rabbit at the centrifuge | Pipettes into a beaker, shakes a capped sample tube | Cocks one ear to listen, raises both paws to stretch | — |
| Hedgehog at the filtration bench | Stirs a flask with a rod, leans in to inspect the flask | Nods off, scratches its head | Colored foam wells over the rim. The hedgehog reaches around the flask as the foam subsides. |

Each researcher shuffles its four regular clips and performs one to three cycles before changing activity. The next clip blends in over 0.4 seconds. Matching poses at both ends of each clip let a hand release a tool before the next activity starts. A shared timer waits 75–150 seconds of active lab time before an event can start at a visible station's next handoff. The rabbit can keep working through either event. Offscreen regular motions stop sampling. Reduced motion, loss of focus and pause return the rigs and tools to their working poses.

The editable Blender rigs are under `UnityExport/Critters`. [Authored pose beats](../../tools/art/vr_lab_critter_motion.py) · [In-game clip selection and blending](../../Assets/DrMole/Presentation/ResearcherPerformance.cs) · [Station props](../../Assets/DrMole/Presentation/ResearcherStationProps.cs)

When updating these three FBXs in an existing lab, run the character-only import and then rebuild the room with the two bake commands above. The importer checks the animated bounds and preserves the existing character asset IDs. [Character import report](../../artifacts/researcher-animations/researcher-import-validation.json)

```sh
unity command --project-path . --caller plugin --skill unity-feature-implementation --json eval -- 'DrMole.Editor.VRLaboratoryAssetBuilder.BuildResearcherPerformers();'
```

To capture all the imported performances from the running lab, run these commands with the Editor connected. The test also exercises the ordinary shuffle and rare-event cooldown.

```sh
unity command --project-path . --json eval -- 'UnityEditor.SessionState.SetBool("DrMole.CaptureResearchers", true);'
unity command --project-path . --json run_tests -- --mode playmode --filter DrMole.Tests.VRLaboratoryTests.Researchers_SelectVariedRoutinesBlendAndRespectSharedEventCooldown --async_tests true
```

The review camera samples the shipped clips and their props at 24 fps. It evaluates the live
skin for each recorded pose so that multiple samples made during one Editor update can be
reviewed frame by frame. The side-by-side reel shows excerpts of the regular routines and both
complete rare events. [Station reel](../../artifacts/researcher-animations/review/researcher-performances.mp4) · [Pose sheet](../../artifacts/researcher-animations/review/researcher-poses.jpg)

## Rendering and verification

| Measured in Unity | Final room |
| --- | ---: |
| Approved source families / logical instances / placed components | 49 / 203 / 227 |
| Placed static and skinned triangles | 50,112 of 90,000 |
| Static batches / total renderers / material slots | 14 / 33 / 33, within the 60-slot limit |
| Non-directional lightmaps | Two 512 × 512 atlases bound to 14 static renderers |
| Baked light probes / sampled renderer bindings | 52 / 14 |
| Conservative texture and lightmap estimate including mipmaps | 9.68 MiB of 32 MiB |
| Dust particle cap | 24 across two window volumes |

The window backdrop and three character textures supply the four base-color maps. Opaque furnishings use shared vertex colors. The fume-hood sash, crystal jar and analytical balance have separate glass geometry. The opaque room shader applies a small distance tint, and the window volumes contain 4–8 mm dust particles. Reduced motion, focus loss and pause stop the ambient movement. The game restores its previous lighting on return to MR. [Runtime room tests](../../Assets/DrMole/Tests/PlayMode/VRLaboratoryTests.cs)

For a repeatable room regression run, use the repository CLI from the project root with the Editor closed.

```sh
unity test . --mode PlayMode --filter DrMole.Tests.VRLaboratoryTests --output artifacts/tests/vr-laboratory-playmode.xml
```

The import, bake, test and screenshot records measure Editor behavior. The build and device checklist covers separate PICO and Quest development builds, stereo rendering, sustained frame time, hand reach and the Why Lens. [Build commands and device verification](../../docs/BUILD_AND_TEST.md)
