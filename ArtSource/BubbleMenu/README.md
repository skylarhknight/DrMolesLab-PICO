# Bubble menu miniatures

The production family now follows the approved **Village Lab** direction: cozy low-poly
pottery and carved-wood toy forms, softened corners, chunky proportions, cream paper,
leaf green, mint, peach, berry, sky blue and butter yellow. The designs are adapted from
our editable [Village Lab study](../StyleStudies/Option3/generator.py) and retain the
existing purposeful hover animations. No third-party models, textures, fonts or audio
are included in these Blender sources. No character or mascot geometry is added.

All new palette materials use the `VillageBubble_` prefix. Existing `Bubble_*`, tool,
workbench and Dr. Mole materials stay separate. The three workbench navigation icons
are small UI sculptures; they do not modify the protected actual workbench model.

Regenerate all editable sources and Unity exports from the repository root:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/bubble_icons.py
```

To regenerate only these three icons while retaining the complete existing manifest:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/bubble_icons.py -- --only Undo Redo Reset
```

Use full generation when changing shared geometry helpers or palette values that affect
other icons. Targeted generation requires an existing complete twenty-icon manifest.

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
| Electrons | Three decorative electrons orbit a berry-and-butter nucleus |
| Undo | Connected left-pointing berry arrow turns slightly backward and returns |
| Redo | Mirrored right-pointing berry arrow turns slightly forward and returns |
| Reset | Leaf-green circular arrow turns clockwise around a separate growing sprout |
| Undock | Molecular sculpture lifts from its docking cradle |
| Compare | Sky and mint corked specimen vials take turns presenting themselves |
| SaveDiscovery | Star-marked specimen card settles into an archive |
| SkipTour | Two substantial chevrons step forward in sequence |
| WaterTour | Sky-blue water droplet bounces above a mint ripple |
| Hints | Book pages fan open and a guiding star twinkles |
| MoveBench | Workbench glides between directional arrows |
| SwapHands | Cream mittens with peach and mint cuffs wave in turn |
| Trash | Hollow peach pottery bin opens its hinged cream lid |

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
sheets, idle/hover arrow review PNGs, 180 frames for a six-second Home/Trash motion reel,
and 90 frames for a three-second Undo/Redo/Reset hover study. These are Unity Editor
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

Arrow correction (2026-11-05): Undo and Redo now use one closed, beveled outline each,
with a tangent arrowhead connected to the shaft and exact mirrored directions. Their
hover actions turn 12 degrees in the indicated direction and return without an opposite
swing. Reset has its own clockwise circular arrow and a smaller, separate mint sprout;
the head stays outside the center throughout the full turn. Only these three Blender
sources and FBX files were re-exported. The twenty-icon set now totals 6,266 triangles
(maximum 640); all baked geometry still fits radius 0.43. Existing asset IDs and 63
clip ranges remain unchanged.

Commands actually run for this correction:

```sh
python3 -m py_compile tools/art/bubble_icons.py
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/bubble_icons.py -- --only Undo Redo Reset
unity run . --timeout 300 --log-file artifacts/bubble-menu/build-render.log --no-tail -- -executeMethod DrMole.Editor.BubbleAssetBuilder.BuildAndRender
unity test . --mode PlayMode --filter DrMole.Tests.BubbleVisualTests --output artifacts/tests/bubble-visual-playmode.xml --timeout 240
ffmpeg -hide_banner -loglevel error -y -framerate 30 -i artifacts/bubble-menu/arrow-motion-frames/%04d.png -c:v libx264 -crf 19 -pix_fmt yuv420p -movflags +faststart -t 3 artifacts/bubble-menu/arrow-motion.mp4
git diff --check
```

Blender export, Unity build/render and focused PlayMode tests **PASSED** (30/30,
2026-11-05 20:36 UTC). Both arrow review PNGs passed visual inspection; the three-second
H.264 preview is `artifacts/bubble-menu/arrow-motion.mp4`. PICO and Quest APK/device
checks remain **NOT_RUN**; this correction was validated in the shared Editor only.
The source/document whitespace check passed. The full `git diff --check` reported only
Unity's generated blank `m_Name: ` fields in the preview scene; the serialized scene
was left as written by Unity.

## Live app integration (2026-11-06)

The assets now have a player runtime path. `Assets/DrMole/Resources/BubbleAssets.asset`
references all twenty existing prefabs, retaining their GUIDs and including their meshes,
materials, shaders, animations and audio in both PICO and Quest builds. The existing Unity
build preflight regenerates and validates this catalog. No Inspector wiring or package
installation is required. The separate art-review scene stays outside shipping Build Settings.

`Presentation/HandMenu.cs` uses eight 65 mm action bubbles per circular page, with two 50 mm
paging bubbles and a page indicator. It preserves every conditional action, the palm/controller
entry paths and the guide's Menu button. `BubbleButton.cs` routes actual XRI hover/poke/select
and ray-trigger input into the art: hover enlarges/tints/animates, a tooltip waits for more
than two continuous seconds, and selection pops before executing the existing action.
Input is locked during the pop; close, disable, focus loss, pause and tracking loss cancel it.

