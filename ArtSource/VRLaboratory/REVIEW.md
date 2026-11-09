# Design review record — 7 November 2026

Slice: complete immersive laboratory environment plan and initial 2D design review, including the user's correction toward a working chemistry laboratory. No new 3D generation, runtime integration or canonical requirement edits.

## Delivered files

- `DESIGN.md`: style interpretation, full layout, station scale, critter behavior, lighting/atmosphere, provisional VR budgets, integration and approval workflow.
- `ASSETS.md` and `asset-manifest.csv`: 45 proposed new source designs, 185 placed instances, 52,402 target triangles / 74,154 summed instance caps; 15 existing source models grouped separately for reuse.
- `floor-plan.png` and `floor-plan.svg`: measured room/zone diagram, visually inspected.
- `concepts/room-concept-v01.png`: original image, **superseded** by user feedback that it looked too classroom-like. Retained only as revision history.
- `concepts/room-concept-v02.png`: chemistry-led image, **superseded by the 8 November style revision**. It illustrates mood and shape language; it compresses station locations and is not a scale drawing or a Unity render.
- `concepts/raccoon-image-review.png`: browser screenshot of the inspected Meshy 2D image, **pending approval**. Contains viewport space beside the image. Use the original Meshy task image for approved 3D production, not this screenshot.

## Commands and tools actually used

Repository inspection used `pwd`, `rg --files`, `rg -n`, `cat`, `sed`, `ls -la`, `git status --short`, and `command -v`. Inspected the existing project/CLI configuration, package manifest and lock, relevant authored art and presentation code. `cli.save` is a three-byte stray save file, not the project's CLI entry point; executable discovery resolves `pico-cli` and `unity` on PATH.

| Command | Result |
| --- | --- |
| `pico-cli --help` | PASSED: existing command interface discovered; no setup/doctor/fix run. |
| `unity --help` | PASSED: existing project automation interface discovered; no Editor, scene or build operation run. |
| `meshy --version` | FAILED: command not installed on PATH. No install or authentication change attempted for this design stage; the connected Meshy 3D image tool was available. |
| `node --version` | PASSED: v24.19.0. |
| `python3 /tmp/render_vr_lab_plan.py` | PASSED: generated the technical floor-plan PNG/SVG with installed Matplotlib. Cache-directory warnings were nonfatal; a temporary cache was used. This is a diagram renderer, not an application build system. |
| `cp` of the two image-generator outputs into `ArtSource/VRLaboratory/concepts/` | PASSED: project review images preserved; generated originals retained. |
| Local CSV arithmetic, file-link and image verification | PASSED; details checked directly from the delivered files. |

Connected Meshy tools: `get_balance`, one `text_to_image`, `get_task`, `show_model`. The image task succeeded: `01a1b887-d990-7023-9ddd-80debab1601f`; request ID `8d7b21e2-60cc-4f3b-91aa-dcf9c84ed792`. The tool quoted **9 credits** for this image before submission. It did not return a consumed-credit field, so an independently itemized final charge is unknown. No second Meshy variant or any 3D, texture, remesh, rig or model-download task was requested.

The built-in image generator created the first room concept, then edited it to implement the user's classroom-to-chemistry correction. The second image was visually reviewed for the stronger lab identity. Meshy supplied the separate raccoon reference; its coat, goggles, empty paws, angular silhouette and visible tail were inspected through the browser. Signed remote URLs are not stored in this record; retrieve the task again for fresh image access.

## Evidence by target

| Gate | Shared design | PICO | Quest |
| --- | --- | --- | --- |
| Reference/code/config review | PASSED | Target preserved in plan | Secondary build path preserved in plan |
| Manifest totals and visual layout review | PASSED | No device claim | No device claim |
| Room / asset design approval | PENDING | Same asset approval gate | Same asset approval gate |
| New Meshy 3D / Blender cleanup / Unity assembly | NOT RUN: approval stage | NOT RUN | NOT RUN |
| Regression tests / APK builds | NOT RUN: no runtime changes | NOT RUN | NOT RUN |
| Stereo / reach / warm-session performance | Not established by concepts | NOT RUN: no headset session | NOT RUN: no headset session |

Next action requires the user's review of the revised room direction and, separately, the named raccoon design. Future assets each need an approved design image before 3D generation. Local Meshy CLI installation/session setup is a later production prerequisite if using that plugin's advanced local workflow; the connected plugin already supports image/geometry operations. Exact target headset models, runtime/OS, supported refresh rates and full application performance still need the repository's device evidence gates.

Existing uncommitted StyleStudies and UserSettings changes were present before this work and were not edited. No `Assets`, `Packages`, `ProjectSettings`, canonical docs or runtime source files were changed. New files are confined to `ArtSource/VRLaboratory/`.

## 8 November — closer match to the two priority references

The user requested a closer style match to the mustard stove and burgundy lounge references. The update changes shape construction, proportion, materials, palette and light treatment while retaining the working-laboratory identity and measured layout. The two user-provided images are preserved in `references/2026-11-08-{stove,lounge}.png` solely as design references, not as runtime assets.

