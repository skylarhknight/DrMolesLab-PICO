"""Reconstruct clean apparatus derivatives from approved images + Meshy silhouettes.

The raw Meshy GLBs are read-only evidence. A recorded import/normal-repair preflight
clears invalid split normals and welds UV-seam positions. The final clean apparatus
uses explicitly reconstructed topology and a texture-free shared vertex palette,
because the inspected source renders contain baked triangular creases and distorted
planar surfaces. This is not an unchanged-geometry Meshy export.
Run Blender --background --threads 4 --python cleanup_apparatus.py [-- --only ID ...]
"""
from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ROOT=Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location('blender_props_helpers',ROOT/'build_blender_props.py')
props=importlib.util.module_from_spec(spec); spec.loader.exec_module(props)
Mesh=props.Mesh
BUDGETS=json.loads((ROOT/'budgets.json').read_text())


def transformed(m,part,translation=(0,0,0),rotation=None):
    rotation=rotation or Matrix.Identity(3)
    m.part([tuple(rotation@Vector(v)+Vector(translation)) for v in part.verts],part.faces,part.colors)


def rotate_panel(m,center,width,height,depth,color,angle=22,cut=.003):
    part=Mesh(); props.front_panel(part,(0,0,0),width,height,depth,color,cut)
    transformed(m,part,center,Matrix.Rotation(math.radians(-angle),3,'X'))


def loop_hull(m,layers,color):
    verts=[]
    for width,depth,z,cut,offset_y in layers:
        verts += [(x,y+offset_y,z) for x,y in props.rect(width,depth,cut)]
    n=8; faces=[tuple(reversed(range(n))),tuple(range((len(layers)-1)*n,len(layers)*n))]
    faces += [(j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i) for j in range(len(layers)-1) for i in range(n)]
    m.part(verts,faces,color)


def feet(m,width,depth,height=.009):
    for x in (-width*.40,width*.40):
        for y in (-depth*.36,depth*.36): m.clipped_box((x,y,height/2),(.025,.025,height),.003,'navy')


def front_knob(m,center,radius,length=.009,angle=22,sides=12):
    axis=Vector((0,-math.cos(math.radians(angle)),math.sin(math.radians(angle))))
    a=Vector(center); m.cylinder(tuple(a),tuple(a+axis*length),radius,'teal',sides)
    m.cylinder(tuple(a+axis*length),tuple(a+axis*(length+.002)),radius*.82,'teal',sides)


def top_frame(m,width,depth,z,thickness=.004,color='white'):
    # Rails meet at endpoints; no duplicate coincident top faces at their corners.
    for x in (-width/2+thickness/2,width/2-thickness/2):
        m.box((x,0,z),(thickness,depth,thickness),color)
    for y in (-depth/2+thickness/2,depth/2-thickness/2):
        m.box((0,y,z),(width-2*thickness,thickness,thickness),color)


def balance():
    m=Mesh(); feet(m,.32,.22,.009)
    m.clipped_box((0,0,.014),(.316,.216,.014),.006,'navy')
    loop_hull(m,[(.32,.22,.021,.010,0),(.318,.216,.029,.009,0),(.294,.178,.060,.007,.012)],'white')
    # The seating outline and pan are distinct, purpose-built surfaces.
    part=Mesh();top_frame(part,.266,.168,.061,.003,'edge');transformed(m,part,(0,.014,0))
    m.cylinder((0,.020,.060),(0,.020,.067),.014,'metal',12)
    m.cylinder((0,.020,.067),(0,.020,.075),.063,'metal',24)
    rotate_panel(m,(-.034,-.0975,.042),.126,.025,.003,'navy',45)
    rotate_panel(m,(-.034,-.0985,.0425),.111,.018,.002,'inside',45)
    front_knob(m,(.069,-.0975,.042),.011,.004,45,12)
    return m


def shield():
    m=Mesh(); w,d,h=.25,.18,.25;t=.007
    for x in (-w/2+t/2,w/2-t/2):
        for y in (-d/2+t/2,d/2-t/2):m.box((x,y,h/2),(t,t,h-.014),'blue')
    top_frame(m,w,d,.0035,.007,'blue')
    top_frame(m,w+.002,d+.002,h-.0035,.007,'white')
    return m


def jar():
    m=Mesh()
    m.lathe([(.092,0),(.101,.008),(.101,.019),(.108,.028),(.108,.247),(.089,.266),(.086,.278),
             (.108,.279),(.11,.284),(.11,.298),(.106,.303)],24,
            ['aqua']*6+['dark','white','white','white','white'])
    return m


