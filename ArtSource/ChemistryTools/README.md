# Chemistry tool models

Production Village Lab tool skins adapted from the selected Option 3 study. Rounded
toy wood, warm ceramic shoulders, thick cream shelves, mint frames and paper labels
give the tools a coherent miniature laboratory character. These are original metric
meshes, not scaled copies of the study renders. Scientific colors, labels and chemistry
state remain owned by the existing molecule, sample and element presentation.

The approved exceptions are protected: **Dr. Mole/Guide, Workbench and the original
Grip remain unchanged**. The default generator exports twelve restyled tools and a
separate `VillageGrip`, while retaining the three protected entries and asset bytes.

## Editable assets

Each model has an editable `.blend` source here, an FBX under
`Assets/DrMole/Art/ChemistryTools/Models/`, and a cosmetic Unity prefab under
`Assets/DrMole/Art/ChemistryTools/Prefabs/`. `manifest.json` records descriptions, triangle
counts, palette colors and exact bounds. The generator is `tools/art/chemistry_tools.py`.

| Model | App use |
| --- | --- |
| Guide | Preserved legacy catalog key; current Dr. Mole character is unchanged |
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
| Grip | Preserved original grip for Dr. Mole and the workbench |
| Workbench | Preserved digital tabletop and its existing runtime legs |
| VillageGrip | Wooden handle and leaf-green sockets for the other tools |

Full models use meters, existing factory origins and Unity-local coordinates. The Blender
authoring helper maps `(x, y, z)` to `(x, z, y)` for Unity's FBX handedness conversion. The Unity import wrapper applies the
established FBX orientation correction and checks four axis probes plus all metric bounds.
`Grip` and `VillageGrip` are normalized unit meshes sized by their existing parents. There is no bubble
fitting, idle bobbing or automatic resizing applied to full-size tools.

Rigid geometry is consolidated, with a maximum of 3,000 triangles per model. Ten new
`VillageTool_` materials use the Option 3 palette; the seven original `Tool_` materials
remain unchanged for protected assets. New manifest colors are normalized sRGB, and
Blender shader colors use the corresponding linear values. No external textures, fonts, paid dependencies, armatures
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
chemistry state. The manifest now contains sixteen model keys. Unity import and target
build validation are coordinated separately; source export alone does not establish
runtime or headset acceptance.

## Regeneration

From the repository root, using the existing local Blender and Unity CLI:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python-exit-code 1 --python tools/art/chemistry_tools.py
unity run . --timeout 300 --log-file artifacts/chemistry-tools/import.log --no-tail -- -executeMethod DrMole.Editor.ChemistryToolAssetBuilder.Build
```

For a targeted visual revision, append `-- --only ModelName` to the Blender command,
then run the Unity builder again. `--only Guide`, `Grip`, or `Workbench` is rejected;
the default also excludes them. Their existing manifest entries are retained, and
source/export hashes are checked before and after generation. Existing eligible asset
GUIDs are preserved by overwriting the same export paths without changing `.meta` files.

Read-only source validation:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python-exit-code 1 --python ArtSource/ChemistryTools/audit_source.py
```

## Village source validation

The 2026-11-08 Village export and read-only source audit both exited 0. The sixteen-source
set contains 9,172 triangles total, with a maximum of 1,116 triangles per model. All
meshes have closed manifold components, nonzero face areas, positive signed volume,
identity transforms, matching manifest bounds and the four expected axis probes.
New materials have distinct names and verified sRGB-to-linear conversion. VillageGrip
occupies exactly the normalized unit bounds. Protected source/export bytes passed the
generator guard; the recorded workbench/grip baseline hashes and FBX metadata also match.

Machine-readable results are in `source-audit.json`. Exact export/audit logs are
`artifacts/village-lab/chemistry-tools-blender.log` and
`artifacts/village-lab/chemistry-tools-source-audit.log`. Current Unity integration,
PICO/Quest builds and headset results are reported by the root Village validation task.

## Previous generation validation

The following records describe the earlier full-size tool integration, not validation
of the new Village meshes. Unity validates axis probes, metric bounds, triangle counts,
material bindings and the absence of interaction components. The five `ChemistryToolArtTests`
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
