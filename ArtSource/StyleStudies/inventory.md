# Isolated style-study inventory

This is a render-only reference for style options 2 and 3, captured from the working app on 2026-11-07. It is not a migration plan or authorization to replace app assets. Existing source, imported assets, scenes, prefabs, settings and dirty worktree changes must remain unchanged. Study generators, temporary assets, rendered images and notes belong only in new isolated study folders. Do not run the existing art generators: their output paths replace app assets.

## Isolation baseline

`isolation-baseline.json` records SHA-256 hashes for every file in `Assets`, `Packages`, `ProjectSettings`, `tools/art`, `ArtSource/BubbleMenu` and `ArtSource/ChemistryTools`: 1,355 files totaling 31,024,187 bytes at capture. It also records the initial Git HEAD and dirty/untracked status. The current working bytes, including uncommitted files, are the preservation baseline; restoring from HEAD would lose existing work. `Library`, `Temp`, `Logs`, `obj`, `artifacts` and `ArtSource/StyleStudies` are outside this capture. Final isolation verification should compare every captured path/hash and check those six roots for newly added or missing files. Study files themselves are intentionally outside the watched roots.

No Unity, Blender, build, device, or behavioral validation was run to create this inventory. The source materials' earlier validation reports concern the working app, not the new style studies. A static render cannot validate headset comfort, stereo readability, gesture targeting, motion or performance.

One-off preservation check, run from the repository root after the studies finish (read-only; never update the baseline to make this pass):

```sh
python3 - <<'PY'
from pathlib import Path
import hashlib, json, os, sys
b = json.loads(Path('ArtSource/StyleStudies/isolation-baseline.json').read_text())
expected = b['files']
current = {p.as_posix(): p for root in b['roots']
           for p in Path(root).rglob('*') if p.is_file() or p.is_symlink()}
missing = sorted(set(expected) - set(current))
added = sorted(set(current) - set(expected))
changed = []
for name in sorted(set(expected) & set(current)):
    p = current[name]
    data = os.readlink(p).encode() if p.is_symlink() else p.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected[name]['sha256']:
        changed.append(name)
print(json.dumps(dict(captured=len(expected), current=len(current),
                      changed=changed, missing=missing, added=added), indent=2))
sys.exit(bool(changed or missing or added))
PY
```

## Source map

- Runtime composition and exact tool titles/blurbs: `Assets/DrMole/App/LabBootstrap.cs`, especially `BuildLab` and `BuildHandMenu`.
- Tool ownership, grips, storage and cards: `Assets/DrMole/Presentation/Toolkit.cs`.
- Home/settings/access: `Assets/DrMole/Presentation/TitleScreen.cs`, `LabSettings.cs`.
- Circular menu and bubble input: `Assets/DrMole/Presentation/HandMenu.cs`, `BubbleButton.cs`, `BubbleVisual.cs`, `BubbleTrash.cs`.
- Scientific content: `Assets/DrMole/Content/Resources/DrMoleContent/lab-content.json` and `periodic-table.json`; semantic atom colors: `Assets/DrMole/Presentation/LabTheme.cs`.
- Existing art: `ArtSource/ChemistryTools/manifest.json`, `README.md`; `ArtSource/BubbleMenu/manifest.json`, `README.md`.
- Product constraints: relevant layout/accessibility sections of `docs/EXPERIENCE.md`; chemical invariants in `docs/CHEMISTRY.md` and `docs/FEATURES.md`. Existing runtime code is the authority for the controls currently available.

## Fifteen chemistry models and their live roles

Models are full size in meters, Y-up and front toward local -Z, using existing factory origins. Grip is the exception: its mesh is normalized and sized by the original grip parent. Each has a source at `ArtSource/ChemistryTools/{Key}.blend`, FBX at `Assets/DrMole/Art/ChemistryTools/Models/{Key}.fbx`, and cosmetic prefab at `Assets/DrMole/Art/ChemistryTools/Prefabs/Tool_{Key}.prefab`. Runtime instances are named `Chemistry Art - {Key}`. These assets contain only meshes/materials; live labels, glass, liquid, molecules, masks, controls and interaction stay in runtime factories. The seven cosmetic palette keys are cream, teal, coral, mustard, mint, paper and ink; these do not replace scientific element colors.