def crystal():
    m=Mesh()
    # An irregular, connected support is part of the specimen, not a display plinth.
    outline=[(-.047,-.023),(-.032,-.038),(.015,-.04),(.046,-.022),(.05,.014),(.027,.035),(-.018,.037),(-.045,.017)]
    m.prism(outline,0,.013,'blue')
    configs=[(-.006,.008,.017,.118,'aqua',-.08),(.024,.008,.014,.086,'teal',.13),
             (-.028,.008,.013,.074,'white',-.16),(.002,-.020,.013,.057,'white',.08),
             (-.029,-.019,.010,.042,'teal',-.10),(.030,-.020,.010,.038,'aqua',.10)]
    for x,y,r,h,color,tilt in configs:
        verts=[]
        for radius,z,shift in [(r,.005,0),(r*.9,h*.82,tilt*h),(r*.35,h,tilt*h)]:
            verts += [(x+shift+radius*math.cos(i*math.pi/3),y+radius*math.sin(i*math.pi/3),z) for i in range(6)]
        faces=[tuple(reversed(range(6))),tuple(range(12,18))]
        faces += [(j*6+i,j*6+(i+1)%6,(j+1)*6+(i+1)%6,(j+1)*6+i) for j in range(2) for i in range(6)]
        m.part(verts,faces,color)
    return m


def funnel():
    m=Mesh()
    # The cross-section closes only around wall thickness, never across the bore.
    m.ring([(.006,0),(.006,.057),(.009,.061),(.069,.171),(.071,.174),(.071,.18),
            (.064,.18),(.064,.174),(.0038,.058),(.0038,0)],16,'aqua')
    return m


def c_clamp(m,center,radius=.034):
    cx,cy,cz=center;n=12;angles=[math.radians(-55+i*290/n) for i in range(n+1)]
    verts=[]
    for radius_i,z in ((radius+.004,cz-.005),(radius+.004,cz+.005),(radius-.004,cz+.005),(radius-.004,cz-.005)):
        verts += [(cx+radius_i*math.cos(a),cy+radius_i*math.sin(a),z) for a in angles]
    q=n+1;faces=[]
    for j in range(4):
        for i in range(n):faces.append((j*q+i,j*q+i+1,((j+1)%4)*q+i+1,((j+1)%4)*q+i))
    faces += [(0,q,2*q,3*q),(n,3*q+n,2*q+n,q+n)]
    m.part(verts,faces,'metal')


def stand_base(m,width=.22,depth=.18,height=.45):
    m.clipped_box((0,0,.019),(width,depth,.026),.008,'navy')
    for x in (-.084,.084):m.box((x,0,.004),(.018,depth*.72,.008),'navy')
    m.clipped_box((-.068,.025,.039),(.031,.030,.018),.004,'mid')
    m.cylinder((-.068,.025,.041),(-.068,.025,height),.006,'metal',12)


def clamp_block(m,center):
    x,y,z=center
    m.cylinder((x,y,z-.014),(x,y,z+.014),.012,'navy',12)
    m.cylinder((x-.012,y,z),(x-.023,y,z),.004,'metal',8)
    m.cylinder((x-.023,y,z),(x-.032,y,z),.011,'teal',8)


def filter_stand():
    m=Mesh();stand_base(m)
    clamp_block(m,(-.068,.025,.285))
    m.box((-.022,.025,.285),(.092,.010,.010),'navy')
    c_clamp(m,(.058,.025,.285))
    m.cylinder((.026,.025,.287),(.026,.025,.309),.0035,'metal',8)
    m.cylinder((.026,.025,.309),(.026,.025,.314),.008,'teal',8)
    return m


def hotplate():
    m=Mesh();feet(m,.23,.21,.012)
    m.clipped_box((0,0,.019),(.226,.206,.016),.007,'navy')
    loop_hull(m,[(.23,.21,.025,.010,0),(.226,.207,.036,.009,0),(.200,.166,.078,.008,.015)],'white')
    part=Mesh();top_frame(part,.19,.16,.080,.003,'edge');transformed(m,part,(0,.015,0))
    m.cylinder((0,.016,.078),(0,.016,.084),.081,'navy',24)
    m.cylinder((0,.016,.084),(0,.016,.100),.078,'metal',24)
    rotate_panel(m,(0,-.0903,.054),.178,.038,.002,'blue',40)
    for x in (-.043,.043): front_knob(m,(x,-.092,.054),.013,.009,40,16)
    return m


