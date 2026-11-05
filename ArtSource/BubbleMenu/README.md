# Bubble menu miniatures

An original family of sculpted paper miniatures: chunky tapered volumes, broad folded
planes, slightly asymmetric proportions, thick creased ribbons, and a matte palette of
cream, terracotta coral, teal, mustard and mint. Each miniature is built as real geometry;
it remains dimensional when viewed from an angle. The shape treatment draws from the
large planes and playful proportions observed in [Sneepsnorp3D's papercraft gallery](https://sneepsnorp3d.com/shop/papercraft).
No third-party models, textures, fonts or audio are included in these Blender sources.

Regenerate all editable sources and Unity exports from the repository root:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/bubble_icons.py
```

The `.blend` files stay here so Unity does not invoke its Blender importer. Unity reads
the individual FBX files in `Assets/DrMole/Art/BubbleMenu/Models`. Existing Unity `.meta`
files are not changed by regeneration. `manifest.json` records the exact palette, mesh
counts, triangle counts, export paths and clip ranges produced by the script.

All files use a 30 fps timeline and the hierarchy `Icon > Float > sculpture/part pivots`.
The rest pose fits inside a radius of at most 0.325 asset units; the surrounding bubble
has a radius of 0.5. Every baked animation frame is sampled, and an unanimated root
scale keeps the entire miniature within a radius of 0.43, including the open trash lid.
The manifest records each icon's measured animated radius and any additional fit scale.
The intended shell diameter is 65 mm, with a shared prefab scale of 0.065.
Blender's front is negative Y with Z up; FBX export uses negative Z forward and Y up.
Unity's presentation prefab rotates the unanimated `IconWrapper` by 180 degrees around
Y so the sculpture's front faces the viewer at negative Z. Keep this correction on
the wrapper; the exported animation hierarchy retains its authored axes and curves.
Static mesh parts sharing a rigid parent are joined to reduce renderer count. All
materials are texture-free. All motion is transform animation without armatures.

| Clip | Frames | Behavior |
| --- | --- | --- |
| Idle | 1–121 | Seamless 4-second gentle bob and turn |
| Hover | 131–191 | Seamless 2-second action unique to the icon |
| Activate | 201–219 | 0.6-second anticipation, spring and shrink for shell pop |
| Ready (Trash) | 231–240 | Lid opens in 0.3 seconds; hold final pose |
| Cancel (Trash) | 251–260 | Open lid closes in 0.3 seconds; item is retained |
| Dispose (Trash) | 271–300 | Lid holds open for suction, then closes before shell pop |

The FBX contains a single baked take. Unity must create clips from these ranges,
accounting for whether the imported take reports its first frame as zero or one.
Only Idle and Hover loop. Reduced-motion presentation can use Idle's first frame,
Hover's middle frame and Ready's final frame without running continuous movement.
The runtime owns bubble tint, scale, glow, pulsation, tooltips, sound, item movement,
selection, cancellation and destruction. These files do not delete application data.

| Miniature | Purposeful hover action |
| --- | --- |
| Home | Cottage door opens, holds, then closes |
| Toolkit | Toolbox lid opens and the spanner peeks out |
| ConfirmBench | A golden check stamps down onto the bench |
| Experiments | Flask swirls and reagent bubbles rise |
| Hint | Idea bulb nods while its three sparkles twinkle |
| EndExperiment | The results clipboard receives a completion check |
| Workbench | Flask gives a welcoming hop and notebook tilts |
| Electrons | Three decorative electrons orbit a coral nucleus |
| Undo | Teal arrow winds backward and returns |
| Redo | Coral arrow winds forward and returns |
| Reset | Mustard loop rotates around a growing sprout |
| Undock | Molecular sculpture lifts from its docking cradle |
| Compare | Round and square specimens take turns presenting themselves |
| SaveDiscovery | Star-marked specimen card settles into an archive |
| SkipTour | Two substantial chevrons step forward in sequence |
| WaterTour | Teal water droplet bounces above a mint ripple |
| Hints | Book pages fan open and a guiding star twinkles |
| MoveBench | Workbench glides between directional arrows |
| SwapHands | Coral and teal hands wave in turn |
| Trash | Hollow ribbed bin opens its hinged cream lid |

The electron and molecule sculptures are navigation symbols, not chemistry models.

## Unity assembly and review

From the repository root, with the project closed in the Editor:

```sh
python3 tools/art/bubble_audio.py
unity run . --timeout 300 --log-file artifacts/bubble-menu/build-render.log --no-tail -- -executeMethod DrMole.Editor.BubbleAssetBuilder.BuildAndRender
unity test . --mode PlayMode --filter DrMole.Tests.BubbleVisualTests --output artifacts/tests/bubble-visual-playmode.xml --timeout 240
```

Run the Blender command above first after changing sculpture geometry or animation.
The builder preserves existing asset GUIDs, imports 63 named clips, remaps the palette
to shared URP materials, creates twenty `Bubble_*.prefab` assets, and saves
`Assets/DrMole/Art/BubbleMenu/BubbleMenuPreview.unity`. The scene is deliberately absent
from shipping Build Settings. Existing `LabMain`, `HandMenu`, tool ownership and chemistry
commands are not changed by this asset stage.

Open **DrMole > Bubble Art > Open model and motion preview** in Unity. Enter Play Mode
to hover/click the gallery with a mouse, switch among the catalog, three circular menu
pages and trash state study, or inspect the reduced-motion variant. The eight-slot
page is a layout study; palm anchoring, XR selection, final reach dimensions and real
trash commit/cancel integration are follow-up work. The preview's trash example is a
dummy sculpture and does not delete lab data.

`BubbleVisual` is cosmetic. `SetHovered` scales shell and icon together; `SetTrashReady`
opens/red-tints the can, with retreat returning to idle. `PlayDisposal` shows a dummy
intake for 0.45 seconds, lid closure for 0.30 seconds, then a 0.30-second pop. The
presentation handles listener volume, reset/reuse and reduced-motion poses. Real
selection and deletion must be accepted by their owning systems before success cues
play. Tooltips can use the existing `Tooltip.Dwell(2f)` when integrating the live menu.

The soap shell uses a shared 3,968-triangle smooth mesh generated by `BubbleAssetBuilder`.
`BubbleFilm.shader` draws clear film, broken cyan/pink/yellow ribbons, a fine pearly rim
and curved white reflections without textures, scene-color copies, depth or bloom. Slow
vertex deformation is bounded by `_WobbleAmplitude` (0.012 by default: at most 1.2% of
radius, or 0.39 mm at the intended size). Normals follow the distorted surface. The
cosmetic `_SurfaceTime` clock stays continuous across hover/trash transitions; reduced
motion freezes its current value and resumes without catching up. Reset/reuse starts
at phase zero. Renderer bounds include the deformation. Models retain their facets.

`tools/art/bubble_audio.py` authors two original quiet mono PCM cues, `BubblePop.wav`
(0.20 seconds) and `TrashSwoosh.wav` (0.48 seconds), without downloaded recordings.

The builder writes `artifacts/bubble-menu/asset-validation.txt`, three PNG contact
sheets and 180 frames for a six-second Home/Trash motion reel. These are Unity Editor
renders. PICO/Quest APK, headset stereo, physical targeting, comfort and GPU-cost
validation remain **NOT_RUN** for this asset stage. The 30 focused PlayMode cases
verify references, visible model-state behavior, continuous surface time, reduced-motion
freeze/resume and an actual rendered silhouette change; they do not verify real deletion.

Final export checkpoint (2026-11-05): all 20 assets imported and the 26 tests passed
again after full-animation bounds fitting, corrected extruded glyph winding, the
lowered water ripple and the downward review-camera tilt. Current `.blend`, FBX,
prefab and rendered files include these fixes. Every authored animation frame is
sampled by Blender; all geometry stays within radius 0.43 inside the 0.5-radius shell.
The trashcan is smaller at rest so its hinged lid also fits comfortably when open.
Its authored `IntakeAnchor` sits inside the can and follows the exported model's fit and
animation; the Unity presenter uses that point for the cosmetic intake endpoint.

Commands actually run for the final exported checkpoint:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/bubble_icons.py
python3 tools/art/bubble_audio.py
unity run . --timeout 300 --log-file artifacts/bubble-menu/build-render.log --no-tail -- -executeMethod DrMole.Editor.BubbleAssetBuilder.BuildAndRender
unity test . --mode PlayMode --filter DrMole.Tests.BubbleVisualTests --output artifacts/tests/bubble-visual-playmode.xml --timeout 240
```

These completed successfully. Earlier C# namespace and batch-mode scene-creation
errors were corrected. Blender's sandboxed Metal startup crash and two approval-review
timeouts were resolved by the user-approved local export/validation run. The final
six-second `artifacts/bubble-menu/bubble-motion.mp4` is H.264/AAC, 1280×720 at 30 fps,
with the original pop/swoosh cues mixed at their presentation times.

Soap-film revision (2026-11-05, supplied visual references): all 20 prefabs now share
the smooth shell and stylized film described above. `BuildAndRender` **PASSED**, followed
by **30/30 PASSED** focused PlayMode tests on the final generated mesh/material. The
commands were the same `unity run` and `unity test` commands above; Blender/audio
regeneration was unnecessary for this revision. Two rebuild attempts waited for other
Unity validation processes to release the project; the subsequent rebuild succeeded.
The contact sheets and motion video were regenerated and visually reviewed. Headset
stereo, PICO/Quest builds, device GPU cost and live menu/trash integration remain unverified.

Papercraft model revision (2026-11-05): all 20 Blender/FBX miniatures were reshaped with
large structural planes and proportion contrast. The cottage has a leaning shell, an
offset folded roof, a clipped door and a porch plant; the toolcase has broad shoulders
and an angular handle; the bin has eight broad sides, four folded ribs and a hollow
cavity. Arrows have creased volume, the book has thick V-fold pages, the hands have
tapered palms/fingers, and leaves/droplet/flasks use asymmetric folded forms. The bin
was made taller/narrower after visual review to keep its trash-can silhouette clear.
The palette keeps seven shared materials with matte surfaces. Preview lighting was
balanced to reveal the facets and keep teal details readable on the dark background.
All 63 clip ranges and existing asset IDs are retained. The revised icons total 5,852
triangles (maximum 640); every baked animation frame still fits radius 0.43.
Final validation **PASSED**: Blender generator, `unity run` with
`DrMole.Editor.BubbleAssetBuilder.BuildAndRender`, and **30/30** focused cases from
`unity test . --mode PlayMode --filter DrMole.Tests.BubbleVisualTests --output artifacts/tests/bubble-visual-playmode.xml --timeout 240`.
The exact Blender/build commands are listed above. Updated PNGs and the six-second
H.264/AAC motion reel were reviewed; original sound cues were retained. PICO and Quest
builds/device checks remain **NOT_RUN**. In particular, final hand-icon readability at
the 65 mm control size requires headset review. Live palm/trash integration is still separate.
