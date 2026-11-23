"""Author the 18 approved Blender-first furniture/prop components at meter scale.

Run: Blender --background --threads 4 --python build_blender_props.py
Optional: -- --only P14 P15 --no-render
Sources are parametric/editable Blender meshes, not generated Meshy substitutes.
All asset parts use one shared, texture-free vertex-color material. Preview scene
objects are excluded from exports. Reports measure the exported source geometry.
"""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
LAB = ROOT.parent.parent
PALETTE = {
    "white": "EDEEEB", "blue": "9DAFBC", "mid": "66899F", "navy": "344D5A",
    "metal": "A9B6C2", "teal": "70A8A5", "aqua": "A0CECB", "inside": "6F9E9B",
    "paper": "EFE8D8", "dark": "476572", "edge": "BAC8CE",
}


def linear(hex_color):
    values = [int(hex_color[i:i+2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in values) + (1,)


class Mesh:
    def __init__(self):
        self.verts, self.faces, self.colors = [], [], []

    def part(self, verts, faces, color):
        start = len(self.verts)
        self.verts.extend(verts)
        self.faces.extend(tuple(start + i for i in face) for face in faces)
        self.colors.extend([color] * len(faces) if isinstance(color, str) else color)

    def box(self, center, size, color):
        x, y, z = center
        a, b, c = (v / 2 for v in size)
        self.part([(x+sx*a, y+sy*b, z+sz*c) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)],
                  [(0,2,3,1),(4,5,7,6),(0,1,5,4),(1,3,7,5),(3,2,6,7),(2,0,4,6)], color)

    def prism(self, polygon, lo, hi, color):
        n = len(polygon)
        self.part([(x,y,z) for z in (lo,hi) for x,y in polygon],
                  [tuple(reversed(range(n))), tuple(range(n,2*n))] +
                  [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)], color)

    def clipped_box(self, center, size, cut, color):
        x,y,z=center; w,d,h=size
        self.prism([(x+px,y+py) for px,py in rect(w,d,cut)], z-h/2,z+h/2,color)

    def cylinder(self, start, end, radius, color, sides=8):
        direction = Vector(end)-Vector(start)
        axis=direction.normalized()
        tangent=axis.cross(Vector((0,0,1)))
        if tangent.length < .01: tangent=Vector((1,0,0))
        tangent.normalize(); bitangent=axis.cross(tangent).normalized()
        verts=[tuple(Vector(p)+radius*(math.cos(i*2*math.pi/sides)*tangent+math.sin(i*2*math.pi/sides)*bitangent))
               for p in (start,end) for i in range(sides)]
        self.part(verts,[tuple(reversed(range(sides))),tuple(range(sides,2*sides))]+
                  [(i,(i+1)%sides,(i+1)%sides+sides,i+sides) for i in range(sides)],color)

    def lathe(self, profile, sides=16, color="aqua", cap_start=True, cap_end=True, spout=False):
        """Profile is ordered bottom outside -> lip -> cavity floor; open mouth is real."""
        verts=[]
        for j,(radius,z) in enumerate(profile):
            for i in range(sides):
                angle=2*math.pi*i/sides
                r=radius
                # One restrained pouring lip; both inner/outer rim move together.
                if spout and z > max(p[1] for p in profile)*.91:
                    r *= 1 + .12*max(0, math.cos(angle+math.pi/2))**16
                verts.append((r*math.cos(angle),r*math.sin(angle),z))
        faces=[]; colors=[]
        for j in range(len(profile)-1):
            for i in range(sides):
                faces.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
                colors.append(color[j] if isinstance(color,list) else color)
        if cap_start:
            faces.append(tuple(reversed(range(sides)))); colors.append(color[0] if isinstance(color,list) else color)
        if cap_end:
            faces.append(tuple(range((len(profile)-1)*sides,len(profile)*sides)))
            colors.append(color[-1] if isinstance(color,list) else color)
        self.part(verts,faces,colors)

    def ring(self, profile, sides, color):
        self.lathe(profile+[profile[0]],sides,color,False,False)

    def tray(self, width, depth, height, wall=.006, color="white", clipped=.008):
        """Continuous outer shell, rim, inner walls and a true empty cavity."""
        loops=[rect(width*.94,depth*.94,clipped),rect(width,depth,clipped),
               rect(width-2*wall,depth-2*wall,clipped*.65),rect(width*.94-2*wall,depth*.94-2*wall,clipped*.65)]
        levels=[0,height,height,wall]
        n=len(loops[0]); verts=[(x,y,z) for loop,z in zip(loops,levels) for x,y in loop]
        faces=[tuple(reversed(range(n))),tuple(range(3*n,4*n))]
        for k in range(3):
            faces.extend((k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for i in range(n))
        self.part(verts,faces,color)

    def object(self, name):
        data=bpy.data.meshes.new(name+"_Mesh")
        data.from_pydata(self.verts,[],self.faces); data.update()
        # Recalculate coherent face orientation while preserving explicit cavities.
        obj=bpy.data.objects.new(name,data); bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.objects.active=obj; obj.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode="OBJECT")
        colors=data.color_attributes.new(name="Color",type="BYTE_COLOR",domain="CORNER")
        for polygon,color in zip(data.polygons,self.colors):
            for loop in polygon.loop_indices: colors.data[loop].color=linear(PALETTE[color])
        data.color_attributes.active_color=colors
        obj.data.materials.append(material())
        return obj


