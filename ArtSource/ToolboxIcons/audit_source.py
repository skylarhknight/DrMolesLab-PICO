"""Read-only Blender audit of saved dedicated Toolbox illustrations."""
import json
from pathlib import Path
import bpy
import bmesh

REPO=Path(__file__).resolve().parents[2]
OUT=Path(__file__).resolve().parent
m=json.loads((OUT/"manifest.json").read_text())
assert len(m["models"])==9
assert len({r["modelPath"] for r in m["models"]})==9
checks=[]
for record in m["models"]:
    bpy.ops.wm.open_mainfile(filepath=str(REPO/record["sourcePath"]))
    meshes=[o for o in bpy.context.scene.objects if o.type=="MESH"]
    assert len(meshes)==1
    obj=meshes[0];obj.data.calc_loop_triangles()
    assert len(obj.data.loop_triangles)==record["triangles"]<=4000
    assert tuple(obj.scale)==(1,1,1) and obj.location.length<1e-7
    assert sum(abs(a) for a in obj.rotation_euler)<1e-7 and not obj.modifiers and not obj.animation_data
    assert record["units"]=="normalized icon units"
    p=[(v.co.x,v.co.z,v.co.y) for v in obj.data.vertices]
    assert all(abs(min(v[i] for v in p)-record["boundsMin"][i])<1e-6 and
               abs(max(v[i] for v in p)-record["boundsMax"][i])<1e-6 for i in range(3))
    bm=bmesh.new();bm.from_mesh(obj.data)
    assert all(e.is_manifold for e in bm.edges)
    assert all(f.calc_area()>1e-10 for f in bm.faces)
    assert bm.calc_volume(signed=True)>0
    bm.free()
    for probe in m["axisProbes"]:
        p=bpy.data.objects[probe["name"]].matrix_world.translation
        assert all(abs(a-b)<1e-6 for a,b in zip((p.x,p.z,p.y),probe["position"]))
    for mat in obj.data.materials:
        assert mat.name.startswith("ToolboxIcon_")
        srgb=next(r["color"] for r in m["materials"] if r["name"]==mat.name)
        expected=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in srgb[:3]]
        actual=mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value
        assert all(abs(a-b)<1e-6 for a,b in zip(expected,actual))
    assert len({mat.name for mat in obj.data.materials})==len(obj.data.materials)
    checks.append({"name":record["name"],"triangles":record["triangles"],"status":"passed"})
report={"status":"passed","models":checks,"totalTriangles":sum(r["triangles"] for r in checks),
        "checks":["one mesh","triangle budget","identity transforms","manifest bounds","axis probes",
                  "closed manifold components","nonzero faces","positive signed volume",
                  "isolated material IDs","sRGB/linear conversion","no modifiers or animation"]}
(OUT/"source-audit.json").write_text(json.dumps(report,indent=2)+"\n")
print("TOOLBOX_SOURCE_AUDIT "+json.dumps(report))
