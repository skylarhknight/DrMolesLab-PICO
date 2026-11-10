"""Repair or reconstruct ten approved fixtures without changing immutable Meshy raw files."""
import argparse
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import sys

import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
IDS = ['F05','F06','F10-a','F10-b','F10-c','F11-a','F11-b','F11-c','L01','L02']
PARTS=[]
PALETTE={'white':'E7E8E6','blue':'9DAFBC','blue_dark':'66899F','navy':'344D5A','metal':'A9B6C2','teal':'70A8A5','pale':'C5D4DC','gray':'7F949F','pane':'CCE2E1'}


def linear(name):
    h=PALETTE[name];rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb)+(1,)


def material():
    mat=bpy.data.materials.get('VRLab_Shared_VertexPalette')
    if mat:return mat
    mat=bpy.data.materials.new('VRLab_Shared_VertexPalette');mat.use_nodes=True
    node=mat.node_tree.nodes.new('ShaderNodeVertexColor');node.layer_name='Color'
    shader=mat.node_tree.nodes.get('Principled BSDF')
    mat.node_tree.links.new(node.outputs['Color'],shader.inputs['Base Color'])
    shader.inputs['Roughness'].default_value=.79;shader.inputs['Metallic'].default_value=0
    shader.inputs['Specular IOR Level'].default_value=.28
    return mat


def paint(obj, colors):
    mesh=obj.data
    attr=mesh.color_attributes.get('Color') or mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
    for polygon in mesh.polygons:
        value=linear(colors[polygon.index] if isinstance(colors,list) else colors)
        for loop in polygon.loop_indices:attr.data[loop].color=value
    mesh.color_attributes.active_color=attr
    mesh.materials.clear();mesh.materials.append(material())


def mesh(name,vertices,faces,color='blue',smooth=False):
    data=bpy.data.meshes.new(name);data.from_pydata(vertices,[],faces);data.update()
    bm=bmesh.new();bm.from_mesh(data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(data);bm.free()
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj)
    paint(obj,color)
    for face in data.polygons:face.use_smooth=smooth
    if smooth:data.set_sharp_from_angle(angle=math.radians(35))
    PARTS.append(obj);return obj


def box(name,dims,center,color='blue',bevel=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=center);obj=bpy.context.object;obj.name=name
    obj.dimensions=dims;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=obj.modifiers.new('Selective one-segment edge bevel','BEVEL');mod.width=min(bevel,min(dims)*.22);mod.segments=1
        bpy.ops.object.modifier_apply(modifier=mod.name)
    paint(obj,color);PARTS.append(obj);return obj


def rect(w,d,cut=0):
    if not cut:return [(-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2)]
    return [(-w/2+cut,-d/2),(w/2-cut,-d/2),(w/2,-d/2+cut),(w/2,d/2-cut),
            (w/2-cut,d/2),(-w/2+cut,d/2),(-w/2,d/2-cut),(-w/2,-d/2+cut)]


def loft(name,loops,colors='blue',cap=True,end_color=None):
    n=len(loops[0]);vertices=[p for ring in loops for p in ring];faces=[];cols=[]
    for j in range(len(loops)-1):
        for i in range(n):
            faces.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
            cols.append(colors[j] if isinstance(colors,list) else colors)
    if cap:
        if cap!='END':
            faces.append(tuple(range(n-1,-1,-1)));cols.append(colors[0] if isinstance(colors,list) else colors)
        faces.append(tuple(range((len(loops)-1)*n,len(loops)*n)))
        cols.append(end_color or (colors[-1] if isinstance(colors,list) else colors))
    return mesh(name,vertices,faces,cols)


def slab(name,w,d,z0,z1,color='blue',cut=.01,bevel=False):
    loops=[[(x,y,z) for x,y in rect(w,d,cut)] for z in (z0,z1)]
    if bevel:loops.append([(x,y,z1+.003) for x,y in rect(w-.006,d-.006,cut)])
    return loft(name,loops,color)