def rect(w,d,c=0):
    if c <= 0: return [(-w/2,-d/2),(w/2,-d/2),(w/2,d/2),(-w/2,d/2)]
    return [(-w/2+c,-d/2),(w/2-c,-d/2),(w/2,-d/2+c),(w/2,d/2-c),
            (w/2-c,d/2),(-w/2+c,d/2),(-w/2,d/2-c),(-w/2,-d/2+c)]


def material():
    name="VRLab_Shared_VertexPalette"
    mat=bpy.data.materials.get(name)
    if mat: return mat
    mat=bpy.data.materials.new(name); mat.use_nodes=True
    nodes=mat.node_tree.nodes; bsdf=nodes.get("Principled BSDF")
    attr=nodes.new("ShaderNodeVertexColor"); attr.layer_name="Color"
    mat.node_tree.links.new(attr.outputs["Color"],bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value=.79
    bsdf.inputs["Metallic"].default_value=0
    bsdf.inputs["Specular IOR Level"].default_value=.28
    mat.diffuse_color=linear(PALETTE["blue"])
    mat.use_backface_culling=False
    return mat


def front_panel(m,center,width,height,thickness,color,cut=.006):
    """A chamfered rectangle in the X/Z plane, facing toward negative Y."""
    local=Mesh(); local.clipped_box((0,0,0),(width,height,thickness),cut,color)
    x,y,z=center
    m.part([(x+a,y-c,z+b) for a,b,c in local.verts],local.faces,local.colors)


def f02():
    m=Mesh(); p=[(-.29,.29),(.29,.29),(.29,-.125),(.18,-.29),(-.18,-.29),(-.29,-.125)]
    m.prism(p,.065,.815,"blue")
    m.prism([(x*1.03448,y*1.03448) for x,y in p],.815,.86,"white")
    m.prism([(x*.95,y*.95) for x,y in p],.045,.075,"dark")
    for x,y in [(-.22,.22),(.22,.22),(-.145,-.22),(.145,-.22)]: m.box((x,y,.025),(.07,.07,.05),"mid")
    front_panel(m,(0,-.294,.447),.335,.665,.008,"dark")
    front_panel(m,(0,-.301,.447),.322,.648,.008,"blue")
    front_panel(m,(0,-.307,.447),.274,.586,.005,"edge")
    front_panel(m,(0,-.311,.447),.264,.576,.003,"blue")
    for z in (.43,.56): m.box((.119,-.319,z),(.012,.015,.015),"navy")
    front_panel(m,(.119,-.333,.495),.018,.155,.016,"navy",.003)
    return m


def f03():
    m=Mesh()
    for x in (-.425,.425): m.clipped_box((x,.105,.425),(.045,.04,.85),.006,"navy")
    for z in (.14,.635):
        m.clipped_box((0,-.005,z),(1.10,.25,.036),.006,"white")
        m.box((0,.103,z+.022),(1.08,.018,.015),"edge")
        for x in (-.425,.425):
            # Solid triangular structural bracket, not an unsupported shelf.
            m.part([(x+s*.018,y,zz) for s in (-1,1) for y,zz in ((.09,z-.02),(-.09,z-.02),(.09,z-.17))],
                   [(0,2,1),(3,4,5),(0,1,4,3),(1,2,5,4),(2,0,3,5)],"mid")
    return m


def f07():
    m=Mesh(); m.clipped_box((0,0,.04),(1.335,.14,.08),.004,"blue")
    m.clipped_box((0,0,.09),(1.35,.15,.02),.004,"white")
    m.box((0,.064,.055),(1.32,.005,.025),"edge")
    return m


def f08():
    m=Mesh(); m.clipped_box((0,0,.051),(.215,.49,.102),.004,"blue")
    m.clipped_box((0,0,.111),(.225,.50,.018),.004,"white")
    front_panel(m,(0,-.247,.052),.184,.071,.003,"dark",.003)
    front_panel(m,(0,-.249,.052),.178,.064,.002,"blue",.003)
    return m


def f09():
    m=Mesh(); front_panel(m,(0,.034,.08),.75,.16,.024,"blue",.014)
    front_panel(m,(0,.020,.08),.718,.128,.004,"edge",.01)
    front_panel(m,(0,.016,.08),.708,.118,.003,"blue",.008)
    for x in (-.25,0,.25):
        m.cylinder((x,.012,.105),(x,.003,.105),.022,"mid",6)
        # Six-sided section swept down, out and upward into a sturdy J.
        path=[(x,-.006,.119),(x,-.006,.052),(x,-.035,.033),(x,-.057,.049),(x,-.057,.073)]
        verts=[]; n=6
        for k,p in enumerate(path):
            tangent=Vector(path[min(k+1,len(path)-1)])-Vector(path[max(0,k-1)])
            tangent.normalize(); u=Vector((1,0,0)); v=tangent.cross(u).normalized()
            for i in range(n): verts.append(tuple(Vector(p)+.010*(u*math.cos(i*2*math.pi/n)+v*math.sin(i*2*math.pi/n))))
        faces=[tuple(reversed(range(n))),tuple(range((len(path)-1)*n,len(path)*n))]
        faces += [(k*n+i,k*n+(i+1)%n,(k+1)*n+(i+1)%n,(k+1)*n+i) for k in range(len(path)-1) for i in range(n)]
        m.part(verts,faces,"metal")
    return m


def perforated_plate(m,width,depth,z,thickness,radius,rows=2,columns=3,bottom=False):
    """True holes in a thin folded plate; underside can intentionally be two-sided."""
    for row in range(rows):
        for col in range(columns):
            x=-width/2+(col+.5)*width/columns; y=-depth/2+(row+.5)*depth/rows
            hw=width/columns/2; hd=depth/rows/2
            outer=[(-hw,-hd),(0,-hd),(hw,-hd),(hw,0),(hw,hd),(0,hd),(-hw,hd),(-hw,0)]
            # Ring ordering starts at southwest and tracks the boundary.
            angles=[-3*math.pi/4,-math.pi/2,-math.pi/4,0,math.pi/4,math.pi/2,3*math.pi/4,math.pi]
            verts=[(x+a,y+b,z) for a,b in outer]+[(x+radius*math.cos(a),y+radius*math.sin(a),z) for a in angles]
            verts += [(x+radius*math.cos(a),y+radius*math.sin(a),z-thickness) for a in angles]
            faces=[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)]
            faces += [(8+i,8+(i+1)%8,16+(i+1)%8,16+i) for i in range(8)]
            if bottom:
                verts += [(x+a,y+b,z-thickness) for a,b in outer]
                faces += [(24+i,16+i,16+(i+1)%8,24+(i+1)%8) for i in range(8)]
            m.part(verts,faces,"navy")
    # Four outside edge strips; top/underside cells meet without cracks.
    loop=rect(width,depth)
    m.part([(x,y,zz) for zz in (z-thickness,z) for x,y in loop],[(i,(i+1)%4,(i+1)%4+4,i+4) for i in range(4)],"navy")