`Presentation/BubbleTrash.cs` appears for registered tool grips, the handheld Why Lens and
workspace molecule grabs. The target stays fixed during each grab and accounts for short
reach, seated mode and handedness. The grip/held atom must move at least 4 cm into the ready
zone; release must follow a displayed ready frame. Retreat, cancellation, ownership changes,
tracking loss, focus loss, pause, recentering and stale molecule revisions do not dispose.
Tools return through `Toolkit.PutAway`, keeping the same reusable instance and companions;
the handheld lens also returns its inspection copy. Molecules use the explicit undoable
`GraphCommand.RemoveModel(atomId)` with the captured revision. A non-interactive renderer
snapshot shrinks into the can only after the owning command succeeds, then the lid closes
and bubble pops. Snapshots are cleaned up on completion and interruption.

The composition root enables trash only during the active lab. Tooltip, volume and reduced
motion settings remain shared with the rest of the app. Read-only inspection copies, saved
cards, dispensers, panels and the workbench retain their existing ownership and interactions.

Integration sources: `Assets/DrMole/Presentation/{BubbleAssets,BubbleButton,BubbleTrash,HandMenu,
BubbleVisual,Toolkit,WhyLens,WorkspacePresenter,LabContext}.cs`, `Assets/DrMole/App/LabBootstrap.cs`,
`Assets/DrMole/Domain/GraphEditor.cs`, and the existing bubble asset builder/build checks.
Tests cover graph identity/undo, actual XRI callbacks and cancellation, the handheld lens,
runtime art inclusion, and real `LabMain` menu actions. Latest evidence and target results
are recorded in `docs/STATUS.md` and `artifacts/bubble-menu/integration/`.

Commands run from the repository root for the integration:

```sh
unity run . --timeout 300 --log-file artifacts/bubble-menu/integration/catalog.log --no-tail -- -executeMethod DrMole.Editor.BubbleAssetBuilder.BuildRuntimeCatalog
unity test . --mode EditMode --filter DrMole --output artifacts/tests/bubble-integration-editmode.xml --timeout 300
unity test . --mode PlayMode --filter DrMole --output artifacts/tests/bubble-integration-playmode.xml --timeout 420
unity build . --target Android --execute-method ProjectBuilder.BuildPico -o artifacts/pico/bubble-integration/dr-mole.apk --log-file artifacts/bubble-menu/integration/build-pico.log --no-tail
unity build . --target Android --execute-method ProjectBuilder.BuildQuest -o artifacts/quest/bubble-integration/dr-mole.apk --log-file artifacts/bubble-menu/integration/build-quest.log --no-tail
```

Runtime catalog generation and compilation **PASSED**. Shared tests **PASSED**: 345/345
EditMode and 86/86 PlayMode, including `LabMain` action execution and fourteen actual-XRI
trash cases. Live menu and ready-trash renders in `artifacts/bubble-menu/integration/`
were visually checked. The guide fallback popup was moved in front of its supporting panel
after the first render exposed occlusion. Headset/emulator checks are **NOT_RUN** because
`adb devices -l` returned no connected devices.

PICO and Quest ARM64 development APK builds both **PASSED** using the existing build methods.
APK inspection confirmed their target-specific package IDs and native plugin isolation:
PICO contains its PXR runtime without Meta's OVR/MetaX plugins; Quest contains OVR/OpenXR
without PICO/PXR native plugins. Build preflight validated all twenty runtime bubble entries
for both targets. The build process restored source project settings and removed its temporary
test resources. APK hashes, package inspection and exact commands are recorded in
`artifacts/bubble-menu/integration/verification.md`. These are development builds, not
store-signed release or on-device results. Palm activation, poke depth, controller rays,
reach comfort, stereo rendering, tooltip readability, audio and frame time still need
PICO/Quest headset acceptance.

## Village Lab production revision (2026-11-08)

The twenty sculpture IDs, existing FBX paths and `.meta` GUIDs, `Icon > Float` hierarchy,
`DoorHinge`, `LidHinge`, `IntakeAnchor`, all 63 clip names/ranges and the rest/animated
radius limits are retained. The Home door, toolkit lid and spanner, book pages, arrows,
comparison vials and trash lid keep real transform actions. Undo and Redo use the tested
connected tangent-head silhouette with exact mirrored directions; Reset retains its
clockwise turn. The trash can has an actual hollow interior and an intake point below
its mouth, so the approved disposal animation remains spatially coherent.

The material palette is independently named `VillageBubble_Cream`, `VillageBubble_Paper`,
`VillageBubble_Leaf`, `VillageBubble_Mint`, `VillageBubble_Peach`, `VillageBubble_Berry`,
`VillageBubble_Sky`, `VillageBubble_Butter`, `VillageBubble_Wood`, `VillageBubble_WoodLight`,
`VillageBubble_Ink` and `VillageBubble_Plum`. The manifest records normalized sRGB values
and exact hexes; the Blender material nodes explicitly convert them to linear RGB.
Matte materials remain texture-free. Original shared palette assets are not overwritten.

Source validation **PASSED**: Python AST, all twenty IDs/order and all 63 clip ranges
match the preceding production manifest. Blender 5.2.3 LTS full generation and a final
targeted hint-book pass both exited 0:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python tools/art/bubble_icons.py
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python tools/art/bubble_icons.py -- --only Hints
```

The final set totals **16,682 triangles**, maximum **1,972** per icon. Every generated
animation frame fits the existing 0.43 radius limit. A separate read-only Blender
pass loaded all twenty saved sources and checked their root IDs, triangle counts,
isolated material namespace and Home/Trash pivot/intake presence. Its geometry review
sheet passed visual inspection. The source/document whitespace check passed.
Unity import, runtime tests and target/device evidence are owned by the coordinated
integration validation; the earlier dated entries above describe their own revisions.
