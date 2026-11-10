# VR laboratory asset production plan

Design proposal revised 2026-11-10. **The user approved v09's geometry/detail direction, v10's full-room direction and all 62 designs in pack v01 for 3D production.** The 2026-11-10 [approval record](Inputs/v01/APPROVAL.md) authorizes Meshy generation with lightweight VR assets; it is separate from model completion and validation. [Geometry study v09](concepts/geometry-study-v09.png) supplies broad cabinet planes, shallow door layers, slab tops, projecting handles, shaped curves and compact fittings. [Room concept v10](concepts/room-concept-v10.png) is the approved full-room translation. It replaces earlier room proposals without making v09's five-knob fascia or ambiguous hoses literal production features. Ordinary cabinets have storage hardware; equipment controls belong to identifiable apparatus. The requested [v01 input-image pack](Inputs/v01/README.md) contains the approved asset-level designs, with the explicit pack decision tracked separately from the room.

The resulting source assets are in [Production/v01](Production/v01/README.md). Its manifest and processing reports describe the actual prepared meshes and Blender sources; this document retains the approved placement plan and allocations. Source-art delivery does not establish Unity integration or headset performance.

The room uses chalk-white enamel, powder blue-gray cabinetry, desaturated blue instrument bodies and navy/petrol fittings with small teal/amber accents. V10 depicts all three researchers and preserves a quiet player worktop. Its perspective compresses the station arrangement and does not measure furniture dimensions or authorize a replacement functional bench. The measured plan, current live bench and individual approved asset bounds remain authoritative.

### V10 inventory reconciliation

| Final visible family | Current source treatment |
| --- | --- |
| Raccoon's analytical balance | M01 now explicitly includes the draft shield, weighing pan and compact display/control housing. No beam-balance or clamp/cylinder hybrid. |
| Hood apparatus | M04 includes one magnetic hotplate-stirrer, a flat-bottom beaker resting on its plate, and a supported clamped probe. The condenser and ambiguous hoses are removed. Its existing 1,400-target/2,000-cap allocation is retained; actual component and assembly-budget measurements are in Production/v01. |
| Rabbit's equipment | M05 is one closed benchtop centrifuge; no combined vortex-mixer motif or open moving rotor. |
| Micropipette holder | New P13: one holder plus three repeated pipette components, budgeted as one composite instance. |
| Open beakers, cylinders and round-bottom flask | New P14–P16 distinguish these silhouettes from P02's conical flask. M04's beaker and P12's drying-rack vessels remain inside their own assembly counts. |
| Storage containers | P06 derives shallow cupboard bins, one compartment organizer and shallow sample dishes within one editable family; seven instances are allocated. P01 increases to 20 planned bottles for cupboards and remaining dressing. |
| Cabinets, windows and lights | Existing F04, A07/A08 and L01 are retargeted to wall cupboards, high horizontal windows and rectangular suspended lights. Their geometry allowances remain unchanged; revised dimensions are authoring proposals, not image measurements. |

Only **four new source designs** are added: P13, P14, P15 and P16. No standalone gauge, service panel, transport case or second apparatus family is inferred from earlier images. The revised estimate is **49 new source designs, 202 instances, 56,352 target triangles and 79,824 summed per-instance caps**. These are planning estimates, not benchmark or imported-mesh results.

The CSV's `concept_role` separates **DEPICTED_V10_FAMILY** (the family is visible, not necessarily every budgeted instance), **PLANNED_360_NOT_SHOWN** (retained for the full room), **BENCH_STYLE_ONLY** (optional surround styling, not the image's literal foreground bench), and **EXISTING_GAMEPLAY_REUSE**. The source families retained off-camera include the rear entrance/trim, coat rail and hanging PPE, stools, task lamps, clock, plaques, optional small plant and sealed crystal specimen. They are approved pack-v01 designs rather than claims about objects visible in V10. All source counts are design families; approved P06 and stopper/size derivatives may export multiple meshes from one editable source.