def p03rack():
    m=Mesh(); m.box((0,0,.02),(.28,.12,.04),"blue")
    for x in (-.132,.132): m.clipped_box((x,0,.085),(.016,.12,.090),.003,"white")
    perforated_plate(m,.248,.112,.122,.009,.016)
    for x in (-.248/3,0,.248/3):
        for y in (-.028,.028):
            m.part([(x+.016*math.cos(i*math.pi/3),y+.016*math.sin(i*math.pi/3),.0401) for i in range(6)],[(0,1,2,3,4,5)],"mid")
    return m


def p03tube():
    m=Mesh()
    # Small 25mm background tube: eight sides preserves the source family cap.
    m.lathe([(.006,0),(.0125,.008),(.0125,.112),(.013,.115),(.013,.14)],8,
            ["aqua","aqua","edge","navy","navy"])
    return m


def p04():
    m=Mesh()
    for z in (.003,.037): m.clipped_box((0,0,z),(.16,.22,.006),.004,"mid")
    m.box((.003,.001,.020),(.146,.206,.028),"paper")
    m.box((-.076,0,.020),(.008,.217,.032),"navy")
    return m


def p05():
    m=Mesh(); m.clipped_box((0,0,.0025),(.28,.19,.005),.005,"navy")
    # Broad page curves modeled as five useful longitudinal spans per side.
    for sign in (-1,1):
        profile=[(sign*x,z) for x,z in [(0,.008),(.018,.018),(.055,.025),(.095,.023),(.133,.014)]]
        vertices=[(x,y,z) for y in (-.088,.088) for x,z in profile]
        vertices += [(0,-.088,.006),(sign*.133,-.088,.006),(0,.088,.006),(sign*.133,.088,.006)]
        faces=[(i,i+1,i+6,i+5) for i in range(4)]
        faces += [(10,11,4,3,2,1,0),(12,5,6,7,8,9,13),(10,12,13,11),(11,13,9,4),(10,0,5,12)]
        m.part(vertices,faces,"paper")
    m.box((.016,-.083,.006),(.012,.05,.002),"teal")
    return m


