# Laboratory source assets v01

The user approved all 62 design images in pack v01 on 2026-11-10 and authorized lightweight 3D production. This directory contains the resulting 49 source families: 32 successful Meshy image-to-3D jobs and 30 components constructed directly in Blender from the approved modular, prop and backdrop references. The 15 existing R01 gameplay assets remain outside this pack.

The compact **models ZIP** contains prepared GLBs, manifests and processing reports. Use the **sources ZIP** for everything described below, including editable Blender files, original Meshy models, approved inputs and actual-render previews.

Open `output/pdf/asset-review-v01.pdf` for actual model renders. `asset-index.csv` maps every component to its GLB, editable Blender source and preview; `manifest.json` adds measured geometry, texture and provenance data. The approval is recorded in `../../Inputs/v01/APPROVAL.md`; the separate input pack retains the original approved PNGs and generation prompts.

Final measured totals: **28,926 triangles across 62 unique components**, **2,599,920 bytes of prepared GLBs**, one material/primitive per GLB and a maximum texture dimension of **512 px**. All 62 component caps and all 49 family caps pass. Applying the approved planned repetitions gives **48,874 triangles**, before future pane/detail additions and runtime content, against the unchanged **79,824-triangle** planned cap. Decoded RGBA8 textures with full mip chains estimate **5.28 MiB without deduplication**; this excludes lightmaps and is not a device-memory measurement.

| Directory | Contents |
| --- | --- |
| `models/vr/` | 32 prepared derivatives of the Meshy production route |
| `models/blender/` | 29 directly authored components and one flat window backdrop |
| `models/raw/` | The 32 unmodified original Meshy GLBs |
| `scenes/blender/` | 62 editable, packed `.blend` files |
| `previews/` | Actual Blender renders of the prepared models |
| `processing/` | Per-component operations, dimensions, materials and inspection records |
| `tasks/`, `jobs.json` | Meshy task IDs and outcomes; no credentials or signed download URLs |
| `audits/delivery-verification.json` | Final coverage, hashes, component caps and weighted family budgets |

## Geometry and materials

Each final GLB uses one mesh primitive and one material. Curves retain selective facets; furniture uses broad enamel panels, purposeful handles and shallow inset seams. Original Meshy textures contained baked diagonal shading and several models had invalid normals or overlapping faces. Blender cleanup fixes these; where repair could not produce clean planes, the approved fixture was reconstructed with new topology. Per-component reports distinguish these operations. A Meshy-route model is therefore not necessarily unchanged Meshy geometry.

Small hardware and directly constructed props use vertex colors or tiny color palettes. Characters retain reduced base-color textures. The final audit records actual image sizes and a conservative decoded RGBA8 memory estimate; file size is not GPU residency. Palette textures are embedded in GLBs and packed in Blender sources. The preview cameras, lights and floor are not part of the exported models.

The GLBs use glTF meter units and Y-up; Blender sources use Z-up. Generated organic forms are uniformly scaled to their primary approved dimension, preserving proportions. Their measured secondary bounds may differ from the proposed layout boxes. Cabinet modular joins, optional F07/F08 player-bench surrounds, pivots and final placement still need fitting during assembly; source dimensions in the CSV are a plan, while audited bounds describe the delivered models.

## Reuse and assembly

Keep components separate until placement and material assignment. Use the source family IDs to avoid generating or duplicating new families for repeated props.

`audits/apparatus-assembly.json` gives fitted apparatus transforms in Blender and glTF coordinates, with four actual fit renders in `audits/assembly_previews/`. `audits/fixture-cleanup.json` records hood/sash/duct and sink/faucet/eyewash offsets. These are static authoring checks, not a Unity scene.

- P03 has five six-slot racks with two occupied tubes each. The two-tube arrangement stays within the existing rack-family budget.
- P06 has four bins, one organizer and two dishes across the room, not seven copies of each variant.
- P13 uses one holder and three copies of the pipette component.
- M03 includes one additional P02-derived receiving flask; M04 includes one additional P14 beaker. These are separate from the standalone shelf counts.
- P16 uses both the round-bottom flask and its support ring. Keep their common center and reported seating relationship.
- Character goggles are already included in their meshes. P07 remains a conservative separate dressing allowance rather than a required second worn pair.
- A08 is an intentionally flat, opaque window-view insert. Its zero depth is not a missing mesh thickness.

Glassware uses approved opaque aqua shape proxies, and some shields/sashes are open frames. Transparency, panes and liquid surfaces are separate assembly/material work within the remaining family allowances. These cosmetic assets contain no calibrated readings, chemical state, liquid simulation or functional laboratory safety behavior.

## Validation and next production stage

Generation, final GLB decoding, actual triangle/material/texture measurements, source cap arithmetic, raw-file preservation and visual review are recorded in the audit files. The component sum and the planned-placement sum are distinct: neither is a captured Unity frame. Current placement arithmetic excludes future panes/details, R01 gameplay assets, chemistry geometry, lightmaps and effects.

Unity import and scene assembly have **not run**. The final Unity material must support each asset's base-color texture and/or glTF `COLOR_0` vertex colors; a shader that ignores vertex colors will lose the intended palette. Consolidate compatible materials and static geometry after placement, then validate actual submissions and texture/lightmap residency. One material per source file does not establish the room's draw-call count.

The three characters are unrigged source meshes. Rigging, deformation cleanup, idle animation and final skinned-renderer checks remain. PICO performance is the primary device gate; Meta Quest requires separate checks. Neither headset has been tested with this source pack, and no frame-rate claim is made.

## Reproduce the audit

From the repository root:

```sh
python3 -m unittest discover -s ArtSource/VRLaboratory/Production/v01 -p test_audit_glb.py
python3 ArtSource/VRLaboratory/Production/v01/audit_glb.py ArtSource/VRLaboratory/Production/v01/models/vr/*.glb ArtSource/VRLaboratory/Production/v01/models/blender/*.glb --output ArtSource/VRLaboratory/Production/v01/audits/all-production.json
python3 ArtSource/VRLaboratory/Production/v01/verify_delivery.py
```

The generic GLB audit only has Meshy's per-component budget allocations, so directly authored components appear as budget `NOT_RUN` there. `verify_delivery.py` verifies all 62 component caps from their authoring records and all 49 source-family caps from the approved inventory. Its failure assertions also detect stale GLB audits and changed raw files.

`build_delivery.py` regenerates the manifest, CSV and review PDF using ReportLab. Blender scripts record the construction and cleanup operations; inspect their argument parsers before rerunning. No project build configuration, engine dependency or runtime asset was changed for this source-art delivery.
