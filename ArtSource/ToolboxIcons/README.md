# Dedicated Toolbox inventory illustrations

Nine original 3D relief icons use bold brown silhouette borders, chunky pastel color
regions, broad rounded corners and small off-white reflections. Their proportions follow
the supplied cartoony inventory direction. They are purpose-built UI symbols, not shrunken
copies of the functional laboratory stations.

The complete set is PeriodicTable, Cradle, MatterMaker, ThermalChamber, WhyLens,
ComparisonStand, DiscoveryCabinet, RecoveryTray and ReactionStation. Dr. Mole keeps his
existing static icon. No world tool, character, workbench, chemistry data or scientific
presentation is changed by this generator.

The three-ball model, pastel bottle regions, thermometer and bubbling flasks are decorative
symbols. They provide no element identification, specimen contents, measurement, equation,
reaction outcome or instructions. There is no text within the exported icons.

## Source and import contract

- Editable source: one `.blend` per icon in this directory.
- Export: `Assets/DrMole/Art/ToolboxIcons/Models/{name}.fbx`.
- Manifest: `manifest.json`, using the chemistry-art model/material schema.
- Units: `normalized icon units`; no relation to physical station dimensions.
- Coordinates: Unity `(x,y,z)` maps to Blender `(x,z,y)`. Export uses `-Z` forward / `Y` up;
  Unity applies the established 180-degree Y wrapper. The finished front faces Unity `-Z`.
- Exact axis probes: Origin `(0,0,0)`, AxisRight `(.1,0,0)`, AxisUp `(0,.1,0)`,
  AxisForward `(0,0,.1)`. Probes are excluded from model bounds.
- One consolidated rigid mesh per icon, with shared material submeshes and identity
  transforms. No textures, colliders, armatures, animations or scripts.
- Materials use the isolated `ToolboxIcon_` prefix. Manifest RGBA colors are normalized
  sRGB; Blender Principled base colors use the corresponding linear values.
- Budget: at most 4,000 triangles per icon. This version totals 14,912 triangles, with
  a maximum of 2,976 for the periodic-table illustration.

## Regeneration

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python tools/art/toolbox_icons.py
```

Append `-- --only WhyLens --no-render` for a targeted asset revision. Append
`-- --render-only` to rebuild the contact sheet without rewriting model exports or their
manifest. The generator imports only geometry helper functions from
`tools/art/chemistry_tools.py`; it never invokes that generator's preparation/export paths.

`contact-sheet.blend` is the separate review scene, with a front-on orthographic camera
matching the runtime facing direction. `contact-sheet.png` shows all nine illustrations.
Review-scene title fonts are loaded from the local system and are not bundled or exported.

## Validation

The authoring step rejects excessive triangle counts, open/nonmanifold components,
zero-area faces or negative aggregate signed volume before writing an export. A separate
read-only source audit checks the saved files and their manifest:

```sh
/Applications/Blender.app/Contents/MacOS/Blender --background --python-exit-code 1 --python ArtSource/ToolboxIcons/audit_source.py
```

The first generation completed all nine exports, then its contact-sheet append failed
because Blender does not append from its current source file. The render path now saves
the review scene before appending meshes; the render-only retry leaves exports untouched.
The front readback identified a small coplanar fork-joint artifact in Cradle; a slightly
forward wooden joint cap removes it. The targeted Cradle export and final contact-sheet
render use `-- --only Cradle`, recorded in `cradle-refinement.log`. Saved-source audit
passed again after that final export, with 1,520 triangles in Cradle.

Actual logs are `generation.log`, `contact-sheet-render.log`, `cradle-refinement.log`,
and `source-audit.log`; the machine-readable final source results are `source-audit.json`.
Unity import, runtime layout, interaction and target/device validation are separate from
these source checks and are reported by the integration owner.