def p06bin():
    m=Mesh(); m.tray(.27,.18,.10,.006,"white",.006)
    # Shallow grip inset: no through-hole or invented handle.
    front_panel(m,(0,-.0897,.077),.065,.018,.001,"edge",.004)
    front_panel(m,(0,-.0903,.079),.059,.013,.001,"white",.003)
    return m


def p06organizer():
    m=Mesh(); m.tray(.27,.18,.04,.005,"white",.004)
    for x in (-.043,.043): m.box((x,0,.022),(.005,.166,.036),"white")
    # Stop cross dividers at the longitudinal walls: no coplanar overlapping tops.
    for left,right in ((-.127,-.0455),(-.0405,.0405),(.0455,.127)):
        m.box(((left+right)/2,0,.022),(right-left,.005,.036),"white")
    return m


def p06dish():
    m=Mesh(); m.lathe([(.070,0),(.09,.025),(.085,.025),(.068,.004)],20,"white")
    return m


def p10():
    m=Mesh(); front_panel(m,(0,0,.275),.42,.55,.027,"blue",.016)
    front_panel(m,(0,-.016,.275),.378,.506,.005,"navy",.006)
    front_panel(m,(0,-.019,.275),.367,.495,.004,"white",.005)
    m.box((0,.015,.275),(.38,.008,.50),"mid")
    return m


def p12():
    m=Mesh(); panel=Mesh()
    perforated_plate(panel,.45,.42,0,.023,.007,bottom=True)
    # Rotate a perforated XY plate into upright XZ with the light-blue face forward.
    m.part([(x,-z+.085,y+.21) for x,y,z in panel.verts],panel.faces,["blue"]*len(panel.faces))
    for x in (-.145,0,.145):
        for z in (.08,.235): m.cylinder((x,.080,z),(x,-.104,z+.165),.012,"white",8)
    tray=Mesh(); tray.tray(.45,.22,.035,.006,"mid",.006)
    m.part([(x,y-.002,z) for x,y,z in tray.verts],tray.faces,tray.colors)
    return m


def p14():
    m=Mesh(); m.lathe([(.050,0),(.055,.006),(.055,.132),(.058,.136),(.058,.14),(.053,.14),(.050,.132),(.050,.008)],
                       16,["aqua","aqua","aqua","aqua","aqua","inside","inside","inside"],spout=True)
    return m


def p15():
    m=Mesh(); m.cylinder((0,0,0),(0,0,.014),.035,"mid",6)
    m.lathe([(.021,.014),(.024,.022),(.024,.229),(.027,.236),(.025,.24),(.020,.236),(.020,.026)],
            16,["aqua","aqua","aqua","aqua","inside","inside","inside"],spout=True)
    return m


