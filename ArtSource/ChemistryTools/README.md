# Chemistry tool models

Original full-size lab models following the requested Sneepsnorp3D-inspired miniature
direction and the existing bubble icon palette. Broad sculpted planes, chunky bevels,
tapered housings and small asymmetries connect the toolkit to the bubble menu. Colors
are matte teal, cream, coral, mustard, mint, paper and dark ink; scientific colors remain
owned by the existing molecule/element presentation.

## Editable assets

Each model has an editable `.blend` source here, an FBX under
`Assets/DrMole/Art/ChemistryTools/Models/`, and a cosmetic Unity prefab under
`Assets/DrMole/Art/ChemistryTools/Prefabs/`. `manifest.json` records descriptions, triangle
counts, palette colors and exact bounds. The generator is `tools/art/chemistry_tools.py`.

| Model | App use |
| --- | --- |
| Guide | Frame and housing around the existing guide text |
| PeriodicTable | Lectern/frame around the live element tiles and key |
| Cradle | Construction dock beneath the editable molecule |
| MatterMaker | Sculpted model-to-sample pad |
| ThermalChamber | Housing around the live glass vessel and contents |
| TemperatureDial | Knob and pointer driven by the existing temperature control |
| LensDock | Why Lens support |
| WhyLens | Open magnifier frame and handle around the existing reveal mask |
| ComparisonStand | Paired sample display base |
| ReferenceVial | Decorative base/collar around each live comparison sample |
| ReactionStation | Reactant tray and frame around the live equation/ledger |
| DiscoveryCabinet | Frame and shelves around the existing saved cards |
| RecoveryTray | Return tray beneath recovered atoms |
| Grip | Shared sculpted handle scaled to the original grip collider |
| Workbench | Digital tabletop; existing height-adjusted legs remain live |

Full models use meters, existing factory origins and Unity-local coordinates. The Blender
authoring helper maps `(x, y, z)` to `(x, z, y)` for Unity's FBX handedness conversion. The Unity import wrapper applies the
established FBX orientation correction and checks four axis probes plus all metric bounds.
`Grip` alone is a normalized unit mesh sized by its existing parent. There is no bubble
fitting, idle bobbing or automatic resizing applied to full-size tools.

Rigid geometry is consolidated, with a maximum of 3,000 triangles per model and seven
shared URP Lit palette materials. No external textures, fonts, paid dependencies, armatures
or copied third-party models are required. The `.blend` sources remain outside `Assets`
so Unity does not invoke Blender implicitly during import.

## Runtime ownership

`Presentation/ChemistryToolAssets.cs` loads the serialized
`Assets/DrMole/Resources/ChemistryToolAssets.asset` catalog. The existing factory for each
tool attaches its matching model, disables superseded primitive renderers and retains the
original colliders, grab registration, labels, tooltip targets, sample centers and docking
anchors. Dynamic glass, liquid, molecules, lens mask and element tiles stay in their
existing code paths. The temperature art inherits the original knob rotation. The digital
tabletop still disappears when using a physical table.

The Toolkit cards also show small static copies of these models, including the reaction
station. They contain render data only, fit within 28 × 24 × 28 mm, and sit in front of
their cards. Opening the Toolkit does not create extra grips, samples or simulations.

Visual review caught two existing placement assumptions that the complete housings exposed:
the lens handle dipped below the dock, and the periodic table's lower key sat below its
root. The lens now rests with 1 cm of handle clearance and redocks within the same 12 cm
radius centered on that visible resting pose. Tools rest using the authored housing's
lowest point, moving the full assembly together. The periodic table's grip sits forward
of the family key; its labels fit their buttons. Data and control coordinates within the
table remain together when it is placed on a workbench.

The asset prefabs contain meshes/materials only: no scripts, colliders, rigidbodies or
chemistry state. The build preflight validates and references all fifteen models for both
PICO and Quest. No manual Inspector wiring is needed.

## Regeneration

From the repository root, using the existing local Blender and Unity CLI:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python-exit-code 1 --python tools/art/chemistry_tools.py
unity run . --timeout 300 --log-file artifacts/chemistry-tools/import.log --no-tail -- -executeMethod DrMole.Editor.ChemistryToolAssetBuilder.Build
```

For a targeted visual revision, append `-- --only ModelName` to the Blender command,
then run the Unity builder again. Existing asset GUIDs are preserved by overwriting the
same source/export paths and using Unity serialization APIs.

## Validation

The source set contains 4,120 triangles total; the largest model is the Thermal Chamber
at 664 triangles. Unity validates axis probes, metric bounds, triangle counts, material
bindings and the absence of interaction components. The five `ChemistryToolArtTests`
exercise the real `LabMain` factories, XRI grips, stowing and reuse, lens docking,
workbench placement, family-key readability, Toolkit miniatures and live chemistry data.
They also render the assembled tools, including filled samples and saved cabinet cards.

Commands used for the shared regression suites and target builds:

```sh
unity test . --mode PlayMode --filter DrMole.Tests.ChemistryToolArtTests --output artifacts/tests/chemistry-tool-art-playmode.xml --timeout 360
unity test . --mode EditMode --filter DrMole --output artifacts/tests/chemistry-tools-editmode.xml --timeout 300
unity test . --mode PlayMode --filter DrMole --output artifacts/tests/chemistry-tools-playmode.xml --timeout 420
unity build . --target Android --execute-method ProjectBuilder.BuildPico -o artifacts/pico/chemistry-tools/dr-mole.apk --log-file artifacts/chemistry-tools/build-pico.log --no-tail
unity build . --target Android --execute-method ProjectBuilder.BuildQuest -o artifacts/quest/chemistry-tools/dr-mole.apk --log-file artifacts/chemistry-tools/build-quest.log --no-tail
adb devices -l
```

Detailed results, APK package/plugin checks and hashes are recorded in
`artifacts/chemistry-tools/verification.md`. The visual contact sheet is
`artifacts/chemistry-tools/tool-catalog.png`, with separate closeups in the same folder.
Shared Editor validation passed: 345/345 EditMode tests and 91/91 PlayMode tests,
including all five new tool-art tests and the final label overflow checks.
PICO and Quest ARM64 development APK builds passed. Package IDs and exclusion of the
opposite vendor's native libraries were checked. No headset was connected, so device
readability, alignment, interaction comfort and frame-time checks are not run.
Headset acceptance remains separate from asset import, Editor tests and APK build success.