| Key | Actual role and geometry/readout constraints | Runtime owner in `Assets/DrMole/Presentation/` |
| --- | --- | --- |
| Guide | Live caption clipboard. Original panel .46 × .17 m, face tilted -15° X; text remains clear on its front. Menu fallback at (.19, -.105, -.005); grip (-.06, -.105, 0), width .25 m. This floating guide does not snap to bench. | `GuidePanel.cs` |
| PeriodicTable | Actual 118-element tile board, 18 columns at 25 mm pitch, 22 mm tiles; board tilt +55° X. Two-row family key and separate element facts/charge panel must remain legible. Grip (0, .006, -.105), width .30 m, in front of the key. Housing extends below root; bench placement lifts the whole assembly by its support point, rather than shifting tiles separately. | `PeriodicTable.cs`, `ElementPanel.cs`, `Toolkit.cs` |
| Cradle | Construction cradle beneath editable molecule. Original base diameter .12 m; docking center (0, .10, 0), detection radius .07 m. Do not turn this into a sealed container or obstruct detachable atoms. Grip (0, .006, -.075), width .10 m. | `WorkspacePresenter.cs` |
| MatterMaker | Model-to-sample pad, not a chemical synthesis machine. Pad diameter .14 m, rim .155 m, target (0, .06, 0); model rests on pad before sample appears. Grip (0, .004, -.09), width .12 m. | `ChemistryStations.cs` |
| ThermalChamber | Housing around live transparent vessel (diameter .12 m, height .18 m; bottom .012, top .192 m), liquid and revealed molecule field. Readout at (0, .25, 0), width .24 m. Front temperature dial at (0, .07, -.13). Preserve the open view into chamber. Grip (0, .006, -.085), width .12 m. | `ChemistryStations.cs` |
| LensDock | Base/support for the Why Lens; .10 × .06 m footprint before decorative shape. Docked lens center is .15 m above dock, giving its handle 1 cm clearance. Grip (0, .004, -.04), width .10 m. | `WhyLens.cs` |
| WhyLens | Handheld companion to LensDock, with an open .12 m aperture/reveal mask and outer rim about .132 m. Handle runs down to -.14 m below disc center. Keep aperture transparent/open; inspector is a separate live card. Read-only molecular inspection copy is not a new editable inventory item. | `WhyLens.cs`, `LensInspector.cs` |
| ComparisonStand | Two real comparison samples on .30 × .09 m base. Vial roots (±.075, .01, .015); spawned editable comparison models (±.11, .10, -.13). Grip (0, .004, -.055), width .26 m. | `ComparisonStand.cs` |
| ReferenceVial | Reused twice on ComparisonStand. Glass diameter .06 m, height .08 m; fill diameter .054 m, original fill height .03 m; label centered .10 m above root, width .14 m. Glass/fill and phase labels remain dynamic. | `ComparisonStand.cs` |
| ReactionStation | .46 × .22 m tray and .42 × .22 m equation/ledger board centered around (0, .26, .10). Preserve Previous/Next, Load reactants, React controls, balanced equation, atom/charge ledger and working tray. Grip (0, .004, -.105), width .20 m. | `ReactionStation.cs` |
| DiscoveryCabinet | Six live saved cards in two columns × three rows, plus Previous/Next/Find/Edit. Cards can be pulled to restore a saved state; do not invent the user's saved records or progress. Back about .18 × .24 m. Grip (0, .004, -.03), width .16 m. | `DiscoveryCabinet.cs` |
| RecoveryTray | .18 × .12 m return basin; recovered atoms sit above it at about y=.05 m. Grip (0, .004, -.07), width .15 m. Leave actual atoms recognizable and reachable. | `LabContext.cs` |
| TemperatureDial | Chamber part, diameter .09 m and depth .03 m, pointer toward +Y at neutral, front toward -Z. Existing runtime knob performs its 270° sweep; mounted art compensates for the existing nonuniform parent scale and X rotation. Show pointer attached to knob, not floating independently. | `ChemistryStations.cs` |
| Grip | Shared cosmetic grasp handle fitted to ten tool grips, preserving original collider width × .012 × .014 m. Bench handle is separately scaled. Do not imply each miniature card contains interactive duplicate grips. | `Toolkit.cs`, `BenchController.cs` |
| Workbench | Optional digital top, .90 × .50 m and .03 m thick; live adjustable legs remain separate. Physical-table mode hides digital top, trim, art and legs. Default lab has workbench off. | `BenchController.cs`, `BenchPlacement.cs` |

