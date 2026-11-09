# VR laboratory asset production plan

Design proposal revised 2026-11-08. **No new 3D assets are approved or generated.** The current direction is a clean **blue and white chemistry laboratory**, now with richer apparatus, layered storage and station-specific dressing. The user rejected the previous examples' color palettes. The stove reference supplies angular modeling and purposeful visible detail only; its colors are not a palette reference. [Room concept v07](concepts/room-concept-v07.png) develops v06 and is the current pending design image. Earlier warm room and geometry examples grant no approvals. The measured layout remains in force; the inventory below is the numeric baseline and does not yet cost every addition pictured in v07.

### V07 additions to reconcile before asset production

Most new visual richness can use existing F01–F05/F11 cabinetry, P01–P08 jars/racks/notebooks/trays/PPE, M01–M05 apparatus, L02 task lamps, and P11/P12 clock/drying rack. Varied arrangements need no independent generation per instance. New components and instance-count changes still need allocation before importing the final set.

| V07 detail | Inventory action required |
| --- | --- |
| Four-pipette holder/rack | Add a separately reviewed source family; existing P06 trays/blunt tools do not cover it. |
| Wall service panel, valves, short hose and analog gauge | Either add a source family or expand a named F11 component allocation. Do not duplicate the live TemperatureDial as ambient equipment. |
| Narrow specimen case, sample boxes, folded cloth and utensil holder | Review derivation from existing cabinet/prop sources; account for any distinct source geometry and additional instances. |
| Richer condenser, column, fittings and more visible cabinet layers | Reassess M04/F11 and affected furniture allocations after individual design approval. Simplify internal transparent geometry for runtime where appropriate. |

The **45 sources / 185 instances / 52,402 target triangles / 74,154 summed caps** below remain the prior inventory baseline, not a newly estimated or measured v07 total. Keep the overall environment budgets as constraints during this reconciliation. All new details remain pending image approval; the room image is not blanket asset approval.

Enamel counters, reagent storage, a fume hood, distillation glassware, a centrifuge, filtration and wash-up equipment establish the room's identity. Keep the reference's visible handles, control knobs, drawer seams, sash rails and structural supports. These details explain how an object is built and used. Avoid both featureless cubes and indiscriminate microdetail; books, personal plants and domestic furnishings do not lead the composition.

