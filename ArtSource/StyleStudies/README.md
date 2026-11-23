# Dr. Mole's Lab — current style and options 2 and 3

Two isolated art-direction experiments requested on 2026-11-07. They contain original,
editable Blender models and offline UI compositions. These study files remain unchanged.
On 2026-11-08 the user selected Village Lab for production UI, icons and tools, explicitly
excluding Dr. Mole and the workbench. The production adaptation lives in
`ArtSource/BubbleMenu/`, `ArtSource/ChemistryTools/` and the Unity presentation sources;
the gallery's "current" column records the pre-selection appearance for comparison.

Open [the comparison gallery](index.html) to compare the current app with both concepts,
or compare it with either option individually. Switch between overviews, model catalogs
and UI/interaction boards. The PNG links below open the full-resolution renders.

The [current-style reference set](Current/README.md) contains unmodified existing Unity
captures of the assembled tools, bubbles and actual screens. These use different lighting
from the offline Blender studies and reflect newer app controls; the comparison is about
visual direction, not identical feature coverage. No app assets or original captures are
modified for the comparison.

| Study | Lab overview | Model catalog | UI and interactions | Settings, comfort, experiments |
| --- | --- | --- | --- | --- |
| **02 — Soft Matter** | [Render](Option2/hero.png) | [Render](Option2/catalog.png) | [Render](Option2/ui.png) | [Render](Option2/ui-details.png) |
| **03 — Village Lab** | [Render](Option3/hero.png) | [Render](Option3/catalog.png) | [Render](Option3/ui.png) | [Render](Option3/ui-details.png) |

## Art direction

**Soft Matter** explores frosted and translucent housings, luminous colored cores,
flowing silhouettes, soft lips and layered glass-like edges. Menus combine soft material
surfaces with crisp typography. It draws on the attached sun/crescent and organic-form
images and the six linked material/shape references.

**Village Lab** explores squat, rounded low-poly tools, wood and ceramic accents, leafy
greens, apricot and berry colors, puffy lettering and cream paper/sticker edges. The
five references inform its cozy retro toy-world direction. It uses original models and
typography, not copied game characters, logos or assets.

Both studies cover the same fifteen chemistry-tool assets and twenty menu-icon designs.
The app inventory and interaction meanings are recorded in [inventory.md](inventory.md).
UI controls reflect that captured inventory; unrelated app changes made concurrently are
not incorporated into these experiments.
Scientific examples use the existing periodic-table data and a bent three-atom water
model. The compositions are visual studies, not captures of a new working app or claims
of headset readability, interaction comfort, animation behavior or GPU performance.

Full reference list and visual observations: [REFERENCES.md](REFERENCES.md).

## Editable source and reproduction

- Option 2 generator: [generate.py](Option2/generate.py). Its Blender files contain
  named tool/icon collections and the hero, catalog and UI compositions. Open
  [hero.blend](Option2/hero.blend) for its main scene.
- Option 3 generator: [generator.py](Option3/generator.py). Open
  [Option3_VillageLab.blend](Option3/Option3_VillageLab.blend) for the editable model
  library and its named render scenes.
- Each option has a `manifest.json` documenting its model set and study scope.
- Option 2 uses static open-door/open-lid poses. Option 3 also retains editable door
  and lid pose keys. The interaction boards are storyboards, not newly integrated
  app interactions or a complete animation-clip set.
- Local system fonts are used to render the studies. No font files or reference images
  are distributed as model inputs.

From the project root, the generation/render commands use the existing local Blender:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python ArtSource/StyleStudies/Option2/generate.py
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python ArtSource/StyleStudies/Option3/generator.py
```

Use `-- --preview` for the Option 2 draft renders and `-- --draft` for Option 3 drafts.
All source, render and intermediate output paths stay inside their respective option
folders. Neither generator writes to Unity's `Assets` folder or the existing art sources.

These files are deliberately not imported into the app. Adopting an option later would
be a separate implementation step with runtime material, interaction and target-device
validation.

Saved-source checks can be repeated without rendering:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python ArtSource/StyleStudies/Option2/audit.py
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python ArtSource/StyleStudies/Option3/generator.py -- --verify
```

These checks reopen the saved Blender sources and write reports only inside the study
folders. They do not validate runtime UI, animation behavior or headset performance.

## Preservation verification

`isolation-baseline.json` captures the existing working bytes of 1,355 files across
`Assets`, `Packages`, `ProjectSettings`, `tools/art`, `ArtSource/BubbleMenu` and
`ArtSource/ChemistryTools`, including uncommitted work. The read-only verification
command is included in `inventory.md`.

Concurrent app edits were detected during the study and preserved; the initial hash
baseline is not replaced to hide those differences. Observations are recorded in
`concurrent-changes.json`. This task's writes are confined to `ArtSource/StyleStudies`.

Final render review, output inventory and separation results are recorded in
[verification.json](verification.json). Unity tests and PICO/Quest builds are not run for
this isolated render-only experiment; no runtime change is being delivered.

The current-style comparison update is recorded separately in
[comparison-verification.json](comparison-verification.json), including copied-image
integrity, gallery controls and preservation of all option 2/3 renders and sources.