Exact cosmetic mesh bounds from the current manifest (local XYZ; meters except normalized Grip) are included for camera framing, not to redefine behavioral geometry:

| Key | Minimum XYZ | Maximum XYZ |
| --- | --- | --- |
| Guide | -0.2525, -0.0976, -0.0285 | 0.2450, 0.0994, 0.0464 |
| PeriodicTable | -0.2515, -0.0595, -0.0605 | 0.2525, 0.1513, 0.2257 |
| Cradle | -0.0564, 0.0000, -0.0527 | 0.0564, 0.0900, 0.0527 |
| MatterMaker | -0.0875, 0.0000, -0.0770 | 0.0875, 0.0180, 0.0740 |
| ThermalChamber | -0.0715, 0.0000, -0.1160 | 0.0715, 0.2240, 0.0686 |
| LensDock | -0.0500, 0.0000, -0.0315 | 0.0500, 0.0420, 0.0315 |
| WhyLens | -0.0686, -0.1400, -0.0135 | 0.0686, 0.0686, 0.0111 |
| ComparisonStand | -0.1545, 0.0000, -0.0510 | 0.1545, 0.0150, 0.0530 |
| ReferenceVial | -0.0323, 0.0000, -0.0330 | 0.0323, 0.0855, 0.0330 |
| ReactionStation | -0.2405, 0.0000, -0.1495 | 0.2405, 0.3845, 0.1190 |
| DiscoveryCabinet | -0.1030, 0.0000, -0.0170 | 0.1090, 0.2560, 0.0340 |
| RecoveryTray | -0.0950, 0.0000, -0.0655 | 0.0950, 0.0210, 0.0660 |
| TemperatureDial | -0.0435, -0.0435, -0.0195 | 0.0435, 0.0435, 0.0150 |
| Grip | -0.5000, -0.5000, -0.5000 | 0.5000, 0.5000, 0.5000 |
| Workbench | -0.4540, -0.0320, -0.2590 | 0.4540, 0.0000, 0.2540 |

There are ten actual Toolkit entries, in enum/card order: Guide, PeriodicTable, Cradle, MatterMaker, ThermalChamber, WhyLens, ComparisonStand, DiscoveryCabinet, RecoveryTray, ReactionStation. LensDock and handheld WhyLens form one entry. ReferenceVial, TemperatureDial and Grip are supporting parts; Workbench is separately controlled. Existing Toolkit miniature views use static render-only copies of the assembled live tools, fit within 28 × 24 × 28 mm.

## Twenty bubble assets and exact menu meaning

Each prefab is `Assets/DrMole/Art/BubbleMenu/Prefabs/Bubble_{Key}.prefab`; sources are `ArtSource/BubbleMenu/{Key}.blend`. The Home asset's user-facing action is **Main menu**, not a separate duplicate Home action. Undo/Redo are also reused for paging. Hover actions below are copied from the current source manifest.

| Key | Live label/action | Authored hover action |
| --- | --- | --- |
| Home | Main menu | The large hinged door opens invitingly, pauses, and closes |
| Toolkit | Toolkit | Lid opens while the spanner peeks out |
| ConfirmBench | Confirm bench | Check stamps down onto the confirmed bench |
| Experiments | Experiments | Flask swirls gently as three reagent bubbles rise |
| Hint | Hint | Bulb nods and its idea sparkles twinkle in sequence |
| EndExperiment | End experiment | Completed result receives a confident check-mark stamp |
| Workbench | Workbench on / Workbench off | Flask gives a little welcoming hop and notebook tilts |
| Electrons | Electrons on / Electrons off | Electrons orbit the nucleus at staggered phases; decorative symbol, not a scientific model |
| Undo | Undo; Previous page | Arrow turns slightly backward and gently returns |
| Redo | Redo; Next page | Arrow turns slightly forward and gently returns |
| Reset | Reset | Loop completes one clockwise turn while the separate sprout grows |
| Undock | Undock | Sample lifts clear of its cradle beneath an upward arrow |
| Compare | Load comparison | The two specimens take alternating turns presenting themselves |
| SaveDiscovery | Save discovery | Discovery card settles into the archive then rises for the next loop |
| SkipTour | Skip tour | Chevrons step forward in a quick sequential invitation |
| WaterTour | Water tour | Water droplet bounces softly and squashes on its mint ripple |
| Hints | Hide hints / Show hints | Book pages fan open while its guiding star twinkles |
| MoveBench | Move bench | Bench glides left then right to demonstrate repositioning |
| SwapHands | Swap hands | Left and right hands wave in alternating greeting |
| Trash | Contextual delete molecule / put tool away | The hinged dome tips open invitingly, then reseats; Ready/Cancel/Dispose are separate actions |