Every new asset must pass the [geometry checklist](DESIGN.md#geometry-approval-checklist): angular box/slab construction, clear equipment-specific parts, readable vessel profiles, supported connectors and character planes. Keep useful secondary geometry instead of deleting every detail. Existing numeric allocations are planning allowances, not detail quotas; the manifest totals are unchanged and are not measured output geometry.

The machine-readable production inventory is [asset-manifest.csv](asset-manifest.csv). Each new row is one unique source design, not a separate Meshy request for every placed instance. Dimensions are proposed bounding boxes in meters, written width/height/depth. Station coordinates use `(x,z)`, with north at `z=+3.20`. Final geometric bounds are checked after Blender cleanup.

## Scope and counts

| Accounting group | Unique source designs | Placed instances | Target triangles | Per-asset cap total |
| --- | ---: | ---: | ---: | ---: |
| New room, furniture, props and three critters | 45 | 185 | 52,402 | 74,154 |
| Existing chemistry tool set, grouped reuse review | 15 | One source set; conditional deployment | 4,120 | 4,120 |

The first row counts all proposed instances simultaneously, including the optional bench surround and single optional plant. It is an authoring estimate, not an imported-mesh measurement or a per-frame GPU result. The second row is only the source-library sum: live repeated grips, reference-vial instances, Toolkit miniatures, bubble shells, molecules, UI and dynamic chemistry add their own runtime costs. Do not sum 4,120 into the room budget and describe the result as the full game's render cost.

The room envelope remains **6.40 × 6.40 × 3.00 m**. The plan allocates up to **90,000 regular visible environment triangles**, with **120,000 as the hard environment ceiling**, excluding the existing interactive toolkit and gameplay. Planned per-asset cap totals fit below the regular ceiling, leaving room for necessary topology repairs and assembly details. Added render submissions should target **60 or fewer**, and resident environment textures plus lightmaps should target **32 MiB or less**. These are provisional production budgets, not guarantees for any headset; PICO profiling is the primary acceptance gate and Quest is checked separately.

## Complete asset families

| IDs | Family and purpose | Production treatment |
| --- | --- | --- |
| A01–A06 | Wall, corner, lower panel, trim, floor and ceiling modules | Blender-authored modular geometry following approved design images; angular planes, readable panel joints and selective cut corners. |
| A07–A10 | Narrow feature windows, distant view inserts, entrance and tiled splashbacks | Side-strip windows frame the central laboratory feature; opaque backdrops and painted grout keep rendering simple. |
| F01–F04 | Enamel base/corner cabinets, reagent shelves and chemical storage cabinet | Shared proportions, trim and material family; derivatives come from approved masters. |
| F05–F06 | Three small laboratory benches and three perches | One bench and one perch source, scaled modestly to each animal; no player seating instruction. |
| F07–F08 | Optional player bench rear surround and side pods | Cosmetic pieces fitted around the existing working surface, without a duplicate functional top. |
| F09–F11 | Entrance coat rail, wash sink and north-wall fume hood | Strong laboratory silhouettes; no simulated safety systems or water plumbing. |
| L01–L02 | Pendant and task lamps | Two white-shaded pendant instances and three station lamps; baked light pools with no assumed extra shadowed realtime lights. |
| P01–P06 | Reagent jars, flasks, sample racks, four reference books, notebooks and instrument trays | Small coherent collection; transforms and palette variations create repetition without extra source assets. |
| P07–P12 | Goggles, hanging coats, one optional small plant, lab plaques, clock and drying rack | PPE and wash-up details establish use; no kitchen food or dishware; no plant-heavy decoration. |
| M01–M05 | Balance, sealed crystal specimen, filtration stand, distillation assembly and compact centrifuge/mixer | Decorative apparatus motifs, distinct from the live chemistry tools and their state. |
| C01–C03 | Raccoon, rabbit and hedgehog researchers | Three separate designs; retopologize and rig in Blender after image approval. |
| E01–E02 | Vent grille and subdued player-station mat | Low-cost finishing pieces; the virtual mat does not certify a safe physical play area. |
| R01 | Fifteen existing chemistry source models | Preserve sources, asset IDs, live ownership and established interaction surfaces. |

## Station assembly and visual hierarchy

**Player:** retain the existing 0.90 × 0.50 m adjustable bench and live tools. The optional rear surround and two side pods have an overall maximum envelope of approximately **1.35 × 0.65 m**. The rear strip sits beyond the working top and the pods sit beside it. They do not create another usable top, imply new controls, cover the grip, obstruct elbow movement or prevent seated height adjustment. Their adoption is conditional on reach and sightline checks. Hide them with the digital bench in the existing physical-table mode.

**Raccoon, left front `(-2.15,+1.25)`:** a balance and clamp/cylinder/stand motif share an enamel bench. A notebook and stoppered jars support quiet measurement observation and recording. The animal can inspect, pause and make a small note. There is no second distillation display at this station and no depicted chemical recipe, burning flame or timed procedure.

**Rabbit, right front `(+2.15,+1.25)`:** a closed compact centrifuge/mixer and sealed faceted crystal specimen sit beneath a task lamp. The pose emphasizes careful looking, with occasional small head or hand movement. The crystal does not need to grow and the centrifuge does not need a visible spinning rotor.

**Hedgehog, right rear `(+2.25,-1.20)`:** a supported funnel-and-receiver filtration display, sample rack and notebook form the station. Broad solid quill clumps keep the silhouette readable without thin geometry or fur cards. The station is rewarding to glance at but carries no required instruction.

**North feature wall:** a 2.40 m wide × 0.80 m deep white enamel and laboratory-blue fume hood with visible navy controls, sash rails, pull handle and structural supports makes the room read as a chemistry lab. The canopy reaches 2.35 m and its attached duct reaches the 3.00 m ceiling; simple source-derived duct/service segments are included in F11's allocation. Two blue-and-white reagent cabinets with navy handles flank the feature bank, with narrow side windows kept away from the central backdrop. The single distillation/condenser display M04 occupies one side of the hood. Its center remains a quiet, opaque white surface behind the player's molecule workspace; no busy labels, repeated narrow tubes or flashing displays sit directly behind foreground molecules.

**Left rear and south:** the wash sink with eyewash component, drying rack and tile splashback occupy the left rear; the closed entrance, coat hooks and PPE occupy the south. Reagent cupboards and shelves connect the stations. Keep books to the four planned instances and use at most one small optional personal plant in a rear alcove.

The room is cosmetic background presentation. Ambient researchers remain at their own stations, outside the player's working reach. They do not replace Dr. Mole's functional guidance or become mandatory interaction targets.

## Existing assets to preserve and reuse

The production toolkit already uses broad planes, chunky bevels, restrained asymmetry and shared cream, teal, coral, mustard, mint, paper and ink materials. Those are existing assets, not a prescription to apply bevels uniformly to the new room. The November 8 environment revision does not authorize global recoloring or reshaping of the functional toolkit. Keep a quiet white/ice-blue backdrop directly behind foreground work. Molecule element colors, gloss, scientific labels and measurements remain owned by the existing presentation and content systems.

The 15 reusable source models are Guide, PeriodicTable, Cradle, MatterMaker, ThermalChamber, TemperatureDial, LensDock, WhyLens, ComparisonStand, ReferenceVial, ReactionStation, DiscoveryCabinet, RecoveryTray, Grip and Workbench. Their source-library sum is 4,120 triangles; the largest is ThermalChamber at 664. Deploy the existing tools as gameplay calls for them, rather than filling the environment with permanently active duplicates.

- Editable source and exact bounds: [existing manifest](../ChemistryTools/manifest.json) and [existing production notes](../ChemistryTools/README.md).
- Exported models and cosmetic prefabs: `Assets/DrMole/Art/ChemistryTools/`.
- Runtime ownership: `Assets/DrMole/Presentation/ChemistryToolAssets.cs`, `BenchController.cs` and the individual tool factories.
- Current primitive room: `Assets/DrMole/Presentation/LabEnvironment.cs`; it establishes the existing 6.4 m room envelope, not the finished art.

The existing Guide model is a caption clipboard. `GuideCue.cs` creates instructional markers and a ghost atom, not a reusable modeled mascot. The three ambient species therefore require new character art. The isolated Option 2/Option 3 style studies in `ArtSource/StyleStudies/` are references; neither is adopted production art or authorization to replace the current toolkit.

## Mesh, rig and material rules

Use the latest stove reference for angular construction and purposeful detail, not for its colors. New furniture uses broad planar faces, selective angular corners and modest cosmetic taper while worktops, modular interfaces and interaction surfaces remain level and precise. Model clearly visible handles, control knobs, drawer/door seams, fume-hood sash rails, support brackets and apparatus clamps. Keep enough depth and separation for these parts to read in stereo. Avoid generic bare cubes, uniformly rounded toy forms, thin decorative edge loops and tiny screws or seams that disappear at headset resolution. Background flasks use readable 8–10-sided profiles, retaining their necks, lips and stoppers. Critters keep clear coat edges, goggle frames, paws and expressive faces using angular planes.

Use white enamel, clean laboratory blue, ice-blue panels, navy controls and cool-gray structure throughout the new environment. The following swatches are **nonbinding proposals pending image review**, not approved colors or replacements for scientific element colors:

| Proposed role | Swatch |
| --- | --- |
| White enamel and neutral backdrop | `#F7FAFD` |
| Ice-blue panels and gentle contrast | `#DCECF6` |
| Main laboratory blue | `#569DCD` |
| Deep-blue cabinet/support accents | `#2E71A8` |
| Navy handles, knobs and readable fittings | `#233E59` |

Use cool gray for unpainted structural accents. Preserve the existing gameplay materials until a separately agreed migration; scientific element colors and live sample state remain authoritative. Rejected warm or muted palettes from earlier examples must not reappear as the new room's design prescription.

Use matte enamel, restrained specular response and gentle ambient occlusion. Broad neutral lighting and soft contact shadows should reveal the angular shapes and purposeful details while keeping the white surfaces clean. Avoid amber color casts, dense crevice shading and prominent cinematic light shafts. Do not bake the stove reference's render grain into asset textures. Optional atmosphere cannot obscure hands, molecule colors or live labels.

Each researcher targets **4,500 triangles**, with **6,000 as a cap**, **20–24 bones maximum**, one skinned renderer and one material. Include the outfit in the character count; the separately inventoried goggles remain in the total even if their geometry is joined into the character for a single renderer. This is conservative accounting: a generated character may already include goggles within its own cap, so the manifest can temporarily count them twice until actual imported geometry is measured. Prefer one modest common rig pattern where anatomy permits, without forcing rabbit ears or a raccoon tail into inappropriate shapes. No fur strands, transparent hair cards, cloth simulation or procedural crowd AI.

Author short idle, observe/work and pause/record loops. Avoid synchronized repetition across animals. A reduced-motion option uses a settled attentive pose and suppresses decorative apparatus motion. Do not tie ambient animation to actual chemistry state or imply an experiment has succeeded. The standing heights are approximately 0.85 m for raccoon, 1.00 m for rabbit including ears, and 0.68 m for hedgehog; scale their props and benches to match.

Use `ENV_SHARED` for the broad room/furniture palette, `PROP_ATLAS` for small prop colors and simple marks, and `CRITTER_ATLAS` for all three researchers and PPE where practical. These labels identify planned material families, not existing textures. Begin with solid colors or small shared atlases and add texture detail only when the review shows a benefit. Reserve the 32 MiB resident environment allocation provisionally as 8 MiB for prop/character textures, 20 MiB for lightmaps and 4 MiB contingency; verify the actual imported formats and resident memory in each target build.

Most vessel appearances should use opaque faceted glass suggestions, restrained painted highlights, inset specimen windows or an opaque silhouette. Real translucent rendering remains reserved for gameplay that requires it. Avoid multiple overlapping glass surfaces in background racks and the fume hood. No realtime refraction, opaque-texture scene copies, planar mirrors or dense screen-filling dust are required for the proposed look.

The 185 instances are layout counts, not a plan for 185 separate render submissions. Consolidate nonmoving geometry into several spatially bounded chunks sharing material families; retain useful culling boundaries around room quadrants and stations. Reuse meshes and materials. SRP Batcher compatibility alone does not guarantee fewer draws, and runtime dynamic geometry must not be accidentally included in static groups. Light probes, reflection probes, lightmaps, mild fog and sparse optional dust are Unity scene resources rather than additional Meshy objects; measure their costs separately.

## Approval and production sequence

1. **Resolve room direction:** review the pending v06 blue-and-white chemistry-lab image against the latest stove geometry/detail reference, overall layout, purposeful equipment detail, scale and foreground readability. Earlier example palettes were rejected. A room overview is not blanket approval for every asset design.
2. **Approve each design image:** create a clear image of each unique source design before its 3D production. Review coherent families together where useful, but record explicit accepted asset IDs. Furniture sheets show unobstructed front/side/three-quarter silhouettes and scale. Characters show consistent front/side/back proportions and outfit. Every new row remains `PENDING_IMAGE_APPROVAL` until the user approves that design. Blender-authored derivatives also require an approved visual design; they do not need redundant Meshy calls.
3. **Generate approved silhouettes:** after user approval, use Meshy for selected furniture, apparatus and characters. One whole-room generation is not a production asset strategy. Do not start any paid or complete 3D generation before the relevant image approval. Keep source image/task identifiers with the resulting asset record.
4. **Clean and construct in Blender:** retopologize, remove hidden/internal geometry, repair normals and intersections, unify proportions, consolidate materials, construct precise modular pieces, rig characters, and author reduced-motion poses. Keep editable source files outside Unity's `Assets` tree. Preserve the existing tool source files and asset IDs.
5. **Assemble the full room in Unity:** place every approved family and all three stations, retain the functional workbench and conditional tools, bake lighting, configure probes and modest atmospheric settings, and author cosmetic motion. Maintain the VR/MR mode boundary rather than adding environment behavior to chemistry contracts.
6. **Validate and finish:** check imported dimensions, pivots, source triangle totals, material slots, animation bounds, seated/standing sightlines and foreground reading contrast; use the existing supported CLI for integration and tests. Profile representative worst views with the actual toolkit, molecule load, menus and ambient motion. Validate PICO first and Quest separately. Complete any needed optimization and visual polish across the entire room before calling the environment finished.

The earlier C01 raccoon design image was generated and inspected: Meshy `text-to-image` task `01a1b887-d990-7023-9ddd-80debab1601f`. It is now **pending restyle review** for the current blue-and-white palette and angular, purposefully detailed modeling direction and is **not approved**. Its manifest status stays `PENDING_IMAGE_APPROVAL`; no raccoon 3D model has been requested. Room concept v06 is pending approval; previous examples are not the accepted visual direction. Neither image grants approval for any other asset.

Later production should record approved image paths and decisions, Meshy task/source provenance, Blender source/export paths, measured imported mesh counts, target results and outstanding device checks. The current manifest contains proposals, the completed 2D image task reference and approval state only; it does not fabricate completed 3D asset metadata.

## Current validation status

Inventory arithmetic and source ownership review: **passed**. Forty-five new unique source designs and 15 existing sources are accounted for; all new rows remain pending image approval. All planned new instance caps sum to 74,154 triangles, below the proposed regular environment allowance.

Meshy 3D generation, Blender asset production, Unity scene assembly, PICO/Quest builds and headset checks: **not run**, because this deliverable is the design/production inventory and the user requires design-image approval before assets are generated. No runtime files, existing art, scenes or materials are changed by this inventory.