def probe_stand():
    m=Mesh();stand_base(m,.22,.18,.45)
    clamp_block(m,(-.068,.025,.315))
    # Reach beyond the heavy foot so the neighboring hotplate remains unobstructed.
    m.box((.080,.025,.315),(.296,.010,.010),'navy')
    m.cylinder((.240,.025,.302),(.240,.025,.328),.011,'navy',12)
    m.cylinder((.240,.025,.300),(.240,.025,.332),.003,'metal',8)
    # Probe diameter is one quarter of the 12mm support rod diameter.
    m.cylinder((.240,.025,.148),(.240,.025,.373),.0015,'metal',8)
    m.cylinder((.240,.025,.370),(.240,.025,.377),.003,'mid',8)
    return m


def centrifuge():
    m=Mesh();feet(m,.40,.32,.018)
    m.clipped_box((0,0,.032),(.398,.318,.031),.023,'blue')
    loop_hull(m,[(.395,.315,.047,.028,0),(.384,.302,.075,.025,0),(.352,.275,.224,.023,.012),(.327,.261,.241,.022,.012)],'white')
    m.cylinder((0,.015,.238),(0,.015,.245),.142,'dark',24)
    m.cylinder((0,.015,.245),(0,.015,.268),.141,'navy',24)
    # Closed lid has a modest molded finger pocket, never an exposed rotor.
    m.clipped_box((0,-.038,.2684),(.065,.020,.0008),.007,'dark')
    m.clipped_box((0,.143,.248),(.13,.024,.025),.006,'blue')
    rotate_panel(m,(-.018,-.145,.130),.251,.091,.006,'white',10)
    rotate_panel(m,(-.059,-.152,.136),.123,.047,.004,'navy',10)
    rotate_panel(m,(-.059,-.155,.137),.103,.031,.002,'inside',10)
    front_knob(m,(.077,-.150,.131),.019,.007,10,16)
    return m


def conical_flask():
    m=Mesh();m.lathe([(.058,0),(.065,.008),(.024,.16),(.024,.230),(.028,.24),(.018,.24),(.018,.16)],16,
                     ['aqua']*4+['inside']*3)
    return m


def pipette_holder():
    m=Mesh();m.clipped_box((0,0,.020),(.24,.16,.029),.007,'white')
    for x in (-.094,.094):m.box((x,0,.004),(.026,.12,.008),'mid')
    panel=Mesh();props.front_panel(panel,(0,0,0),.226,.224,.013,'blue',.006)
    transformed(m,panel,(0,.055,.143),Matrix.Rotation(math.radians(-5),3,'X'))
    # Outline walks all three U slots: each slot is open at the front, not a hole.
    poly=[(-.12,.08),(-.12,-.025)]
    for c in (-.073,0,.073):
        poly += [(c-.018,-.025),(c-.018,.019)]
        poly += [(c+.018*math.cos(math.pi-i*math.pi/6),.019+.018*math.sin(math.pi-i*math.pi/6)) for i in range(1,7)]
        poly += [(c+.018,-.025)]
    poly +=[(.12,-.025),(.12,.08)]
    m.prism(poly,.240,.253,'navy')
    return m


def pipette():
    m=Mesh()
    m.lathe([(.0007,0),(.003,.035)],8,'aqua')
    m.lathe([(.003,.035),(.0055,.093)],8,'metal')
    m.lathe([(.0065,.091),(.008,.103),(.012,.171),(.010,.190)],12,'white')
    # One navy finger-rest flange supports the pipette in its U-slot.
    m.prism([(-.026,.004),(-.021,-.007),(.015,-.008),(.019,0),(.014,.008),(-.010,.008),(-.020,.013)],.188,.195,'navy')
    m.cylinder((0,0,.194),(0,0,.214),.0034,'metal',6)
    m.cylinder((0,0,.213),(0,0,.220),.008,'teal',8)
    # Blank inset and compact ejector are geometry, with no invented volume marks.
    m.box((0,-.0115,.170),(.005,.0015,.009),'metal')
    m.box((.0105,-.002,.181),(.003,.004,.011),'teal')
    return m