The built-in image generator edited the v02 concept with both style references supplied explicitly. Output `concepts/room-concept-v03.png` was visually inspected: mustard equipment, burgundy/sage color grouping, flatter shading, larger planar faces and reduced golden lighting are present. Fine silhouette/proportion matching remains subject to user and per-asset review. The room illustration compresses the stations and omits the side windows; the measured plan retains the windows and remains authoritative for assembly.

Changed design files: `DESIGN.md`, `ASSETS.md`, `asset-manifest.csv`, this review record, the new v03 image and the two reference copies. Numeric asset counts, triangle allocations, interaction scale and floor-plan coordinates are unchanged. The original raccoon image is still pending and must be reviewed against the updated style before generation.

Commands this revision: `git status --short`, `sed` for targeted design reads, `mkdir -p` and `cp` for versioned image/reference persistence, and a local Python check of image validity, Markdown links and inventory arithmetic. No Meshy generation or project CLI build/test operation was run in this revision. Image generation and local document checks: **PASSED**. User image approval: **PENDING**. PICO/Quest builds and devices: **NOT RUN**, because this is a concept/style revision with no runtime changes.

## 8 November — geometry and detail refinement

The user explicitly requested closer geometry and level-of-detail matching to the same stove and lounge references. Existing v03 files were inspected and preserved. A read-only visual comparison identified excess layered framing, repeated chamfers, fine fittings and molded character detail.

Three built-in image operations were performed: a direct v03 revision with both style references (saved as `concepts/room-concept-v04.png`); a fresh cutaway geometry study using only the two reference images; and a localized correction to the study's duplicated eye/goggle details. The corrected study is saved as `concepts/geometry-study-v05.png` and is the current geometry/detail proposal. The first study output remains in the image generator's output directory; it is not the current review image.

Visual inspection: v05 uses simple slab tables and rectangular legs, fewer cabinet/hood layers, broad coarse vessel shapes, sparse fittings and simplified characters. Its cutaway camera and omitted room details are presentation choices for geometry review, not changes to the measured layout or complete asset scope. No exact mesh counts or exact style equivalence can be established from this 2D image.

Changed files: `DESIGN.md`, `ASSETS.md`, this record, and the two new PNGs. The CSV allocations, floor plan, earlier images, existing project assets and unrelated working-tree edits were preserved. The original raccoon remains unapproved under the stricter style criteria.

Actual commands: `git status --short`, `sed`, `tail`, `rg --files`, `cp`, and Python file/link/image verification. Reference and generated-image visual review **PASSED**; file checks **PASSED**. Image approval **PENDING**. Meshy 3D generation, Blender production, Unity CLI builds/tests, and PICO/Quest headset checks **NOT RUN**: this revision changes design images and guidance only.

## 8 November — clean blue and white, with more purposeful detail

The user rejected the earlier examples/palette and clarified that the stove is a geometry/styling/detail reference. The current requested environment palette is clean blue and white. This overrides previous instructions in the proposal to carry over mustard, burgundy, sage, orange or warm room lighting. The user also wants more purposeful modeled detail than the stripped-back v05 study.

A single fresh built-in image generation used the newly attached stove reference for geometry/detail only. `concepts/room-concept-v06.png` is the new pending proposal. Visual inspection confirms white worktops/walls, blue cabinet and hood panels, navy fittings, visible faceted knobs, bar handles, panel seams, sash rails, clamp supports and white/blue critter outfits. It remains an illustration, not topology or performance evidence; the same source inventory and measured layout remain the production planning baseline.

Updated `DESIGN.md`, `ASSETS.md` and CSV descriptive notes to match that direction. No numeric allocations, coordinates, approval states or runtime assets changed. Prior images remain revision history; the original Meshy raccoon image is superseded for color and still needs an approved individual restyle before 3D generation.

Actual commands: targeted `sed`, `tail`, `rg --files`, `rg -n`, `cp`, and Python file/link/inventory checks. Concept inspection and local consistency checks **PASSED**. User approval **PENDING**. Meshy 3D/Blender production and Unity CLI tests/builds **NOT RUN**. PICO and Quest devices **NOT RUN**, because this is a design revision only.

## 8 November — more detail and visual interest

The user requested a richer version of the blue-and-white laboratory. A single built-in image edit used v06 and produced `concepts/room-concept-v07.png`. It was visually inspected for expanded apparatus/fittings, varied storage and specimen groupings, task lamps, notebooks, distinct critter activity, clean palette and a clear central worktop. It remains a 2D proposal pending approval, not a rendered Unity scene or a measured asset set.

Updated DESIGN and ASSETS to record the current image and the new detail hierarchy. A read-only inventory review identified substantial reuse plus additional pipette/service-panel components and instance changes requiring allocation before production. The existing CSV is preserved as a baseline; its totals must not be quoted as a complete v07 estimate. Earlier images and unrelated files were preserved.

Changed files: `DESIGN.md`, `ASSETS.md`, this record, and `concepts/room-concept-v07.png`. Actual commands: targeted `sed`, `tail`, `rg --files`, `cp` and Python image/local-link checks. Concept inspection and file checks **PASSED**; user approval **PENDING**. No Meshy generation, Blender or Unity CLI operation ran. PICO/Quest builds and device checks **NOT RUN**, because this revision changes design guidance and imagery only.