def lathe(name,profile,colors='metal',n=8,center=(0,0,0),closed=False,smooth=False):
    loops=[[(center[0]+r*math.cos(i*math.tau/n),center[1]+r*math.sin(i*math.tau/n),center[2]+z) for i in range(n)] for r,z in profile]
    if closed:loops.append(loops[0])
    obj=loft(name,loops,colors,cap=not closed)
    if smooth:
        for p in obj.data.polygons:p.use_smooth=True
        obj.data.set_sharp_from_angle(angle=math.radians(35))
    return obj


def cylinder(name,a,b,r,color='metal',n=8):
    a,b=Vector(a),Vector(b);direction=(b-a).normalized()
    u=direction.cross(Vector((0,0,1)) if abs(direction.z)<.9 else Vector((1,0,0))).normalized();v=direction.cross(u)
    loops=[[tuple(point+r*(math.cos(i*math.tau/n)*u+math.sin(i*math.tau/n)*v)) for i in range(n)] for point in (a,b)]
    return loft(name,loops,color)


def bar(name,a,b,width,depth,color='metal',bevel=0):
    a,b=Vector(a),Vector(b);obj=box(name,(width,depth,(b-a).length),(a+b)/2,color,bevel)
    obj.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return obj


def door(name,cx,y,z,w,h,color='blue'):
    outer=[(cx+x,y,z+v+h/2) for x,v in rect(w,h)]
    inner=[(cx+x,y+.003,z+v+h/2) for x,v in rect(w-.08,h-.08)]
    back=[(cx+x,y+.02,z+v+h/2) for x,v in rect(w,h)]
    faces=[(i,(i+1)%4,4+(i+1)%4,4+i) for i in range(4)]+[(4,5,6,7)]
    faces += [(i,8+i,8+(i+1)%4,(i+1)%4) for i in range(4)]+[(8,11,10,9)]
    return mesh(name,outer+inner+back,faces,color)


def handle(name,cx,y,z,length=.15,vertical=True):
    dims=(.018,.02,length) if vertical else (length,.02,.018)
    box(name,dims,(cx,y,z),'navy',.002)
    for sign in (-1,1):
        box(name+' support',(.018,.02,.018),(cx+(0 if vertical else sign*(length/2-.009)),y+.015,z+(sign*(length/2-.009) if vertical else 0)),'navy')


def feet(w,d,z=.06):
    for x in (-w/2+.045,w/2-.045):
        for y in (-d/2+.045,d/2-.045):box('Squared navy plinth foot',(.09,.09,z),(x,y,z/2),'blue_dark')


