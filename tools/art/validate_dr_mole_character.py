import bpy, json, hashlib
from pathlib import Path

repo=Path(__file__).resolve().parents[2]
source=repo/'ArtSource/DrMoleCharacter/DrMoleCharacter.blend'
model=repo/'Assets/DrMole/Art/DrMoleCharacter/Models/DrMoleCharacter.fbx'
frames=[1,110,243,400,691,787,1066,1170,1225,1255,1450]
names=['CHEM_Flask_L','CHEM_Flask_R','CHEM_Liquid_L','CHEM_Liquid_R','CHEM_Pour_Stream','CHEM_Explosion_Puff_00','CHEM_Soot_Blotch_00','CHEM_Soot_Fleck_00']

def snapshots():
    samples={}
    for frame in frames:
        bpy.context.scene.frame_set(frame);bpy.context.view_layer.update()
        samples[frame]={}
        for name in names:
            obj=bpy.data.objects[name]
            samples[frame][name]=[list(row) for row in obj.matrix_world]
    return samples

bpy.ops.wm.open_mainfile(filepath=str(source))
bpy.context.window.scene=bpy.data.scenes['00 • Performance Reel']
original=snapshots()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.fps=24
bpy.ops.import_scene.fbx(filepath=str(model),anim_offset=0.0)
roundtrip=snapshots()
errors=[]
for frame in frames:
    for name in names:
        error=max(abs(original[frame][name][i][j]-roundtrip[frame][name][i][j]) for i in range(4) for j in range(4))
        if error>0.00015:errors.append({'frame':frame,'object':name,'maxMatrixError':error})
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
report={'sourceSha256':hashlib.sha256(source.read_bytes()).hexdigest(),'modelSha256':hashlib.sha256(model.read_bytes()).hexdigest(),'sampleFrames':frames,'objectsChecked':names,'matrixTolerance':0.00015,'errors':errors,'meshCount':len(meshes),'triangles':sum(len(o.data.polygons) for o in meshes),'passed':not errors}
(repo/'artifacts/dr-mole-character/blender-roundtrip.json').write_text(json.dumps(report,indent=2)+'\n')
print('ROUNDTRIP',json.dumps(report))
assert not errors, errors