ASSETS={
    'M01-base':(balance,(.32,.22,.075)), 'M01-shield':(shield,(.25,.18,.25)),
    'M02-crystal':(crystal,(.10,.08,.12)), 'M02-jar':(jar,(.22,.22,.30)),
    'M03-funnel':(funnel,(.14,.14,.18)), 'M03-stand':(filter_stand,(.22,.18,.45)),
    'M04-hotplate':(hotplate,(.23,.21,.10)), 'M04-probe':(probe_stand,(.36,.18,.45)),
    'M05':(centrifuge,(.40,.32,.27)), 'P02':(conical_flask,(.13,.13,.24)),
    'P13-holder':(pipette_holder,(.24,.16,.25)), 'P13-pipette':(pipette,(.04,.025,.22)),
}

ANCHORS={
    'M01-base':{'pan_top':(0,.020,.075),'shield_seat':(0,.012,.060)},
    'M01-shield':{'lower_rail_bottom':(0,0,0)},
    'M02-jar':{'specimen_floor':(0,0,.028)},
    'M03-stand':{'clamp_center':(.058,.025,.285),'base_top':(0,0,.032)},
    'M04-hotplate':{'plate_top_center':(0,.016,.100)},
    'M04-probe':{'probe_tip':(.240,.025,.148),'probe_top':(.240,.025,.373),'base_center':(0,0,0)},
    'P13-holder':{'slot_left':(-.073,.019,.253),'slot_middle':(0,.019,.253),'slot_right':(.073,.019,.253)},
    'P13-pipette':{'finger_rest_bottom':(0,0,.188),'tip':(0,0,0)},
}


def count(objects):
    total=0
    for obj in objects:obj.data.calc_loop_triangles();total+=len(obj.data.loop_triangles)
    return total


def raw_preflight(asset_id):
    raw=ROOT/'models/raw'/f'{asset_id}.glb'; before_hash=hashlib.sha256(raw.read_bytes()).hexdigest()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(raw))
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH']; before=count(objects)
    operations=[]
    for obj in objects:
        bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
        had_custom=bool(obj.data.has_custom_normals)
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bm=bmesh.new();bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free();obj.data.update()
        operations.append({'object':obj.name,'custom_normals_present_before':had_custom,'custom_normals_clear_operator':'mesh.customdata_custom_splitnormals_clear','weld_distance_m':1e-6,'winding_recalculated':True})
    after=count(objects)
    assert hashlib.sha256(raw.read_bytes()).hexdigest()==before_hash
    return {'raw_model':str(raw.relative_to(ROOT)),'raw_sha256':before_hash,'triangles_before':before,'triangles_after_normal_repair':after,
            'operations':operations,'final_use':'Initial silhouette/reference evidence only; final topology reconstructed, raw unchanged.'}