def p16flask():
    m=Mesh()
    # 16 radial sectors; shoulder/belly intervals follow the approved rounded silhouette.
    # A true single bottom pole avoids tiny hidden faces and preserves the ring budget.
    profile=[(.050,.017),(.076,.052),(.080,.087),(.060,.132),(.024,.16),(.028,.246),(.025,.25),(.019,.246),(.019,.17)]
    verts=[(0,0,0)]+[(r*math.cos(i*math.pi/8),r*math.sin(i*math.pi/8),z) for r,z in profile for i in range(16)]
    faces=[(0,1+(i+1)%16,1+i) for i in range(16)]; colors=["aqua"]*16
    for j in range(len(profile)-1):
        faces += [(1+j*16+i,1+j*16+(i+1)%16,1+(j+1)*16+(i+1)%16,1+(j+1)*16+i) for i in range(16)]
        colors += ["inside" if j>=6 else "aqua"]*16
    faces.append(tuple(range(1+(len(profile)-1)*16,1+len(profile)*16))); colors.append("inside")
    m.part(verts,faces,colors)
    return m


def p16support():
    # Sixteen aligned sectors and fitted inner radius cradle, rather than intersect,
    # the flask's lower belly. Co-center both parts at the same z=0 base.
    m=Mesh(); m.ring([(.065,0),(.065,.035),(.064,.035),(.042,0)],16,"navy")
    return m


# Exact component envelopes in authoring X-width / Y-depth / Z-height, meters.
# Source family assembly allowances are checked separately below.
ASSETS={
    "F02":(f02,(.60,.60,.86),560), "F03":(f03,(1.10,.25,.85),400),
    "F07":(f07,(1.35,.15,.10),600), "F08":(f08,(.225,.50,.12),320),
    "F09":(f09,(.75,.10,.16),360), "P03-rack":(p03rack,(.28,.12,.13),294),
    "P03-tube":(p03tube,(.025,.025,.14),78), "P04":(p04,(.16,.22,.04),120),
    "P05":(p05,(.28,.19,.025),260), "P06-bin":(p06bin,(.27,.18,.10),240),
    "P06-organizer":(p06organizer,(.27,.18,.04),240), "P06-dish":(p06dish,(.18,.18,.025),240),
    "P10":(p10,(.42,.035,.55),180), "P12":(p12,(.45,.22,.42),600),
    "P14":(p14,(.12,.12,.14),350), "P15":(p15,(.07,.07,.24),320),
    "P16-flask":(p16flask,(.16,.16,.25),292), "P16-support":(p16support,(.13,.13,.035),128),
}


def bounds(obj):
    points=[obj.matrix_world@v.co for v in obj.data.vertices]
    lo=Vector([min(p[i] for p in points) for i in range(3)])
    hi=Vector([max(p[i] for p in points) for i in range(3)])
    return lo,hi


def fit(obj,size):
    lo,hi=bounds(obj); old=hi-lo
    for v in obj.data.vertices:
        for i in range(3): v.co[i]=(v.co[i]-(lo[i]+hi[i])/2)*size[i]/old[i]
        v.co.z+=size[2]/2
    obj.data.update()