Every new asset must pass the [geometry checklist](DESIGN.md#geometry-approval-checklist): broad construction planes, useful shallow layers, shaped curves, compact supported fittings and coherent character forms. Preserve purposeful handles, seams, sash rails, clamps and coat/goggle details without arbitrary triangle patches or microdetail. Numeric allocations are allowances, not detail quotas. The explicit pack-v01 approval now authorizes its named designs; the existing Meshy, Blender and backdrop routes remain distinct.

The machine-readable production inventory is [asset-manifest.csv](asset-manifest.csv). Each new row is one unique source design, not a separate Meshy request for every placed instance. Dimensions are proposed bounding boxes in meters, written width/height/depth. Station coordinates use `(x,z)`, with north at `z=+3.20`. Final geometric bounds are checked after Blender cleanup.

## Scope and counts

| Accounting group | Unique source designs | Placed instances | Target triangles | Per-asset cap total |
| --- | ---: | ---: | ---: | ---: |
| New room, furniture, props and three critters | 49 | 202 | 56,352 | 79,824 |
| Existing chemistry tool set, grouped reuse review | 15 | One source set; conditional deployment | 4,120 | 4,120 |

The first row counts all proposed instances simultaneously, including composite apparatus, retained off-camera dressing, the optional bench surround and single optional plant. It is an authoring estimate, not an imported-mesh measurement or a per-frame GPU result. The second row is only the source-library sum: live repeated grips, reference-vial instances, Toolkit miniatures, bubble shells, molecules, UI and dynamic chemistry add their own runtime costs. Do not sum 4,120 into the room budget and describe the result as the full game's render cost.

The room envelope remains **6.40 × 6.40 × 3.00 m**. The plan allocates up to **90,000 regular visible environment triangles**, with **120,000 as the hard environment ceiling**, excluding the existing interactive toolkit and gameplay. Planned per-asset cap totals fit below the regular ceiling, leaving room for necessary topology repairs and assembly details. Added render submissions should target **60 or fewer**, and resident environment textures plus lightmaps should target **32 MiB or less**. These are provisional production budgets, not guarantees for any headset; PICO profiling is the primary acceptance gate and Quest is checked separately.

## Complete asset families

| IDs | Family and purpose | Production treatment |
| --- | --- | --- |
| A01–A06 | Wall, corner, lower panel, trim, floor and ceiling modules | Blender-authored modular geometry following approved design images; angular planes, readable panel joints and selective cut corners. |
| A07–A10 | High horizontal windows, distant view inserts, entrance and tiled splashbacks | Lateral windows frame the room while keeping the molecular backdrop quiet; opaque backdrops and painted grout keep rendering simple. |
| F01–F04 | Enamel base/corner cabinets, reagent shelves and chemical storage cabinet | Shared proportions, trim and material family; derivatives come from approved masters. |
| F05–F06 | Three small laboratory benches and three perches | One bench and one perch source, scaled modestly to each animal; no player seating instruction. |
| F07–F08 | Optional player bench rear surround and side pods | Cosmetic pieces fitted around the existing working surface, without a duplicate functional top. |
| F09–F11 | Entrance coat rail, wash sink and north-wall fume hood | Strong laboratory silhouettes; no simulated safety systems or water plumbing. |
| L01–L02 | Suspended rectangular fixtures and task lamps | Two white-diffuser suspended fixtures and three retained task-lamp proposals; baked light pools with no assumed extra shadowed realtime lights. |
| P01–P06 | Reagent jars, flasks, sample racks, four reference books, notebooks and instrument trays | Small coherent collection; transforms and palette variations create repetition without extra source assets. |
| P07–P12 | Goggles, hanging coats, one optional small plant, lab plaques, clock and drying rack | PPE and wash-up details establish use; no kitchen food or dishware; no plant-heavy decoration. |
| M01–M05 | Analytical balance, retained crystal specimen, filtration stand, supported beaker/stirrer/probe and closed centrifuge | Cosmetic equipment families with recognizable purposes; M02 is retained off-camera. |
| P13–P16 | Micropipette holder set, loose beakers, cylinders and round-bottom flask | Four new source designs for V10; reusable components and explicit assembly exclusions avoid double counting. |
| C01–C03 | Raccoon, rabbit and hedgehog researchers | Three separate designs; retopologize and rig in Blender after image approval. |
| E01–E02 | Vent grille and subdued player-station mat | Low-cost finishing pieces; the virtual mat does not certify a safe physical play area. |
| R01 | Fifteen existing chemistry source models | Preserve sources, asset IDs, live ownership and established interaction surfaces. |

## Station assembly and visual hierarchy

**Player:** retain the existing 0.90 × 0.50 m adjustable bench and live tools. The optional rear surround and two side pods have an overall maximum envelope of approximately **1.35 × 0.65 m**. The rear strip sits beyond the working top and the pods sit beside it. They do not create another usable top, imply new controls, cover the grip, obstruct elbow movement or prevent seated height adjustment. Their adoption is conditional on reach and sightline checks. Hide them with the digital bench in the existing physical-table mode.

**Raccoon, left front `(-2.15,+1.25)`:** a recognizable analytical balance has a draft shield, a central weighing pan and a compact display/control housing. A notebook and capped bottles support quiet observation and recording. No numerical mass, simulated weighing result or chemical procedure is invented.

**Rabbit, right front `(+2.15,+1.25)`:** a closed benchtop centrifuge, capped sample rack and micropipette holder support a sample-handling scene. The pose emphasizes careful looking, with occasional small head or hand movement. No open rotor, invented readout or dosing result is shown. The older crystal specimen M02 and task lamps remain separate off-camera proposals, not required contents of this station.

**Hedgehog, right rear `(+2.25,-1.20)`:** a supported funnel-and-receiver filtration display, sample rack and notebook form the station. Broad solid quill clumps keep the silhouette readable without thin geometry or fur cards. The station is rewarding to glance at but carries no required instruction.

**North feature wall:** a 2.40 m wide × 0.80 m deep chalk-white enamel and powder blue-gray fume hood with a restrained side control pair, sash rails, pull handle and structural supports makes the room read as a chemistry lab. The canopy reaches 2.35 m and its attached duct reaches the 3.00 m ceiling; simple source-derived duct/service segments are included in F11's allocation. Two wall-mounted blue-gray/white reagent cabinets with navy handles flank the feature bank; high lateral windows stay away from the central backdrop. M04 occupies an outer side of the hood: a magnetic hotplate-stirrer carries a flat-bottom beaker, with a nearby rod and clamp supporting its probe. No condenser or hoses remain. Its center remains a quiet, opaque white surface behind the player's molecule workspace; no busy labels, repeated narrow tubes or flashing displays sit directly behind foreground molecules.

**Left rear and south:** the wash sink with eyewash component, drying rack and tile splashback occupy the left rear; the closed entrance, coat hooks and PPE occupy the south. Reagent cupboards and shelves connect the stations. Keep books to the four planned instances and use at most one small optional personal plant in a rear alcove.

The room is cosmetic background presentation. Ambient researchers remain at their own stations, outside the player's working reach. They do not replace Dr. Mole's functional guidance or become mandatory interaction targets.

## Existing assets to preserve and reuse

The production toolkit already uses broad planes, chunky bevels, restrained asymmetry and shared cream, teal, coral, mustard, mint, paper and ink materials. Those are existing assets, not a prescription to apply bevels uniformly to the new room. Selection of the environment direction does not authorize global recoloring or reshaping of the functional toolkit. Keep a quiet white/ice-blue backdrop directly behind foreground work. Molecule element colors, gloss, scientific labels and measurements remain owned by the existing presentation and content systems.

The 15 reusable source models are Guide, PeriodicTable, Cradle, MatterMaker, ThermalChamber, TemperatureDial, LensDock, WhyLens, ComparisonStand, ReferenceVial, ReactionStation, DiscoveryCabinet, RecoveryTray, Grip and Workbench. Their source-library sum is 4,120 triangles; the largest is ThermalChamber at 664. Deploy the existing tools as gameplay calls for them, rather than filling the environment with permanently active duplicates.

- Editable source and exact bounds: [existing manifest](../ChemistryTools/manifest.json) and [existing production notes](../ChemistryTools/README.md).
- Exported models and cosmetic prefabs: `Assets/DrMole/Art/ChemistryTools/`.
- Runtime ownership: `Assets/DrMole/Presentation/ChemistryToolAssets.cs`, `BenchController.cs` and the individual tool factories.
- Current primitive room: `Assets/DrMole/Presentation/LabEnvironment.cs`; it establishes the existing 6.4 m room envelope, not the finished art.

The existing Guide model is a caption clipboard. `GuideCue.cs` creates instructional markers and a ghost atom, not a reusable modeled mascot. The three ambient species therefore require new character art. The isolated Option 2/Option 3 style studies in `ArtSource/StyleStudies/` are references; neither is adopted production art or authorization to replace the current toolkit.

## Mesh, rig and material rules

Use the user-selected V09 study for construction and purposeful detail, supported by the stove/lounge geometry references, not their domestic palettes. New furniture uses broad planar faces, selective angular corners and modest cosmetic taper while worktops, modular interfaces and interaction surfaces remain level and precise. Model clearly visible handles, control knobs, drawer/door seams, fume-hood sash rails, support brackets and apparatus clamps. Keep enough depth and separation for these parts to read in stereo. Avoid generic bare cubes, uniformly rounded toy forms, thin decorative edge loops and tiny screws or seams that disappear at headset resolution. Shape vessel curves for their intended viewing distance, retaining necks, lips and stoppers. Close curves can start around 16–24 radial segments and small distant curves around 8–12, then be judged visually; these are provisional authoring starting points rather than measured reference topology. Critters keep clear coat edges, goggle frames, paws and expressive faces using angular planes.

Use chalk-white enamel, powder blue-gray cabinets, desaturated blue equipment, navy/petrol fittings and cool-gray structure throughout the new environment, with restrained teal/amber accents. The following swatches are **authoring references for the approved image direction**. Final material values still require in-scene tuning and do not replace scientific element colors:

| Proposed role | Swatch |
| --- | --- |
| Chalk-white enamel and neutral backdrop | `#F2F5F4` |
| Powder blue-gray cabinet panels | `#9DAFBC` |
| Desaturated laboratory blue | `#66899F` |
| Deep petrol/navy fittings | `#344D5A` |
| Cool metal gray | `#A9B6C2` |
| Restrained teal accents | `#70A8A5` |
| Small amber bottle accents | `#C08A38` |

Use cool gray for unpainted structural accents. Preserve the existing gameplay materials until a separately agreed migration; scientific element colors and live sample state remain authoritative. Earlier domestic mustard/red/burgundy palettes remain excluded; muted blue-gray laboratory colors follow the current selected direction.

Use matte enamel, restrained specular response and gentle ambient occlusion. Broad neutral lighting and soft contact shadows should reveal the angular shapes and purposeful details while keeping the white surfaces clean. Avoid amber color casts, dense crevice shading and prominent cinematic light shafts. Do not bake the stove reference's render grain into asset textures. Optional atmosphere cannot obscure hands, molecule colors or live labels.

Each researcher targets **4,500 triangles**, with **6,000 as a cap**, **20–24 bones maximum**, one skinned renderer and one material. Include the outfit in the character count; the separately inventoried goggles remain in the total even if their geometry is joined into the character for a single renderer. This is conservative accounting: a generated character may already include goggles within its own cap, so the manifest can temporarily count them twice until actual imported geometry is measured. Prefer one modest common rig pattern where anatomy permits, without forcing rabbit ears or a raccoon tail into inappropriate shapes. No fur strands, transparent hair cards, cloth simulation or procedural crowd AI.

Author short idle, observe/work and pause/record loops. Avoid synchronized repetition across animals. A reduced-motion option uses a settled attentive pose and suppresses decorative apparatus motion. Do not tie ambient animation to actual chemistry state or imply an experiment has succeeded. The standing heights are approximately 0.85 m for raccoon, 1.00 m for rabbit including ears, and 0.68 m for hedgehog; scale their props and benches to match.

Use `ENV_SHARED` for the broad room/furniture palette, `PROP_ATLAS` for small prop colors and simple marks, and `CRITTER_ATLAS` for all three researchers and PPE where practical. These labels identify planned material families, not existing textures. Begin with solid colors or small shared atlases and add texture detail only when the review shows a benefit. Reserve the 32 MiB resident environment allocation provisionally as 8 MiB for prop/character textures, 20 MiB for lightmaps and 4 MiB contingency; verify the actual imported formats and resident memory in each target build.

Most vessel appearances should use opaque faceted glass suggestions, restrained painted highlights, inset specimen windows or an opaque silhouette. Real translucent rendering remains reserved for gameplay that requires it. Avoid multiple overlapping glass surfaces in background racks and the fume hood. No realtime refraction, opaque-texture scene copies, planar mirrors or dense screen-filling dust are required for the proposed look.

The 202 instances are planned assembly counts, not a plan for 202 separate render submissions. Composite instances such as P13 contain multiple repeated components already included in their triangle allocation. Consolidate nonmoving geometry into several spatially bounded chunks sharing material families; retain useful culling boundaries around room quadrants and stations. Reuse meshes and materials. SRP Batcher compatibility alone does not guarantee fewer draws, and runtime dynamic geometry must not be accidentally included in static groups. Light probes, reflection probes, lightmaps, mild fog and sparse optional dust are Unity scene resources rather than additional Meshy objects; measure their costs separately.

## Approval and production sequence

1. **Review the full-room translation:** V09 geometry/detail and the V10 full-room direction were approved by the user on 2026-11-10. The subsequent explicit pack-v01 approval covers the named individual designs.
2. **Approve each design image:** create a clear image of each unique source design before its 3D production. Review coherent families together where useful, but record explicit accepted asset IDs. Furniture sheets show unobstructed front/side/three-quarter silhouettes and scale. Characters show consistent front/side/back proportions and outfit. All 49 new source rows and 62 selected images are now `APPROVED_FOR_3D` under the explicit [pack decision](Inputs/v01/APPROVAL.md). Future unapproved designs remain `PENDING_IMAGE_APPROVAL` until accepted. Blender-authored derivatives also require an approved visual design; they do not need redundant Meshy calls.
3. **Generate approved silhouettes:** after user approval, use Meshy for selected furniture, apparatus and characters. One whole-room generation is not a production asset strategy. Do not start any paid or complete 3D generation before the relevant image approval. Keep source image/task identifiers with the resulting asset record.
4. **Clean and construct in Blender:** retopologize, remove hidden/internal geometry, repair normals and intersections, unify proportions, consolidate materials, construct precise modular pieces, rig characters, and author reduced-motion poses. Keep editable source files outside Unity's `Assets` tree. Preserve the existing tool source files and asset IDs.
5. **Assemble the full room in Unity:** place every approved family and all three stations, retain the functional workbench and conditional tools, bake lighting, configure probes and modest atmospheric settings, and author cosmetic motion. Maintain the VR/MR mode boundary rather than adding environment behavior to chemistry contracts.
6. **Validate and finish:** check imported dimensions, pivots, source triangle totals, material slots, animation bounds, seated/standing sightlines and foreground reading contrast; use the existing supported CLI for integration and tests. Profile representative worst views with the actual toolkit, molecule load, menus and ambient motion. Validate PICO first and Quest separately. Complete any needed optimization and visual polish across the entire room before calling the environment finished.

The earlier C01 raccoon design image was generated and inspected: Meshy `text-to-image` task `01a1b887-d990-7023-9ddd-80debab1601f`. It is superseded by the white-and-blue C01 design in the v01 input-image pack and is **not approved**. The new C01 design is `APPROVED_FOR_3D` through pack v01, and the user has requested its Meshy production. The pack decision covers all named designs; it does not approve unseen variants or establish any generated model result.

Production records approved image paths and decisions, Meshy task provenance, Blender source/export paths, measured GLB counts and outstanding device checks in [Production/v01/manifest.json](Production/v01/manifest.json). The planning CSV retains source proposals, depiction roles and approval states; it is distinct from the measured production manifest.

## Current validation status

The user-requested [asset image pack v01](Inputs/v01/README.md) now supplies 62 individual PNGs covering all 49 new source families: 32 Meshy candidates, 29 Blender-first construction references and one window backdrop. Compound sources have separate components without multiplying the source-family triangle allocation. Exact prompts and source-image provenance are in `Inputs/v01/batches/`; every selected image is `APPROVED_FOR_3D` under [APPROVAL.md](Inputs/v01/APPROVAL.md). The original R01 gameplay tools receive no replacement images. Image coverage, uniqueness, decoding and visual inspection **passed**; this is not validation of reconstructed topology.

Inventory arithmetic and source ownership review: **passed**. Forty-nine new source designs and 15 existing sources are accounted for; all new rows are approved for production. All planned new instance caps sum to 79,824 triangles, below the 90,000 regular environment allowance. Actual GLB and planned-placement measurements are in [delivery verification](Production/v01/audits/delivery-verification.json). Runtime draw submissions, transparency cost and target performance remain unmeasured.

Meshy production is **authorized** by the explicit pack approval. All 32 initial jobs succeeded. Prepared GLBs, Blender sources, actual previews and cleanup provenance are in `Production/v01`; Unity integration and target/device acceptance remain separate. This art-source delivery changes no runtime files, existing art, scenes or materials.

V10 handoff caveats: the foreground furniture is a style illustration rather than a scale-accurate replacement bench; round-bottom shelf glassware needs an unobtrusive support; graduation marks are not verified calibrations; and the illustrated glass treatment still needs an approved lightweight implementation. Equipment is cosmetic unless separately implemented against verified application contracts. No biochemical outcome, control behavior or headset qualification is implied by the image.