Regular bubbles are 65 mm diameter. The palm menu puts at most eight actions on a .115 m-radius ring above the palm; 50 mm Previous/Next bubbles and a concise page count sit inside. Actions whose conditions are false are absent, not disabled filler. The current ring is not a permanent wall of all twenty models. Default menu hand is left palm; it can switch to right. Controller menu input and a small Guide Menu button provide fallback; the latter opens the ring 12 cm toward the viewer to keep it clear of the guide panel.

Hover: bubble and icon grow slightly; shell turns teal and glows/pulses; icon performs its authored action. Tooltip appears only after more than two seconds of continuous highlighted hover. Selection pops the bubble with sound, then commits the selected action. Reduced motion suppresses continuous bobbing/pulse/wobble while preserving readable state feedback. Focus loss, tracking loss, pause or dismissal cancels pending interaction. Static concept sheets can show resting/hover/selected frames without claiming animation verification.

Trash is contextual, shown while moving an eligible molecule, tool or handheld lens. Near the active disposal region, its lid opens, bubble becomes red and expands. Dragging away cancels and retains the item. Releasing while ready commits; a visual snapshot shrinks into the can with a swoosh, lid closes and shell pops. Tools are put away for reuse; molecule removal is undoable. Do not show a permanent Trash palm action, immediate deletion on proximity, or disposal of a read-only inspection copy.

## Actual UI states for the two studies

### Home and new-lab confirmation

Current panel is about .50 × .38 m. Exact heading: **Dr. Mole's Lab**. Subtitle: **Build molecules with your hands and see what they do.** Controls: **New Lab**, conditional **Load Lab**, **Settings**. With no save, the Load position instead reads **No saved lab yet**. When a save exists, New Lab first opens **Start a new lab?**, explains replacement, and offers **Start new lab** / **Cancel**. Title view hides the working lab and palm menu. If a study shows a decorative backdrop, identify it as presentation styling rather than a live saved lab.

### Settings and access

Settings rows are **Workbench**, **Menu hand**, **Water tour**, **Name labels**, **Electrons**, **Sound**. Values respectively are On/Off, Left palm/Right palm, On/Off, On/Off, On/Off, volume percentage with minus/plus in 10% steps. Footer controls: **Back**, **Access**. There is one lab sound volume; do not invent separate narration/music/effects sliders.

Access page heading: **Access and comfort**. Rows: **Text size** Normal/Large, **Reduced motion** Off/On, **Posture** Standing/Seated, **Reach** Normal/Short, **Hints** On/Off; **Back**. Large text is 1.3×. Default settings are workbench off, left palm, water tour off, labels on, electrons off, volume 100%, normal text, reduced motion off, standing, normal reach and hints on. Preserve semantic text labels and visible states rather than representing these only with unfamiliar icons.

### Toolkit

A grabbable title bar, **Toolkit** heading, **Close**, and ten cards in three columns/four rows. Each card has a title, short description, static miniature, **Take out** or **Bring here**, and conditional **Put away** when already out. Exact titles and descriptions:

| Title | Description |
| --- | --- |
| Guide | Dr. Mole's tips and lab status. |
| Periodic table | Pinch a bright tile and pull to take an atom. |
| Construction cradle | Dock a model to pull atoms off it. |
| Matter Maker | Rest a model on the pad to make a sample. |
| Thermal chamber | Heat or cool a sample with the dial. |
| Why Lens | Hold near a model or the chamber. |
| Comparison stand | Same atoms, different structure. |
| Discovery Cabinet | Saved experiments as cards. |
| Recovery tray | Lost atoms come back here. |
| Reaction station | Turn molecules into new ones; atoms are counted. |