def setup_preview(obj,size):
    scene=bpy.context.scene
    scene.render.engine="CYCLES"; scene.cycles.device="CPU"; scene.cycles.samples=24
    scene.cycles.use_denoising=True
    scene.render.resolution_x=768; scene.render.resolution_y=768; scene.render.resolution_percentage=100
    scene.render.image_settings.file_format="PNG"
    scene.render.film_transparent=False
    if scene.world is None: scene.world=bpy.data.worlds.new('PreviewWorld')
    scene.world.color=(.65,.65,.65)
    scene.world.use_nodes=True
    scene.world.node_tree.nodes["Background"].inputs["Color"].default_value=(.65,.69,.72,1)
    scene.world.node_tree.nodes["Background"].inputs["Strength"].default_value=.6
    scene.view_settings.view_transform="AgX"
    stage=bpy.data.collections.new("PREVIEW_ONLY_NOT_EXPORTED"); scene.collection.children.link(stage)
    def into_stage(o):
        for c in list(o.users_collection): c.objects.unlink(o)
        stage.objects.link(o)
    maxdim=max(size); target=Vector((0,0,size[2]*.48))
    elevation=1.2 if obj.name=='P12' else 2.0
    bpy.ops.object.camera_add(location=target+Vector((1.9,-3.1,elevation))*maxdim)
    camera=bpy.context.object; camera.rotation_euler=(target-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.type="ORTHO"; camera.data.ortho_scale=maxdim*1.48; into_stage(camera); scene.camera=camera
    # For tall props the regular angle is still high enough to reveal their open mouths.
    for name,loc,power,spread in [("Softbox",(-2,-3,5),75,3.0),("Fill",(3,-.5,2),28,2.5),("Rim",(0,3,3),45,2.0)]:
        bpy.ops.object.light_add(type="AREA",location=Vector(loc)*maxdim)
        light=bpy.context.object; light.name=name; light.data.energy=power*maxdim*maxdim
        light.data.shape="DISK"; light.data.size=spread*maxdim
        light.rotation_euler=(target-light.location).to_track_quat('-Z','Y').to_euler(); into_stage(light)
    bpy.ops.mesh.primitive_plane_add(size=maxdim*200,location=(0,0,-maxdim*.002))
    floor=bpy.context.object; floor.name="PreviewGround_NOT_EXPORTED"; into_stage(floor)
    mat=bpy.data.materials.new("PreviewOnlyGround"); mat.diffuse_color=(.58,.62,.66,1); mat.use_nodes=True
    mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.58,.62,.66,1)
    mat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=.9
    floor.data.materials.append(mat)
    return scene


def export_one(asset_id,no_render=False):
    builder,size,cap=ASSETS[asset_id]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene; scene.unit_settings.system='METRIC'; scene.unit_settings.scale_length=1
    obj=builder().object(asset_id); fit(obj,size)
    obj['source_id']=asset_id.split('-')[0]; obj['route']='BLENDER_REFERENCE'
    obj['approved_input_image_id']=asset_id
    obj['units']='meters'; obj['material_policy']='opaque_vertex_color_shared_palette_no_textures'
    obj.data.calc_loop_triangles(); tris=len(obj.data.loop_triangles)
    if tris>cap: raise ValueError(f'{asset_id}: {tris} triangles exceeds component cap {cap}')
    lo,hi=bounds(obj)
    source=ROOT/'scenes/blender'/f'{asset_id}.blend'
    glb=ROOT/'models/blender'/f'{asset_id}.glb'
    preview=ROOT/'previews'/f'{asset_id}.png'
    for p in (source,glb,preview): p.parent.mkdir(parents=True,exist_ok=True)
    # One material + COLOR_0 preserves the entire approved palette without a bitmap.
    bpy.ops.object.select_all(action='DESELECT'); obj.select_set(True); bpy.context.view_layer.objects.active=obj
    bpy.ops.export_scene.gltf(filepath=str(glb),export_format='GLB',use_selection=True,
                             export_yup=True,export_materials='EXPORT',export_vertex_color='MATERIAL',
                             export_normals=True,export_texcoords=False,export_cameras=False,export_lights=False)
    scene=setup_preview(obj,size)
    bpy.ops.wm.save_as_mainfile(filepath=str(source))
    if not no_render:
        scene.render.filepath=str(preview); bpy.ops.render.render(write_still=True)
    report={"image_id":asset_id,"source_id":asset_id.split('-')[0],"route":"BLENDER_REFERENCE",
            "triangles":tris,"component_cap":cap,"cap_status":"PASS",
            "dimensions_m":{"width_x":round(hi.x-lo.x,6),"depth_y":round(hi.y-lo.y,6),"height_z":round(hi.z-lo.z,6)},
            "origin":"horizontal center, base at z=0; Blender Z-up, GLB Y-up",
            "mesh_objects":1,"materials":1,"textures":0,"vertex_color":"COLOR_0",
            "source":str(source.relative_to(ROOT)),"blend_scene":str(source.relative_to(ROOT)),
            "glb":str(glb.relative_to(ROOT)),"vr_model":str(glb.relative_to(ROOT)),
            "preview":str(preview.relative_to(ROOT)),"glb_sha256":hashlib.sha256(glb.read_bytes()).hexdigest(),
            "preview_status":"NOT_RENDERED" if no_render else "RENDERED_PENDING_VISUAL_REVIEW"}
    p=ROOT/'audits/blender_props'/f'{asset_id}.json'; p.parent.mkdir(parents=True,exist_ok=True)
    p.write_text(json.dumps(report,indent=2)+'\n')
    canonical=ROOT/'processing'/f'{asset_id}.json'; canonical.parent.mkdir(parents=True,exist_ok=True)
    canonical.write_text(json.dumps(report,indent=2)+'\n')
    print('BLENDER_PROP_RESULT '+json.dumps(report),flush=True)
    return report


