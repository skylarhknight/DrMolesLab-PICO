# Unity laboratory export preparation

This export contains the 59 approved static components. The independent `Critters/`
pipeline owns the three characters. Production GLBs and editable source art remain
unchanged. `manifest.json` maps stable component/source IDs to FBXs and measured bounds.

Use the repository FBX import settings: file units, globalScale 1, imported normals,
no cameras/lights/animation/colliders, and an authored-geometry wrapper rotated 180 degrees
around Unity Y. Validate the four 0.1m probes and manifest bounds after actual Unity import.
Remove probe transforms only after validation. Geometry, triangles and colors passed a
Blender FBX roundtrip; this does not claim Unity or headset validation.

All opaque solids share `VRLab_Environment`, using linear vertex COLOR_0 and white base
color/map. The shader must not decode vertex colors again. The exporter decodes sampled
sRGB palette PNGs once; original glTF vertex colors remain linear. `A08` alone retains its
original sRGB backdrop PNG and uses `VRLab_WindowBackdrop`. No large atlas or per-model
solid material is necessary. Each report includes distinct linear color samples for an
Editor-side import check. Generate UV2 for baked lightmaps in Unity; UV0 is retained.

Reproduce from repository root using installed Blender:
`/Applications/Blender.app/Contents/MacOS/Blender --background --threads 4 --python-exit-code 1 --python tools/art/vr_lab_unity_export.py`