def build(asset_id):
    if asset_id=='F05':
        box('Chalk enamel worktop',(1.05,.55,.035),(0,0,.6625),'white',.003)
        box('Left pedestal shell',(.32,.48,.57),(-.32,.015,.345),'blue')
        box('Right flat support side',(.055,.48,.57),(.4775,.015,.345),'blue',.002)
        box('Rear knee-space panel',(.65,.025,.50),(.15,.2425,.38),'blue')
        box('Rear crossbrace',(.65,.04,.06),(.15,.21,.13),'blue_dark',.001)
        box('Upper knee-space rail',(.65,.04,.045),(.15,-.22,.61),'blue',.001)
        box('Small upper drawer',(.285,.022,.105),(-.32,-.238,.575),'white',.002)
        door('Inset pedestal door',-.32,-.25,.085,.285,.425)
        handle('Drawer pull',-.32,-.263,.575,.125,False);handle('Door pull',-.22,-.263,.34,.14)
        for x in (-.435,-.205,.4775):
            for y in (-.19,.21):box('Plinth foot',(.07,.07,.06),(x,y,.03),'blue_dark')
    elif asset_id=='F06':
        slab('White seat under-rim',.32,.32,.373,.393,'white',.023)
        seat_loops=[[(x,y,z) for x,y in rect(w,w,c)] for w,z,c in ((.35,.393,.027),(.35,.417,.027),(.344,.42,.027),(.293,.42,.020))]
        loft('Blue seat with integrated flat inset region',seat_loops,'blue',end_color='pale')
        for sx in (-1,1):
            for sy in (-1,1):
                loops=[[(cx+x,cy+y,z) for x,y in rect(w,w)] for cx,cy,z,w in ((sx*.1425,sy*.1425,.032,.045),(sx*.105,sy*.105,.38,.04))]
                loft('Splayed leg with level foot contact',loops,'blue')
                box('Non-slip foot cap',(.055,.055,.035),(sx*.1425,sy*.1425,.0175),'navy')
        box('Front step',(.25,.095,.035),(0,-.118,.145),'white',.004)
        box('Blue tread',(.218,.073,.003),(0,-.118,.164),'blue_dark')
        for y in (-.14,-.118,-.096):box('Flat tread mark',(.185,.003,.0002),(0,y,.1656),'navy')
    elif asset_id=='F10-a':
        feet(.78,.51,.07)
        for x in (-.3825,.3825):box('Cabinet side',(.035,.51,.79),(x,.005,.465),'blue')
        box('Cabinet back',(.73,.025,.79),(0,.2475,.465),'blue')
        box('Lower cabinet rail',(.73,.51,.045),(0,.005,.0925),'blue')
        box('Upper cabinet rail',(.77,.025,.032),(0,-.245,.842),'blue')
        for x in (-.19,.19):door('Sink cabinet inset door',x,-.257,.12,.366,.71)
        for x in (-.045,.045):handle('Sink door pull',x,-.280,.52,.17)
        rings=[[(x,y,z) for x,y in rect(w,d,.025)] for w,d,z in ((.85,.58,.855),(.85,.58,.90),(.64,.36,.90),(.54,.26,.715))]
        loft('One continuous rim and deep basin',rings,['white','white','gray'],cap='END')
        lathe('Dark drain',[(.026,.7152),(.026,.717)],'navy',8)
    elif asset_id=='F10-b':
        lathe('Deck mounting collar',[(.04,0),(.04,.014)],'navy',6,center=(0,.055,0))
        cylinder('Valve body',(0,.055,.012),(0,.055,.085),.024,'metal',6)
        cylinder('Cross valve',( -.070,.055,.05),(.070,.055,.05),.018,'metal',6)
        for x in (-.066,.066):box('Teal valve lever',(.016,.018,.058),(x,.055,.09),'teal')
        radius=.071;points=[Vector((0,.055,.085))]
        for i in range(7):
            angle=i*math.pi/6;points.append(Vector((0,-.016+radius*math.cos(angle),.30+radius*math.sin(angle))))
        points.append(Vector((0,-.087,.258)))
        loops=[];n=6
        for j,p in enumerate(points):
            tangent=(points[min(j+1,len(points)-1)]-points[max(j-1,0)]).normalized();u=Vector((1,0,0));v=tangent.cross(u)
            r=.011 if j<len(points)-1 else .014
            loops.append([tuple(p+r*(u*math.cos(i*math.tau/n)+v*math.sin(i*math.tau/n))) for i in range(n)])
        loft('Regular faceted gooseneck tube',loops,'metal')
    elif asset_id=='F10-c':
        lathe('Deck mounting base',[(.054,0),(.054,.025)],'blue_dark',6)
        cylinder('Teal post',(0,0,.02),(0,0,.298),.024,'teal',6)
        lathe('Bowl with real open cavity',[(.036,.28),(.113,.35),(.113,.38),(.103,.38),(.035,.325)],['blue_dark','white','white','white'],8)
        for x in (-1,1):
            a=(x*.028,0,.34);b=(x*.061,0,.411);c=(x*.070,0,.440)
            cylinder('Angled eyewash stem',a,b,.013,'metal',6)
            cylinder('Teal nozzle cap',b,c,.027,'teal',6)
        box('Activation paddle support',(.108,.022,.018),(.062,0,.216),'metal')
        paddle=box('Broad activation paddle',(.064,.016,.106),(.134,0,.265),'teal');paddle.rotation_euler.y=math.radians(17)
    elif asset_id=='F11-a':
        feet(2.3,.72,.075)
        for x in (-1.12,1.12):box('Blue base side',(.08,.72,.725),(x,0,.4375),'blue')
        box('Base back',(2.16,.035,.725),(0,.3425,.4375),'blue')
        box('Base bottom rail',(2.2,.72,.07),(0,0,.11),'blue')
        box('Continuous blue cabinet frame backing',(2.24,.035,.725),(0,-.325,.4375),'blue')
        for x in (-.565,.565):door('Inset hood storage door',x,-.372,.17,1.07,.57)
        for x in (-.11,.11):handle('Storage pull',x,-.395,.49,.17)
        box('White level chamber deck',(2.4,.8,.065),(0,0,.8325),'white',.005)
        for x in (-1.175,1.175):box('Hood side casing',(.05,.8,1.16),(x,0,1.445),'blue',.003)
        box('Pale rear baffle',(2.24,.035,1.16),(0,.365,1.445),'pale')
        for x in (-1.10,1.10):box('Pale chamber side liner',(.035,.68,1.11),(x,.025,1.435),'pale')
        box('Pale chamber ceiling',(2.24,.72,.035),(0,0,2.0075),'pale')
        for x in (-1.0875,1.0875):box('Chalk jamb',(.125,.06,1.16),(x,-.37,1.445),'white',.003)
        for x in (-1.0375,1.0375):box('Blue sash guide',(.025,.035,1.10),(x,-.365,1.445),'blue_dark')
        box('Top opening rail',(2.05,.055,.045),(0,-.3725,1.99),'blue_dark')
        rings=[[(x,y,z) for x,y in rect(w,d)] for w,d,z in ((2.4,.8,2.025),(2.4,.8,2.07),(2.20,.66,2.35))]
        loft('Broad tapered extraction canopy',rings,'white')
        box('Rear baffle lower slot',(1.72,.003,.018),(0,.345,1.00),'navy')
        box('Interior flat diffuser',(.85,.20,.008),(0,.015,1.985),'white',.001)
        for z,r in ((1.69,.035),(1.59,.024)):cylinder('Restrained teal side control',(1.075,-.405,z),(1.075,-.42,z),r,'teal',10)
    elif asset_id=='F11-b':
        for x in (-1.0025,1.0025):box('Blue sash upright',(.045,.03,.95),(x,.015,.475),'blue',.002)
        for z in (.0225,.9275):box('Blue sash horizontal',(1.96,.03,.045),(0,.015,z),'blue',.002)
        box('Separate opaque pane proxy',(1.96,.008,.86),(0,.017,.475),'pane')
        box('Long lower pull',(.63,.018,.025),(0,-.021,.035),'navy',.002)
        for x in (-.29,.29):box('Pull support',(.035,.017,.025),(x,-.006,.035),'navy')
    elif asset_id=='F11-c':
        profile=[(.20,0),(.20,.015),(.16,.13),(.16,.16),(.155,.16),(.155,.62),(.20,.62),(.20,.65),(.14,.65),(.14,.02)]
        lathe('Continuous hollow extraction duct',profile,['navy','navy','navy','navy','metal','metal','metal','metal','gray','navy'],12,closed=True)
    elif asset_id=='L01':
        box('Shallow blue light housing',(.90,.30,.10),(0,0,.05),'blue_dark',.008)
        box('Chalk opaque diffuser',(.84,.24,.004),(0,0,.001),'white',.001)
        for x in (-.29,.29):
            cylinder('Suspension rod',(x,0,.10),(x,0,.33),.010,'metal',8)
            box('Rod socket',(.045,.045,.018),(x,0,.109),'blue_dark',.002)
            box('Ceiling mounting tab',(.09,.07,.018),(x,0,.339),'blue_dark',.003)
    elif asset_id=='L02':
        lathe('Weighted lamp base',[(.095,0),(.10,.009),(.10,.035),(.092,.041)],['navy','blue','blue'],12)
        cylinder('Lower pivot housing',(0,.025,.04),(0,.025,.075),.028,'blue_dark',8)
        bar('Lower metal arm',(0,.025,.065),(0,.096,.245),.024,.028,'metal',.0015)
        bar('Upper metal arm',(0,.096,.245),(0,-.075,.405),.024,.028,'metal',.0015)
        cylinder('Visible elbow pivot',(-.022,.096,.245),(.022,.096,.245),.023,'navy',8)
        cylinder('Elbow silver face',(-.023,.096,.245),(-.025,.096,.245),.017,'metal',8)
        cylinder('Head pivot',(0,-.075,.39),(0,-.075,.437),.027,'blue_dark',8)
        head=box('Shallow rectangular lamp head',(.24,.18,.043),(0,-.09,.423),'blue_dark',.012)
        diffuser=box('White flat diffuser',(.214,.154,.003),(0,-.09,.401),'white',.001)
        for obj in (head,diffuser):
            obj.location.y+=.035;obj.rotation_euler.x=math.radians(-14)
        box('Teal base switch',(.037,.025,.009),(.033,-.035,.044),'teal',.003)


