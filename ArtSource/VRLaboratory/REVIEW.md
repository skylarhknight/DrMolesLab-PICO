# Laboratory design and production review record

Current source-art delivery: [Production/v01](Production/v01/README.md). The dated entries below preserve earlier decisions and superseded approval states; the latest entry records the 3D production outcome.

Initial slice, 7 November 2026: complete immersive laboratory environment plan and initial 2D design review, including the user's correction toward a working chemistry laboratory. That initial slice included no new 3D generation, runtime integration or canonical requirement edits.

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

## 10 November — moderately detailed geometry, laboratory palette

The user reattached the stove and lounge references and asked for closer geometry/detail matching: not too low poly, somewhat detailed, and a more chemistry-laboratory-like palette than the references. Existing v03–v07 work was found on disk and preserved. A read-only visual review identified the need for selective faceting, rounder important curves, purposeful secondary parts, modest proportion variation and quieter uniform edge highlights.

Two built-in image operations were completed. `concepts/room-concept-v08.png` edits v07 with both fresh references supplied; it primarily changes the palette to white, desaturated blue-gray, navy/petrol and restrained teal/amber, with limited proportion/detail changes. `concepts/geometry-study-v09.png` transforms the reference stove into an isolated chemistry-station study, supported by the lounge reference. The close-up makes shaped vessel profiles, layered fascia/doors, projecting controls/handles, collars and support rods easier to review. It is a composite shape study, not a fused 3D model, the active player bench, or a validated operating apparatus. Its five-knob motif still needs a purpose-specific furniture design before production. Neither image establishes an exact style match or actual mesh quality.

Both images were visually inspected. New source-reference copies are `references/2026-11-10-{stove,lounge}.png`; exact prompts, roles and outputs are recorded in `concepts/revision-v08-v09-prompts.md`. Updated DESIGN and ASSETS to distinguish room composition from the close-up geometry review, record the refined palette and selective-facet rules, and preserve the earlier inventory's explicit limitations. The numeric CSV, floor plan, prior images and all runtime files were preserved.

Actual commands: `git status --short`, `rg --files`, targeted `sed`/`tail` reads, `cp`, and local Python image/link/CSV validation. Built-in image generation and file checks **PASSED**. User approval **PENDING**. Meshy generation, Blender production, Unity CLI tests/builds and PICO/Quest headset checks **NOT RUN**, because this is a style/image revision and asset approval remains pending.

## 10 November — full room from the user-selected geometry

The user confirmed that v09's geometry/detail is much closer to the intended style and requested the full laboratory in that style, with equipment appropriate to chemistry. That selects the geometry/detail direction; it is not blanket approval to generate every individual asset.

The built-in image generator expanded **v09 alone** into a new full-room composition. Earlier full-room images were not image inputs. The result, `concepts/room-concept-v10-draft.png`, carries broad cabinet planes, shallow inset doors, projecting handles, gently faceted glassware, three distinct animal stations and the muted laboratory palette across the room. A visual review caught ambiguous condenser tubing inherited from the reference, so a second focused edit replaced the hood apparatus with a flat-bottom beaker on a magnetic hotplate/stirrer and a probe supported from above. It also inverted the drying-rack vessels. The corrected image is `concepts/room-concept-v10.png`, the current review target. The draft remains explicitly superseded. Exact prompts and input roles are in `concepts/revision-v10-prompts.md`.

The final visual review confirms ordinary cabinet hardware instead of unexplained control rows; a balance with single pan and draft-shield enclosure; a closed sample centrifuge and tube/pipette storage; a supported gravity funnel and receiver; segregated reagent/empty-glassware storage; and a sink/drying area. The player worktop and central knee bay remain open. The picture compresses station positions and is not a measured assembly, an operational lab diagram, a mesh-quality check or device evidence.

