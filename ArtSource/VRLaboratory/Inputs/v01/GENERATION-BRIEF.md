# Approved laboratory asset image pack v01

Requested 2026-11-10; pack v01 explicitly approved for production on 2026-11-10. The user authorized generation of the 3D assets with Meshy while keeping them lightweight for VR. All 62 selected image IDs and 49 new source IDs are recorded in [APPROVAL.md](APPROVAL.md); their current status is APPROVED_FOR_3D. This brief describes the image-generation provenance and does not report production results.

## Shared visual reference

- `../../concepts/room-concept-v10.png`: approved room, palette, laboratory equipment and critter direction.
- `../../concepts/geometry-study-v09.png`: approved geometry/detail language only; do not copy its incorrect hose apparatus or stove-like control row.

Moderately detailed stylized hand-modeled geometry: broad clean planes, slight taper, selective faceting, small deliberate edge bevels, shallow panel insets, slim projecting handles, simple plinths. Round objects use enough segments to remain rounded with restrained visible facets. No random triangular patches, crystal-like characters, giant chamfers, photoreal grain, grunge, furry hair cards or glossy toy rendering.

Palette: chalk white enamel, powder blue-gray #9DAFBC, desaturated laboratory blue #66899F, petrol/navy #344D5A, cool gray metal #A9B6C2, restrained teal #70A8A5, amber bottles #C08A38. Soft neutral form lighting, crisp silhouette.

## Every image

Use built-in imagegen, one call per separate asset/component. Full object centered and uncropped with generous margins; one three-quarter view, plain light neutral-gray background, no text, labels, dimension arrows, watermark, room, pedestal, comparison panels, duplicates, or unrelated props. Minimal soft contact shadow. Geometry must remain readable; thin components may use a closer framing. Keep components separable and never include surrounding scenery from the references.

Glass objects: empty pale aqua mostly opaque geometry proxies with readable lip, cavity and silhouette. No liquid, refraction or invented numerical scales. Transparent panes are authored in Blender, not baked into generated topology. Reference appearance is a reconstruction aid; final Unity glass is separate.

Characters: full-body gentle A pose, empty separated mitten hands, feet apart, visible ears/tail/spines, white laboratory coats with blue cuffs and safety goggles. Cute raccoon/rabbit/hedgehog species cues; no floor, handheld tools, rigid background, fur simulation or microdetail. Preserve rounded volumes with selective faceting.

## Deliverables and review

62 separate PNGs cover 49 new source families. Existing R01 gameplay tools are reused and do not receive replacement concepts. Architecture and specified simple modules remain Blender-first design references even though included in the pack. Exact dimensions in `../../asset-manifest.csv` are modeling constraints, not claims inferred from image pixels.

Save each chosen image under `images/ID[-component]-slug.png`. Save batch metadata JSON under `batches/` with an array of records: `image_id`, `source_id`, `title`, `file` (images-relative path from pack root), `route` (MESHY_INPUT or BLENDER_REFERENCE or BACKDROP_REFERENCE), `prompt`, `references`, `generated_source_path`, `review_notes`, `approval_status` (PENDING_IMAGE_APPROVAL for unapproved proposals; APPROVED_FOR_3D after an explicit recorded decision). The current v01 records are approved under APPROVAL.md. Also record any failed/retried generations without claiming completion. Inspect every output; fix material subject/composition errors. Do not edit shared project manifests from a sub-batch.