def repair_normals(objects):
    results=[]
    for obj in objects:
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True); bpy.context.view_layer.objects.active=obj
        before=len(obj.data.vertices); custom=obj.data.has_custom_normals
        if custom: bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bm=bmesh.new();bm.from_mesh(obj.data)
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=1e-6)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(obj.data);bm.free()
        for p in obj.data.polygons:p.use_smooth=True
        obj.data.set_sharp_from_angle(angle=math.radians(35));obj.data.update()
        results.append({'object':obj.name,'custom_normals_cleared':custom,'vertices_before':before,'vertices_after':len(obj.data.vertices),'weld_distance':1e-6,'winding_recalculated':True,'sharp_angle_degrees':35})
    return results


def probe(asset_id):
    bpy.ops.wm.open_mainfile(filepath=str(ROOT/f'scenes/blender/{asset_id}.blend'))
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and not o.name.startswith('PREVIEW')]
    record=repair_normals(objects)
    scene=bpy.context.scene
    scene.cycles.samples=16
    scene.render.resolution_x=768;scene.render.resolution_y=768;scene.render.resolution_percentage=100
    folder=ROOT/'previews/fixture-normal-probes';folder.mkdir(exist_ok=True)
    scene.render.filepath=str(folder/f'{asset_id}.png')
    bpy.ops.render.render(write_still=True)
    (folder/f'{asset_id}.json').write_text(json.dumps(record,indent=2)+'\n')
    print('NORMAL_PROBE',asset_id,flush=True)