def assembly_report():
    records={}
    for asset_id in ASSETS:
        p=ROOT/'audits/blender_props'/f'{asset_id}.json'
        if p.exists(): records[asset_id]=json.loads(p.read_text())
    rows={r['id']:r for r in csv.DictReader((LAB/'asset-manifest.csv').open())}
    families={}
    for source in sorted({a.split('-')[0] for a in ASSETS}):
        component_ids=[a for a in ASSETS if a.split('-')[0]==source]
        if not all(a in records for a in component_ids): continue
        count=int(rows[source]['instances']); target=int(rows[source]['tri_target_per_instance']); cap=int(rows[source]['tri_cap_per_instance'])
        if source=='P03':
            weights={'P03-rack':1,'P03-tube':2}
            total=sum(records[a]['triangles']*w for a,w in weights.items())*count
            note='Five six-slot racks; two tubes per rack (ten tube instances), four empty slots each. Tube base z=.04m seats on rack base, assembly height .18m. Plate uses a two-sided thin sheet with hole collars; no hidden underside duplicate.'
        elif source=='P06':
            weights={'P06-bin':4,'P06-organizer':1,'P06-dish':2}
            total=sum(records[a]['triangles']*w for a,w in weights.items())
            note='Seven placed instances: four bins, one six-compartment organizer, two dishes; individually capped, not seven copies of every variant.'
        else:
            weights={a:1 for a in component_ids}
            total=sum(records[a]['triangles'] for a in component_ids)*count
            note='One source-derived instance per manifest placement.'
            if source=='P16': note='Flask and support ring are separate components of one source family. Co-center both at base z=0; ring cradles the spherical lower body. Opaque inner neck cavity terminates below shoulder, not a physics liquid container.'
        assert total<=cap*count,(source,total,cap*count)
        families[source]={"room_instances":count,"component_multiplicity":weights,"actual_room_triangles":total,
                          "manifest_target_total":target*count,"manifest_cap_total":cap*count,"cap_status":"PASS","notes":note}
    report={"schema_version":1,"route":"BLENDER_REFERENCE","components_completed":len(records),
            "expected_components":18,"measurement":"Blender source triangles, meters; GLB also emitted for independent audit",
            "material_policy":"One shared opaque vertex-color material per asset; zero texture images; no transparent overdraw.",
            "families":families,"components":records,
            "limitations":["No Unity import, runtime draw-call measurement or headset performance verification.",
                            "Glass is an approved opaque shape proxy. No numeric calibration or chemical contents.",
                            "F07/F08 remain optional cosmetic add-ons; exact fit against current functional bench is a scene-assembly step.",
                            "P12 is the approved empty drying rack. Added drying vessels must use its remaining family allowance or replace other geometry."]}
    report['actual_room_triangles']=sum(v['actual_room_triangles'] for v in families.values())
    report['room_target_triangles']=sum(v['manifest_target_total'] for v in families.values())
    report['room_cap_triangles']=sum(v['manifest_cap_total'] for v in families.values())
    path=ROOT/'audits/blender-props.json'; path.parent.mkdir(parents=True,exist_ok=True)
    path.write_text(json.dumps(report,indent=2)+'\n')
    print('BLENDER_PROP_ASSEMBLY '+json.dumps({k:report[k] for k in ('components_completed','actual_room_triangles','room_target_triangles','room_cap_triangles')}),flush=True)


def main():
    argv=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    parser=argparse.ArgumentParser(); parser.add_argument('--only',nargs='+',choices=sorted(ASSETS)); parser.add_argument('--no-render',action='store_true')
    args=parser.parse_args(argv)
    for asset_id in (args.only or list(ASSETS)): export_one(asset_id,args.no_render)
    assembly_report()


if __name__=='__main__': main()