### Palm action visibility

`Ready` means the guide is past PlaceBench. The ordered action set is: Confirm bench (bench can confirm); Toolkit (ready and panel closed); Experiments (ready and library closed); Hint (active experiment has hints left); End experiment (experiment exists); Workbench on/off (current opposite state); Electrons on/off (current opposite state); Undo (ready); Redo (ready and redo exists); Reset (ready); Undock (model docked); Load comparison (ready); Save discovery (ready); Skip tour (tour before Sandbox); Water tour (Sandbox); Hide hints (enabled and next hint exists) / Show hints (disabled or all completed); Move bench (bench on and movable); Swap hands (ready); Main menu (ready). Show the correct current page rather than fitting every conditional variant at once.

### Other real panels

- Experiment library: two columns of actual catalog titles/questions/status, Start or Replay and Close. Existing titles include **Water up close**, **Same atoms, different structure**, **Double and triple bonds**, **From gases to water**, **Boiling vs reacting**. Do not imply locked levels, scores or completion that do not exist in the chosen sample state.
- Element facts: actual element symbol/name/atomic number/mass and supported charge choices. The live periodic table includes reference-only elements as well as buildable ones. Preserve that distinction.
- Bench placement: **Use this table**, **Use digital bench**, **Find my table**, **Confirm**. Digital bench is a fallback; a fabricated room/passthrough render should be labeled concept, not device evidence.
- Guide: contextual instructions/status and the Menu fallback, rather than a decorative blank panel. Lens inspector, thermal readout, reaction ledger and saved cards are live data surfaces with clear space for text.

## Minimal truthful chemistry for render scenes

The safest complete specimen is the existing water graph from `lab-content.json`: one O and two H, two single O–H bonds, bent geometry. Existing catalog coordinates in Å are O=(0,0,0), H=(.7574,-.5867,0), H=(-.7574,-.5867,0). Atom-color source is `LabTheme.AtomColor`: H=(.78,.84,.90), C=(.19,.23,.29), O=(1,.025,.08); connectors are sky blue (.18,.66,.86). Cosmetic tool colors can change in a style experiment without reassigning those scientific meanings. The decorative Electrons or Undock menu models are not evidence of scientific electron orbitals or an actual chemical graph.

Safe water chamber labels at the real initial profile are **Water sample**, **25.0 °C (298.15 K)**, **Pressure fixed at 101.325 kPa**, **Liquid. Some surface molecules escape: evaporation.**, and **Molecules stay intact. Motion sped up, not to scale.** An empty chamber may instead say **Thermal chamber** / **Empty: make a sample first.** Boiling/evaporation keeps H₂O intact; do not depict H₂/O₂ being produced by heating. Matter Maker is a model-to-sample teaching step, not a claim of real chemical synthesis.

The existing comparison is ethanol (CH₃–CH₂–OH) versus dimethyl ether (CH₃–O–CH₃), both C₂H₆O. At 25 °C and 101.325 kPa, the app labels ethanol Liquid and dimethyl ether Gas. If shown, use their existing complete catalog graphs, not identical decorative shapes with different names. Representative molecule counts and spacing are explanatory, not physical scale.

The first reaction is **Hydrogen + oxygen → water** with **2 H₂ + O₂ → 2 H₂O**. Atom ledger is H 4→4, O 2→2; total charge 0→0. Keep **Load reactants**, **React**, and the footer **Virtual demonstration. Not instructions for real chemistry.** Do not invent reaction procedures, apparatus conditions or numerical yields.

Use the existing `periodic-table.json` for any visible tile facts; never fill a plausible-looking table with arbitrary symbols/numbers. H/Hydrogen/1, O/Oxygen/8 and C/Carbon/6 suffice for small closeups. Keep saved discoveries empty or clearly label invented demonstration cards as illustrative; do not imply the user has saved or completed content. An optional global caption **Visual style study — not a live app capture** distinguishes new offline scenes from verified runtime screenshots.