def run_one(asset_id,no_render=False):
    preflight=raw_preflight(asset_id)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    builder,size=ASSETS[asset_id];budget=BUDGETS['images'][asset_id]
    scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    obj=builder().object(asset_id)
    authored_low,authored_high=props.bounds(obj);authored_extent=authored_high-authored_low
    scale_xyz=[size[i]/authored_extent[i] for i in range(3)]
    def fit_point(point):
        return [(point[i]-(authored_low[i]+authored_high[i])/2)*scale_xyz[i]+(size[2]/2 if i==2 else 0) for i in range(3)]
    anchors={key:fit_point(point) for key,point in ANCHORS.get(asset_id,{}).items()}
    props.fit(obj,size)
    obj['image_id']=asset_id;obj['provenance']='Blender reconstructed following approved input and initial Meshy silhouette; raw retained.'
    obj['units']='meters';obj['raw_mesh_sha256']=preflight['raw_sha256']
    triangles=count([obj]);assert triangles<=budget['cap'],(asset_id,triangles,budget['cap'])
    low,high=props.bounds(obj)
    glb=ROOT/'models/vr'/f'{asset_id}.glb';blend=ROOT/'scenes/blender'/f'{asset_id}.blend';preview=ROOT/'previews'/f'{asset_id}.png'
    for p in (glb,blend,preview):p.parent.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.export_scene.gltf(filepath=str(glb),export_format='GLB',use_selection=True,export_yup=True,
                             export_materials='EXPORT',export_vertex_color='MATERIAL',export_normals=True,
                             export_texcoords=False,export_cameras=False,export_lights=False)
    scene=props.setup_preview(obj,size);scene.render.filepath=str(preview)
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    if not no_render:bpy.ops.render.render(write_still=True)
    report={'schema_version':1,'image_id':asset_id,'source_id':budget['source_id'],'route':'MESHY_INPUT_THEN_BLENDER_RECONSTRUCTION',
            'status':'RECONSTRUCTED_EXPORTED_REQUIRES_VISUAL_REVIEW','provenance':'Blender reconstructed; new topology and vertex palette replace Meshy derivative, raw retained unchanged.',
            'reason':'Inspected initial Meshy render had broad-plane baked triangular creases and unstable shading; approved geometry calls for clean purposeful surfaces.',
            'blender_version':bpy.app.version_string,'raw_model':preflight['raw_model'],'raw_sha256':preflight['raw_sha256'],
            'normal_repair_preflight':preflight,'vr_model':str(glb.relative_to(ROOT)),'glb':str(glb.relative_to(ROOT)),
            'blend_scene':str(blend.relative_to(ROOT)),'source':str(blend.relative_to(ROOT)),'preview':str(preview.relative_to(ROOT)),
            'component_budget':budget,'triangles':triangles,'component_cap':budget['cap'],'cap_status':'PASS',
            'geometry_processing':{'before':preflight['triangles_before'],'after':triangles,'cap':budget['cap'],'status':'BLENDER_RECONSTRUCTED','geometry_unchanged':False},
            'dimensions_m':{'width_x':round(high.x-low.x,6),'depth_y':round(high.y-low.y,6),'height_z':round(high.z-low.z,6)},
            'bounds_after_blender_axes':{'min':list(low),'max':list(high),'dimensions':list(high-low),'axes':'X-width,Y-depth,Z-up; normalized meters'},
            'authoring_fit':{'authored_dimensions_m':list(authored_extent),'applied_axis_scale_xyz':scale_xyz,'raw_mesh_scaled':False,'note':'Small envelope normalization applies to newly authored geometry, not the Meshy mesh.'},
            'assembly_anchors_blender_xyz_m':anchors,
            'material_count':1,'texture_count':0,'vertex_color':'COLOR_0','material_policy':'VRLab_Shared_VertexPalette; opaque, nonmetallic, roughness .79; no baked lighting or bitmap texture.',
            'materials':[{'material':'VRLab_Shared_VertexPalette','basecolor_textures':[],'vertex_color':'COLOR_0'}],
            'preview_status':'NOT_RENDERED' if no_render else 'RENDERED_PENDING_VISUAL_REVIEW',
            'glb_sha256':hashlib.sha256(glb.read_bytes()).hexdigest(),
            'not_evaluated':['Unity import','final scene assembly','runtime/headset performance']}
    if asset_id=='M01-shield':report['fit_notes']='Depth .18m fitted to balance seating footprint. Place at base top z=.060m, y=.014m. Pane-free source component; optional panes remain in original source reserve.'
    if asset_id=='M03-funnel':report['fit_notes']='True hollow mouth, cone and stem bore; no liquid, filter paper or measurement markings.'
    if asset_id=='P02':report['fit_notes']='Open neck cavity, opaque aqua body; no stopper. A source-family reserve covers optional stopper variation.'
    if asset_id=='M02-jar':report['fit_notes']='Closed opaque shell proxy, without modeled inner wall or transparency. Crystal can be staged inside but is hidden until an assembly-time glass material/cavity decision; no complete glass behavior claimed.'
    if asset_id=='M04-probe':report['fit_notes']='Horizontal reach extended to .36m component width so heavy foot sits beside, not through, hotplate. Source assembly remains inside .65m width. Probe diameter remains one quarter of support rod diameter.'
    if asset_id.startswith('P13'):report['fit_notes']='One holder plus three repeated pipettes; original weighted source budget retained. Position finger-rest at ledge top, tips above base.'
    for p in (ROOT/'processing'/f'{asset_id}.json',ROOT/'audits/apparatus_cleanup'/f'{asset_id}.json'):
        p.parent.mkdir(parents=True,exist_ok=True);p.write_text(json.dumps(report,indent=2)+'\n')
    print('APPARATUS_CLEANUP '+json.dumps({'image_id':asset_id,'triangles':triangles,'cap':budget['cap'],'provenance':'BLENDER_RECONSTRUCTED'}),flush=True)


def main():
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    parser=argparse.ArgumentParser();parser.add_argument('--only',nargs='+',choices=sorted(ASSETS));parser.add_argument('--no-render',action='store_true')
    opts=parser.parse_args(args)
    for asset_id in opts.only or ASSETS:run_one(asset_id,opts.no_render)


if __name__=='__main__':main()
