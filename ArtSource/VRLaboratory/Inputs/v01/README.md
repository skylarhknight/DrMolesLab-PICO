# Laboratory asset reference pack v01

Generated on 10 November 2026 using the built-in image generator. Room concept v10 is approved as the environment direction. On 10 November 2026, the user explicitly approved pack v01 and authorized lightweight VR asset generation with Meshy. **All 62 selected images across all 49 new source families are APPROVED_FOR_3D**; the exact request, image IDs, source IDs and image hashes are in [APPROVAL.md](APPROVAL.md).

Open `index.html` for the searchable visual review catalog. Each card links its original full-resolution PNG. `input-index.csv` maps files to source IDs and intended routes; `manifest.json` and `batches/*.json` preserve the exact prompts, reference inputs, output provenance and review notes. The portable ZIP is next to this folder, named `vr-laboratory-inputs-v01.zip`.

The intended pack contains **62 separate images covering all 49 new source families**. Parts such as a hood body, sash and duct have separate images. The 15 existing gameplay-tool sources under R01 are reused; these are not replacements for them. Final validation is recorded separately in `validation.json` once packaging completes.

## Image routes

- **MESHY_INPUT:** approved image-to-3D source for the selected silhouette. Upload one component image per job, never the entire gallery or room picture. Production is authorized for the image IDs recorded in APPROVAL.md.
- **BLENDER_REFERENCE:** matching visual design for precise, simple or repeated geometry that is better constructed directly in Blender. Included so the complete room has an approved design; it does not require a redundant Meshy job.
- **BACKDROP_REFERENCE:** A08 is distant sky/foliage artwork for a shallow window insert, not a generated outdoor 3D level.

These are single-view source images, not measured orthographic drawings or guaranteed reconstruction results. Source dimensions in the manifest govern final scale. Normalize proportions, modular interfaces, thickness, clearances and pivots in Blender. Character rear anatomy, rigs and any obscured surfaces require inspection during model cleanup; the images alone do not validate a 360-degree mesh.

## Assembly notes

| Source | Separate input parts and dependencies |
| --- | --- |
| F10 | Sink cabinet/basin, faucet, eyewash; mount fittings on the deck in Blender. |
| F11 | Empty hood/body, sash, duct; fit sash rails and pivot/slide limits after reconstruction. |
| M01 | Balance base/pan and draft-shield frame; construct glass panes separately. |
| M02 | Lidded jar shell and crystal cluster; maintain separate materials and interior geometry. |
| M03 | Stand/clamp and funnel; receiving flask uses P02. Add a simple paper liner directly in Blender if needed. |
| M04 | Hotplate/stirrer and stand/probe; use P14 beaker, with liquid surface and simple stir bar authored separately. |
| P03 | Empty sample rack and one capped tube; duplicate the tube as required. |
| P06 | Storage bin, compartment organizer and shallow sample dish variants. |
| P13 | Empty holder and one micropipette; duplicate the pipette for the station. |
| P16 | Round-bottom flask and support ring; the flask must be supported in the scene. |

Glassware is deliberately shown as mostly opaque pale-aqua **shape proxies**: visible rims, cavities and silhouettes support reconstruction. These images do not prescribe opaque final glass or realtime refraction. Final background glass appearance should follow the lightweight material plan, with transparent panes authored independently where needed. No liquid, gauge value or chemical identity should be inferred from these images.

Characters have empty hands and gentle A poses. Place apparatus separately and rig the researchers after topology cleanup. Goggles are included in character appearance; avoid double-counting or duplicating standalone P07 geometry when assembling characters. Use the existing source-family triangle allocation across all of a family's component images; splitting an image does not multiply its budget.

## Approval and subsequent production

The user approved this named pack on 2026-11-10 and authorized Meshy 3D generation while keeping assets lightweight for VR. The approval includes the listed Blender construction references and backdrop design under their existing routes. It does not approve unseen design variants or additional paid variants. This catalog records the approved design inputs; actual task outcomes, model cleanup and integration evidence are tracked separately under `Production/v01`. Approval is not model, rig or device validation.

Triangle counts, draw calls, material use and PICO/Quest performance are **not measured by this image pack**. They must be checked on actual produced assets and target builds. The source inventory's budgets remain authoring targets, not verified outputs.