def load_module(name,path):
    spec=importlib.util.spec_from_file_location(name,path);module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module);return module


def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()


def reconstruct(asset_id):
    global PARTS
    budget=json.loads((ROOT/'budgets.json').read_text())['images'][asset_id]
    raw=ROOT/f'models/raw/{asset_id}.glb';raw_hash=sha(raw)
    old_path=ROOT/f'processing/{asset_id}.json';old=json.loads(old_path.read_text())
    history=ROOT/f'processing/fixture_cleanup_history/{asset_id}.json';history.parent.mkdir(exist_ok=True)
    if not history.exists():history.write_text(json.dumps(old,indent=2)+'\n')
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0
    bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
    PARTS=[];build(asset_id)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in PARTS:obj.select_set(True)
    bpy.context.view_layer.objects.active=PARTS[0]
    if len(PARTS)>1:bpy.ops.object.join()
    obj=bpy.context.object;obj.name=asset_id+'_Clean_Approved_Fixture'
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    points=[v.co for v in obj.data.vertices]
    lo=Vector([min(p[i] for p in points) for i in range(3)]);hi=Vector([max(p[i] for p in points) for i in range(3)])
    before_dims=list(hi-lo)
    # Source dimensions are width/height/depth; these arrays use Blender X/Y/Z.
    targets={'F05':(1.05,.55,.68),'F06':(.35,.35,.42),'F10-a':(.85,.58,.90),
             'F11-a':(2.40,.80,2.35),'F11-b':(2.05,.06,.95),'F11-c':(.40,.40,.65),'L02':(.24,.30,.45)}
    factors=Vector([targets[asset_id][i]/(hi[i]-lo[i]) for i in range(3)]) if asset_id in targets else Vector((1,1,1))
    if asset_id in ('F10-b','F10-c'):
        factor=(.38 if asset_id=='F10-b' else .45)/(hi.z-lo.z);factors=Vector((factor,)*3)
    origin=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    if asset_id=='F10-b':origin=Vector((0,.055,lo.z))
    if asset_id=='F10-c':origin=Vector((0,0,lo.z))
    for vertex in obj.data.vertices:vertex.co=Vector([(vertex.co[i]-origin[i])*factors[i] for i in range(3)])
    mat=material();obj.data.materials.clear();obj.data.materials.append(mat)
    for p in obj.data.polygons:p.material_index=0;p.use_smooth=False
    obj.data.update();obj.data.calc_loop_triangles();triangles=len(obj.data.loop_triangles)
    if triangles>budget['cap']:raise ValueError(f'{asset_id}: {triangles} exceeds cap {budget["cap"]}')
    obj.data.name=obj.name+'_Mesh'
    paths={'model':f'models/vr/{asset_id}.glb','blend':f'scenes/blender/{asset_id}.blend','preview':f'previews/{asset_id}.png','report':f'processing/{asset_id}.json'}
    # No textures, custom normals, preview geometry, lamps or cameras enter GLB.
    bpy.ops.export_scene.gltf(filepath=str(ROOT/paths['model']),export_format='GLB',use_selection=True,
        export_yup=True,export_materials='EXPORT',export_vertex_color='MATERIAL',export_normals=True,
        export_texcoords=False,export_cameras=False,export_lights=False,export_animations=False)
    auditor=load_module('audit_fixture',ROOT/'audit_glb.py');audit=auditor.audit(ROOT/paths['model'])
    assert audit['materials_defined']==1 and audit['texture_count']==0 and audit['unique_mesh_triangles']==triangles
    data=auditor.Document(ROOT/paths['model']).data
    assert all('COLOR_0' in p['attributes'] for m in data['meshes'] for p in m['primitives'])
    preview_module=load_module('architecture_preview',ROOT/'build_architecture.py')
    settings=preview_module.preview([obj],asset_id,32)
    custom_directions={'F10-a':(.65,-1.5,.65),'F10-b':(1.4,-1.2,.3),'F11-a':(.55,-1.6,.08),'L02':(.9,-1.6,.05)}
    if asset_id in custom_directions:
        points=[v.co for v in obj.data.vertices]
        low=Vector([min(p[i] for p in points) for i in range(3)]);high=Vector([max(p[i] for p in points) for i in range(3)])
        camera=bpy.context.scene.camera;center=(low+high)/2
        camera.location=center+Vector(custom_directions[asset_id]).normalized()*max(high-low)*4
        camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler()
        projected=[camera.rotation_euler.to_quaternion().inverted()@(p-center) for p in points]
        sx=max(p.x for p in projected)-min(p.x for p in projected);sy=max(p.y for p in projected)-min(p.y for p in projected)
        aspect=bpy.context.scene.render.resolution_x/bpy.context.scene.render.resolution_y
        camera.data.ortho_scale=max(sx,sy*aspect)*1.2/min(1,aspect)
    # View suspended fixture from below, as in its approved image.
    if asset_id=='L01':
        camera=bpy.context.scene.camera;center=Vector((0,0,.1745));camera.location=center+Vector((.38,-1.6,-.50))*2
        camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.ortho_scale=1.20
    bpy.context.scene.view_settings.view_transform='AgX'
    bpy.context.scene.render.filepath=str(ROOT/paths['preview'])
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/paths['blend']))
    bpy.ops.render.render(write_still=True)
    assert sha(raw)==raw_hash
    input_rows=json.loads((ROOT.parents[1]/'Inputs/v01/batches/furniture.json').read_text())
    input_row=next(r for r in input_rows if r['image_id']==asset_id)
    fitting={
      'F10-a':'Countertop z=0.90 m; clear rear ledge depth 0.11 m, basin opening width0.64 depth0.36 m. Faucet/eyewash are separate components.',
      'F10-b':'H0.38 m above deck; origin at mounting-collar center. Suggested sink placement x0,y+0.235,z0.90 in Blender axes; spout reaches forward over basin.',
      'F10-c':'H0.45 m above deck; origin at mounting-base center. Suggested sink placement x-0.30,y+0.235,z0.90; paddle points inward. Cosmetic assembly, no safety-system claim.',
      'F11-a':'Outer W2.40 H2.35 D0.80 m. Sash guide clear span2.05 m; opening height about1.10 m. Centered duct placed at z2.35 reaches3.00 m ceiling.',
      'F11-b':'Outer W2.05 H0.95 D0.06 m; matches hood guide span. Pane is explicitly opaque proxy; glass/slide rig not implemented. Suggested raised position lower edge z1.02 m.',
      'F11-c':'Duct total H0.65 m and diameter0.40 m; center above hood canopy z2.35 for3.00 m assembly.',
      'L01':'Housing W0.90 D0.30 H0.10 m. Overall height includes short suspension rods and mounting tabs; CSV H0.10 refers to housing.'
    }.get(asset_id,'Meter bounds fitted to approved source dimensions; static fixture.')
    probe_record=ROOT/f'previews/fixture-normal-probes/{asset_id}.json'
    record={'schema_version':2,'image_id':asset_id,'source_id':budget['source_id'],'status':'CLEAN_RECONSTRUCTION_REQUIRES_RENDER_REVIEW',
      'route':'MESHY_INPUT_THEN_BLENDER_RECONSTRUCTION','blender_version':bpy.app.version_string,'paths':paths,
      'raw_model':f'models/raw/{asset_id}.glb','raw_sha256':raw_hash,'raw_preserved':True,
      'vr_model':paths['model'],'blend_scene':paths['blend'],'preview':paths['preview'],
      'model_sha256':audit['sha256'],'approved_reference':'../../Inputs/v01/'+input_row['file'],
      'provenance':{'initial_generation':'Meshy image-to-3D; immutable raw retained.','final_geometry':'Reconstructed in Blender from approved reference after normal-repair probe still showed overlapping/baked triangular creases. Raw mesh is not used verbatim.',
        'normal_probe_operations':json.loads(probe_record.read_text()) if probe_record.exists() else [],
        'normal_probe_preview':f'previews/fixture-normal-probes/{asset_id}.png','prior_processing_report':str(history.relative_to(ROOT)),
        'clean_material':'One shared-style vertex-color material, zero image textures; no baked crease shading.'},
      'component_budget':budget,'triangle_cap':budget['cap'],'actual_triangles':triangles,
      'geometry_processing':{'before':old.get('geometry_processing',{}).get('before'),'after':triangles,'cap':budget['cap'],'status':'RECONSTRUCTED_FROM_APPROVED_REFERENCE'},
      'authored_dimensions_before_scale_xyz_m':before_dims,'authoring_axis_scale':list(factors),
      'actual_dimensions_xyz_m':audit['base_geometry_scene_bounds_m']['dimensions'],'actual_bounds_xyz_m':audit['base_geometry_scene_bounds_m'],
      'component_fit_notes':fitting,'mesh_count':audit['mesh_count'],'material_count':1,'texture_count':0,'image_encoded_bytes':0,
      'texture_rgba8_base_bytes_estimate':0,'texture_rgba8_full_mip_bytes_estimate':0,'vertex_color':'COLOR_0',
      'preview_settings':settings,'glb_audit':audit,'checks':{'triangle_cap_passed':True,'raw_hash_unchanged':True,'one_material':True,'zero_image_textures':True,'vertex_colors_exported':True},
      'not_run':['Unity import','PICO device test','Quest device test','Functional assembly/rig/physics']}
    old_path.write_text(json.dumps(record,indent=2)+'\n');print('FIXTURE_REBUILT',asset_id,triangles,audit['base_geometry_scene_bounds_m']['dimensions'],flush=True)
    return record


def main():
    p=argparse.ArgumentParser();p.add_argument('--asset',action='append',choices=IDS)
    p.add_argument('--reconstruct',action='store_true')
    args=p.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    for asset_id in args.asset or IDS:
        if args.reconstruct:reconstruct(asset_id)
        else:probe(asset_id)


if __name__=='__main__':main()
