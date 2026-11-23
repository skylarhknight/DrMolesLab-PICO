import bpy,json,importlib.util
from pathlib import Path
from mathutils import Vector
R=Path(__file__).resolve().parent
s=importlib.util.spec_from_file_location('props',R/'build_blender_props.py');p=importlib.util.module_from_spec(s);s.loader.exec_module(p)
D={x:json.loads((R/'processing'/f'{x}.json').read_text()) for x in ['M01-base','M01-shield','M02-jar','M02-crystal','M03-stand','M03-funnel','M04-hotplate','M04-probe','P02','P13-holder','P13-pipette','P14']}
def anchor(id,name):return D[id]['assembly_anchors_blender_xyz_m'][name]
def part(id,pos,scale=1):return {'image_id':id,'position_blender_xyz_m':list(pos),'position_gltf_xyz_m':[pos[0],pos[2],-pos[1]],'rotation_degrees_xyz':[0,0,0],'uniform_scale':scale,'model':D[id].get('vr_model',D[id].get('glb'))}
a=anchor('M01-base','shield_seat')
clamp=anchor('M03-stand','clamp_center'); funnel_z=clamp[2]-(.061+(.030/(.14/.142)-.009)/(.060/.110))
plate=anchor('M04-hotplate','plate_top_center');probe=anchor('M04-probe','probe_tip')
# Recover P14 body-axis location after its exact envelope normalization.
bpy.ops.wm.read_factory_settings(use_empty=True);o=p.p14().object('P14_anchor');lo,hi=p.bounds(o)
body_y=-(lo.y+hi.y)/2*.12/(hi.y-lo.y)
rest=anchor('P13-pipette','finger_rest_bottom')
assemblies={
 'M01':{'parts':[part('M01-base',(0,0,0)),part('M01-shield',a)],'note':'Open frame proxy only. Panes and transparency remain assembly work within original reserve.'},
 'M02':{'parts':[part('M02-jar',(0,0,0)),part('M02-crystal',anchor('M02-jar','specimen_floor'))],'note':'Opaque sealed shell proxy hides crystal. Inner wall/transparency decision deferred; do not claim complete glass behavior.'},
 'M03':{'parts':[part('M03-stand',(0,0,0)),part('M03-funnel',(clamp[0],clamp[1],funnel_z)),part('P02',(clamp[0],clamp[1],.032),.8)],'note':'Receiver uniformly scaled0.8 and seated on base. Hollow funnel stem enters receiver neck; clamp arm ends at outer ring, clearing aperture.'},
 'M04':{'parts':[part('M04-hotplate',(0,0,0)),part('P14',(plate[0],plate[1]-body_y,plate[2])),part('M04-probe',(plate[0]-probe[0],plate[1]-probe[1],0))],'note':'Probe arm extended to0.36m component envelope so foot remains beside hotplate. Beaker flat base sits on plate; probe tip enters cavity. No process simulation.'},
 'P13':{'parts':[part('P13-holder',(0,0,0))]+[part('P13-pipette',tuple(a-b for a,b in zip(anchor('P13-holder',slot),rest))) for slot in ['slot_left','slot_middle','slot_right']],'note':'Three pipettes suspend by finger-rest from three open U slots. Tips remain above base; total height approximately0.28m.'}}
for name,assembly in assemblies.items():
 bpy.ops.wm.read_factory_settings(use_empty=True);objects=[]
 for entry in assembly['parts']:
  before=set(bpy.context.scene.objects);bpy.ops.import_scene.gltf(filepath=str(R/entry['model']))
  imported=[o for o in bpy.context.scene.objects if o not in before and o.type=='MESH']
  for o in imported:o.scale*=entry['uniform_scale'];o.location+=Vector(entry['position_blender_xyz_m']);objects.append(o)
 bpy.context.view_layer.update();points=[o.matrix_world@v.co for o in objects for v in o.data.vertices]
 low=Vector([min(v[i] for v in points) for i in range(3)]);high=Vector([max(v[i] for v in points) for i in range(3)])
 assembly['measured_bounds_blender_m']={'min':list(low),'max':list(high),'dimensions':list(high-low)}
 assembly['triangles']=sum(D[e['image_id']]['triangles'] for e in assembly['parts'])
 if name=='M02':continue
 bpy.ops.object.select_all(action='DESELECT')
 for o in objects:o.select_set(True)
 bpy.context.view_layer.objects.active=objects[0];bpy.ops.object.join();o=bpy.context.object
 # Preview-only centering; listed transforms above remain the authoritative assembly.
 for v in o.data.vertices:v.co.x-=(low.x+high.x)/2;v.co.y-=(low.y+high.y)/2
 scene=p.setup_preview(o,tuple(high-low));scene.render.resolution_x=640;scene.render.resolution_y=640;scene.cycles.samples=16
 out=R/'audits/assembly_previews'/f'{name}.png';out.parent.mkdir(parents=True,exist_ok=True)
 scene.render.filepath=str(out);bpy.ops.render.render(write_still=True);assembly['fit_preview']=str(out.relative_to(R))
report={'schema_version':1,'units':'meters','coordinates':'Blender X-width,Y-depth,Z-up. glTF positions also supplied as X,Y-up,Z=-BlenderY. No rotations required.','assemblies':assemblies,'scope':'Fit guidance for approved static dressing; not Unity prefabs, chemistry simulation or complete transparent-glass implementation.'}
(R/'audits/apparatus-assembly.json').write_text(json.dumps(report,indent=2)+'\n')
print('ASSEMBLY_FIT_COMPLETE')