Primary visual references for recognizable equipment forms were consulted: [Labconco fume hoods](https://www.labconco.com/product/protector-xl-benchtop-laboratory-hoods) for enclosure/sash/duct features; [Sartorius analytical balances](https://www.sartorius.com/en/products/weighing/laboratory-balances/analytical-lab-balance) for pan/draft-shield identity; [Michigan State filtration diagrams](https://openbooks.lib.msu.edu/orgchemlabmanual/chapter/filtration-2/) for supported funnel/receiver forms; and [IKA magnetic stirrer catalog](https://www.ika.com/ika/pdf/flyer-catalog/IKA_MagneticStirrers_IWS_EN_EUR_180220_web.pdf) for the beaker/stirrer/probe grouping. These support asset selection and visual plausibility, not a validated chemical procedure or operating/safety claim.

DESIGN records the selected geometry and current v10 composition; ASSETS and the CSV reconcile the visible apparatus and small-tool/vessel families while retaining the complete 360° environment plan. Existing images, floor-plan coordinates, runtime assets and unrelated working-tree changes were preserved.

The reconciled proposal has **49 new source designs, 202 planned instances, 56,352 target triangles and 79,824 summed instance caps**, with 15 existing tool sources retained separately. Four added families cover micropipettes, loose beakers, cylinders and a round-bodied shelf flask; source families now distinguish visible v10 roles from retained off-camera dressing. These are authoring estimates. The existing floor-plan coordinates remain authoritative for station zoning; its window/cabinet symbols are acknowledged as schematic relative to v10's updated elevation proposals.

Actual commands: `git status --short`, `rg --files`, `rg -n`, targeted `sed`/`tail`, `cp`, and local Python image/link/CSV verification. Image generation and visual/file checks **PASSED**. Geometry direction **SELECTED BY USER**; full-room and individual production image approvals **PENDING**. Meshy 3D generation, Blender production, Unity CLI tests/builds, and PICO/Quest device checks **NOT RUN**: this request recreates the design image and plan, with per-asset 3D approval gates retained.


## 10 November — approved room to individual asset inputs

The user approved the V10 room direction ("Looks great") and requested asset images for Meshy inputs. This approves the room direction and authorizes this image pack; it does not approve the new individual designs for 3D production. The original image-before-3D approval requirement is retained.

Created `Inputs/v01/`: **62 individual PNGs covering all 49 new source families**, with **32 MESHY_INPUT, 29 BLENDER_REFERENCE and 1 BACKDROP_REFERENCE** routes. All 62 records remain `PENDING_IMAGE_APPROVAL`. The 15 existing R01 gameplay sources are retained and receive no replacement concepts. Compound objects are split into useful input components, including hood/sash/duct, sink/faucet/eyewash, balance/shield, stand/funnel, hotplate/probe, tubes/rack, pipette/holder and round-bottom flask/support. These splits do not increase source-family triangle budgets.

The pack uses the approved room V10 for palette/equipment and geometry study V09 for construction/detail. It contains neutral-background single-view component images, empty furniture, distinct laboratory equipment and three full-body researchers with empty hands. Glassware uses mostly opaque pale-aqua shape proxies; transparent panes, final glass materials, liquid surfaces and small derived parts are authored separately. Final scale, modular joins, moving pivots, topology and 360-degree character forms still require Blender inspection. These images are not measured assets or chemistry-state evidence.

Built-in imagegen performed 63 image operations for the 62 chosen outputs; one targeted correction made the probe slender and distinct. Exact prompts, input-reference paths, generated-output provenance and visual notes are saved in the four `Inputs/v01/batches/*.json` files. The portable pack includes the two approved visual references and the single superseded probe image used as the correction input, clearly separate from the 62 final deliverables.

Individual visual inspection **PASSED**; independent furniture review **PASSED** with no further image corrections required. Independent full-pack decoding/uniqueness/source-coverage checks **PASSED**: all PNGs decode, all IDs/files/image hashes are unique, and all 49 new source families are represented. The packaging utility additionally checks PNG chunk integrity, dimensions, hashes, required metadata and referenced-file existence. Its results are in `Inputs/v01/validation.json`. The gallery is `Inputs/v01/index.html`; the portable archive is `Inputs/vr-laboratory-inputs-v01.zip`.

The in-app browser rejected the local `file://` gallery URL under its protocol policy. Browser rendering/interaction validation is **NOT RUN**; no alternate-browser or HTTP workaround was attempted. The gallery files and links are checked directly, while the image contents were viewed separately. The local HTML can be opened by the user from the saved/extracted pack.

Changed current guidance: `DESIGN.md` and `ASSETS.md` now record V10 approval and the pending individual image pack; the C01 note in `asset-manifest.csv` points to the new proposal without changing its approval state or numeric allocations. Earlier images and unrelated working-tree files were preserved.

Actual tools/commands: built-in imagegen and view_image; `mkdir -p`, `cp`, targeted `rg`/`head`/`sed`/`tail`, `git status --short`, `git diff --check`, Python PNG/metadata/coverage verification, and `python3 ArtSource/VRLaboratory/Inputs/v01/build_review_pack.py`. No project CLI build, test or Unity import operation was required for these art-source images. Meshy 3D generation, Blender production, Unity assembly and PICO/Quest builds/device checks are **NOT RUN**, pending the user's per-image/pack approval and subsequent asset production. No runtime or platform behavior is changed.


## 10 November — pack v01 approved for asset production

The user explicitly stated: “Looks great, I approve pack v01. Go ahead and generate the 3D assets with Meshy, keeping them lightweight for VR.” The approval date is 2026-11-10; no time was supplied. `Inputs/v01/APPROVAL.md` records the exact request, all 62 selected image IDs, all 49 new source IDs and the selected PNG hashes. Whole-pack approval includes the existing Blender construction references and backdrop design; it does not approve unseen variants or additional paid variants.

Updated all 62 selected batch records and all 49 NEW rows in `asset-manifest.csv` to `APPROVED_FOR_3D`. R01 reuse status and all numeric source allocations are preserved. Current statements in `DESIGN.md`, `ASSETS.md`, the pack README and generation brief now reflect this decision. Earlier pending-approval entries above remain historical records of their original stage; the superseded warm raccoon image remains unapproved.

`Inputs/v01/build_review_pack.py` now accepts explicit pending and approved states, renders per-image and whole-pack labels from those states, supports mixed review sets, and requires an approval record for approved designs. Regenerated `index.html`, `manifest.json`, `validation.json`, `input-index.csv`, `source-manifest.csv`, `PACK-README.md` and the portable ZIP; the ZIP includes `APPROVAL.md`. Production task outcomes are tracked separately under `Production/v01`, so the image catalog does not claim a model-generation result.

Validation: pack file/coverage validation **PASSED** for 62 images and all 49 source families; approval metadata, source counts and allocations, approved/pending/mixed gallery labels, local links and ZIP contents **PASSED**. Commands for this documentation handoff: targeted `rg`/`sed` reads, local Python metadata/document edits, `python3 -m py_compile ArtSource/VRLaboratory/Inputs/v01/build_review_pack.py`, `python3 ArtSource/VRLaboratory/Inputs/v01/build_review_pack.py`, targeted Python integrity/render-state checks and `git diff --check`. No Meshy API, runtime edit, Unity import, CLI build or device test was performed by this approval-record subtask. PICO/Quest model/runtime/device results are not established by the image approval.


## 10 November — approved v01 to lightweight 3D source assets

The user explicitly approved pack v01 and requested Meshy production. All **32 image-to-3D jobs succeeded**, with their task IDs and unchanged original GLBs retained in `Production/v01/jobs.json`, `tasks/` and `models/raw/`. The approved Blender-first and backdrop routes supply another **30 components**. The result covers **62 components / all 49 new source families**. No additional paid variants or retries were submitted. The observed Meshy balance moved from 28,976 to 28,496 across this run (480 credits); this is a balance observation, not an invoice or a derived per-job price.

Blender inspection found invalid custom normals, coincident surfaces and baked diagonal shading in several generated props. The preparation pass repairs normals/panels, reduces textures, and reconstructs defective hard-surface parts from the approved designs where necessary. Raw Meshy files remain byte-identical. Per-component processing reports distinguish preserved geometry, local repairs and new Blender topology. All final component previews were inspected; apparatus assembly renders also verify the balance, filtration, hotplate/probe and three-pipette relationships. Characters retain their approved proportions at heights 0.85 / 1.00 / 0.68 m. Some uniform-scale furniture bounds differ from the planned module boxes; final modular fit is explicitly still required.

**PASSED:** complete canonical GLB/Blender/preview/report coverage; decoded final GLB geometry; all 62 component caps; all 49 weighted family caps; raw SHA256 preservation; one mesh primitive and one material per final GLB; actual rendered visual review. Unique component geometry totals **28,926 triangles**, prepared GLBs total **2,599,920 bytes**, and textures are at most **512 px**. Applying the unchanged approved placement plan gives **48,874 triangles**, before future panes/details and runtime content, against the **79,824** planned cap. The decoded RGBA8 full-mip estimate is **5,533,908 bytes** without deduplication and excludes lightmaps. These are file/arithmetic measurements, not captured frame, draw-call or device-memory results.

`Production/v01/README.md`, `manifest.json`, `asset-index.csv`, `output/pdf/asset-review-v01.pdf`, `audits/delivery-verification.json`, `audits/apparatus-assembly.json` and `audits/fixture-cleanup.json` provide the handoff. Production scripts, 62 editable Blender files, final models, raw originals and the approved inputs are included in the full source archive; the compact archive contains prepared models and reports. P03 uses two occupied tubes per six-slot rack, P06 preserves its four-bin/one-organizer/two-dish distribution, and P13 counts three repeated pipettes. The M03 receiver and M04 beaker are counted inside their respective assembly families in addition to standalone shelf placements. Numeric source allocations are unchanged.

Actual operations: connected Meshy `create_image_to_3d_task`, status polling and original GLB downloads; Blender 5.2.3 LTS background runs of `prepare_blender.py`, `build_architecture.py`, `build_blender_props.py`, `cleanup_fixtures.py`, `cleanup_apparatus.py` and apparatus fit verification. Exact final subset arguments are recorded in the cleanup audit records. Local delivery commands were `python3 -m unittest discover -s ArtSource/VRLaboratory/Production/v01 -p test_audit_glb.py` (**5/5 passed**), `audit_glb.py` over both final model directories, `verify_delivery.py`, bundled-Python `build_delivery.py`, `pdftoppm -r 85 -png` for PDF inspection, and `git diff --check` (**passed**). The generic GLB audit exits 2 for the 30 Blender routes lacking Meshy-only budget entries; the subsequent delivery verifier checks their authoring caps and all family allocations successfully. This is an explained coverage distinction, not a waived cap failure.

**NOT_RUN:** project CLI runtime builds/tests, Unity import and scene assembly, character rigging/deformation/animation, final glass/lighting/material consolidation, PICO headset performance and Quest headset performance. This slice changes art source and its documentation only. Existing functional tools, runtime assets, scenes, package/build configuration and unrelated working-tree edits are preserved. The source pack is not a finished or device-qualified VR scene.
