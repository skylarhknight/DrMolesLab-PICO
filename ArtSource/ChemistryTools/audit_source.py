"""Read-only Blender validation of the metric tool sources and protection baseline."""
import hashlib
import json
from pathlib import Path

import bpy
import bmesh

REPO = Path(__file__).resolve().parents[2]
DIRECTORY = REPO / "ArtSource/ChemistryTools"
manifest = json.loads((DIRECTORY / "manifest.json").read_text())
protected = {"Guide", "Grip", "Workbench"}
results = []
for record in manifest["models"]:
    bpy.ops.wm.open_mainfile(filepath=str(REPO / record["sourcePath"]))
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(meshes) == 1, (record["name"], "mesh count")
    obj = meshes[0]
    obj.data.calc_loop_triangles()
    assert len(obj.data.loop_triangles) == record["triangles"] <= 3000
    assert not obj.animation_data and not obj.modifiers
    assert tuple(obj.scale) == (1, 1, 1)
    assert all(abs(v) < 1e-7 for v in obj.location)
    assert all(abs(v) < 1e-7 for v in obj.rotation_euler)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    assert all(e.is_manifold for e in bm.edges), (record["name"], "nonmanifold edge")
    assert all(f.calc_area() > 1e-12 for f in bm.faces), (record["name"], "zero area")
    assert bm.calc_volume(signed=True) > 0, (record["name"], "outward normals")
    bm.free()
    points = [obj.matrix_world @ v.co for v in obj.data.vertices]
    unity_points = [(p.x, p.z, p.y) for p in points]
    low = [min(p[i] for p in unity_points) for i in range(3)]
    high = [max(p[i] for p in unity_points) for i in range(3)]
    assert all(abs(low[i]-record["boundsMin"][i]) < 1e-6 and
               abs(high[i]-record["boundsMax"][i]) < 1e-6 for i in range(3))
    for probe in manifest["axisProbes"]:
        p = bpy.data.objects[probe["name"]].matrix_world.translation
        assert all(abs(a-b) < 1e-6 for a,b in zip((p.x,p.z,p.y),probe["position"]))
    materials = [m.name for m in obj.data.materials]
    if record["name"] not in protected:
        assert all(m.startswith("VillageTool_") for m in materials)
        for mat in obj.data.materials:
            srgb = next(m["color"] for m in manifest["materials"] if m["name"] == mat.name)
            linear = [v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4 for v in srgb[:3]]
            actual = mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value
            assert all(abs(a-b) < 1e-6 for a,b in zip(actual,linear))
    if record["name"] == "VillageGrip":
        assert record["units"] == "normalized"
        assert all(abs(v+.5) < 1e-6 for v in low) and all(abs(v-.5) < 1e-6 for v in high)
    results.append({"name":record["name"],"triangles":record["triangles"],
                    "materials":materials,"boundsMin":record["boundsMin"],"boundsMax":record["boundsMax"]})

baseline = json.loads((REPO / "artifacts/village-lab/protected-baseline.json").read_text())
protected_checks = []
for path, entry in baseline["files"].items():
    if any(path.endswith("/"+name+suffix) for name in protected for suffix in (".blend", ".fbx", ".fbx.meta")):
        actual = hashlib.sha256((REPO/path).read_bytes()).hexdigest()
        assert actual == entry["sha256"], (path, "protected bytes changed")
        protected_checks.append(path)

report = {"status":"passed","models":len(results),"triangles":sum(r["triangles"] for r in results),
          "maximumTriangles":max(r["triangles"] for r in results),"protectedFilesChecked":protected_checks,
          "checks":["closed manifold components","nonzero face area","positive signed volume",
                    "identity mesh transforms","exact metric bounds","axis probes", "material IDs",
                    "sRGB manifest to linear Blender color conversion","normalized VillageGrip bounds",
                    "protected source/export/meta hashes"],"results":results}
(DIRECTORY / "source-audit.json").write_text(json.dumps(report,indent=2)+"\n")
print("CHEMISTRY_SOURCE_AUDIT "+json.dumps({k:v for k,v in report.items() if k != "results"}))
