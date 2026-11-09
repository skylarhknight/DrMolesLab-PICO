"""Read-only Blender source checks; writes only an Option2 audit report."""
import bpy, json, struct, math
from pathlib import Path

root=Path(__file__).resolve().parent
manifest=json.loads((root/'manifest.json').read_text())
expected={m['collection'] for m in manifest['models']}
assert len(expected)==35
assert sum(m['family']=='Tool' for m in manifest['models'])==15
assert sum(m['family']=='Icon' for m in manifest['models'])==20
assert sum(m['name'].startswith('Element family / ') for m in manifest['materials'])==10
report={'status':'passed','scope':'Offline Blender study; no Unity/device or motion validation','modelCollections':35,'tools':15,'icons':20,'scenes':[]}
for name in ['hero','catalog','ui','ui-details']:
    path=root/(name+'.blend');bpy.ops.wm.open_mainfile(filepath=str(path))
    missing=sorted(expected-set(bpy.data.collections.keys()));assert not missing,(name,missing)
    for cname in expected:assert len(bpy.data.collections[cname].objects)>0,cname
    assert all(math.isfinite(v) for o in bpy.data.objects for v in o.location)
    sc=bpy.data.scenes[name];assert sc.camera and sc.render.engine=='CYCLES'
    assert sc.render.resolution_percentage==100
    assert all(not o.visible_camera for o in sc.objects if o.type=='LIGHT')
    door=next(o for o in bpy.data.collections['IconHomeHover'].objects if 'lilac door' in o.name)
    lid=next(o for o in bpy.data.collections['IconTrashReady'].objects if 'separate opal lid' in o.name)
    assert abs(door.rotation_euler.z-math.radians(-72))<.0001
    assert abs(lid.rotation_euler.x-math.radians(-72))<.0001
    png=root/(name+'.png');header=png.read_bytes()[:24];assert header[:8]==b'\x89PNG\r\n\x1a\n'
    w,h=struct.unpack('>II',header[16:24]);assert (w,h)==(sc.render.resolution_x,sc.render.resolution_y)
    assert not [im for im in bpy.data.images if im.source=='FILE' and im.filepath], 'No external raster assets are part of this procedural study'
    report['scenes'].append({'name':name,'sourceBytes':path.stat().st_size,'renderBytes':png.stat().st_size,'resolution':[w,h],'samples':sc.cycles.samples,'all35CollectionsPreserved':True,'openMechanismPoses':True,'cameraHiddenStudioLights':True})
report['notes']=['All geometry and UI are editable Blender objects; original procedural source retained.','Local system fonts are read only and are not bundled.','No imported raster imagery, textures, models, app assets or Unity changes.','Static interaction poses are illustrations; runtime animations and headset performance are not tested.']
(root/'audit.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report,indent=2))
