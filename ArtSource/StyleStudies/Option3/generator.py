"""Original cozy toy-village chemistry style study. Isolated from the application.

Run with Blender --background --threads 4 --python generator.py -- [--draft]
Every model, UI card, wordmark and presentation scene is editable 3D geometry.
Reference images inform broad style only; no imported third-party art/models.
"""
import bpy
import math
import json
import sys
import argparse
import struct
import re
from pathlib import Path
from mathutils import Vector

OUT = Path(__file__).resolve().parent
M = {}
ROOT = None
COL = None
MODELS = {}
ICONS = {}
PALETTE = {
    'Cream': '#fff1cc', 'Paper': '#fff9e8', 'Leaf': '#668447', 'Mint': '#b6d5a4',
    'Peach': '#edaa7b', 'Berry': '#b9565c', 'Sky': '#a4cad2', 'Butter': '#f2cf75',
    'Wood': '#bc8658', 'WoodLight': '#dab17c', 'Ink': '#414f38', 'Plum': '#664754',
    'White': '#fffefd', 'Carbon': '#424447', 'Oxygen': '#dc5253', 'Nitrogen': '#6598d6',
    'Hydrogen': '#c7d6e6', 'Bond': '#2ea8db', 'Water': '#85c7d0', 'Ground': '#e9e5cc', 'Red': '#e66b64', 'Hover':'#37bba2',
}
# Exact application-owned scientific category colors; decorative colors stay separate.
CATEGORY_COLORS = {
    'Alkali metal':(.84,.33,.31), 'Alkaline earth metal':(.88,.56,.24),
    'Transition metal':(.76,.62,.22), 'Post-transition metal':(.40,.60,.46),
    'Metalloid':(.27,.60,.60), 'Nonmetal':(.29,.52,.84), 'Halogen':(.47,.68,.24),
    'Noble gas':(.57,.42,.80), 'Lanthanide':(.80,.40,.62), 'Actinide':(.68,.34,.44),
}

def color(h):
    srgb=[int(h[i:i+2],16)/255 for i in (1,3,5)]
    return tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in srgb)+(1,)

def materials():
    for name, h in PALETTE.items():
        mat=bpy.data.materials.new('Village · '+name); mat.diffuse_color=color(h); mat.use_nodes=True
        bs=mat.node_tree.nodes.get('Principled BSDF'); bs.inputs['Base Color'].default_value=color(h)
        bs.inputs['Roughness'].default_value=.78
        bs.inputs['Specular IOR Level'].default_value=.25
        if name in ['Cream','Paper','Wood','WoodLight']:
            noise=mat.node_tree.nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=32 if name in ['Cream','Paper'] else 7
            noise.inputs['Detail'].default_value=2
            bump=mat.node_tree.nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.10;bump.inputs['Distance'].default_value=.004
            mat.node_tree.links.new(noise.outputs['Fac'],bump.inputs['Height']);mat.node_tree.links.new(bump.outputs['Normal'],bs.inputs['Normal'])
        M[name]=mat
    for category,rgb in CATEGORY_COLORS.items():
        mat=bpy.data.materials.new('Scientific category · '+category);mat.use_nodes=True
        mat.diffuse_color=(*rgb,1);bs=mat.node_tree.nodes.get('Principled BSDF')
        bs.inputs['Base Color'].default_value=(*rgb,1);bs.inputs['Roughness'].default_value=.78
        bs.inputs['Specular IOR Level'].default_value=.25;M['Category:'+category]=mat
    mat=bpy.data.materials.new('Village · clear sample glass');mat.use_nodes=True
    bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Base Color'].default_value=(.8,.96,1,1)
    bs.inputs['Roughness'].default_value=.1;bs.inputs['Transmission Weight'].default_value=.92;bs.inputs['IOR'].default_value=1.08
    M['Glass']=mat
    mat=bpy.data.materials.new('Village · soap film');mat.use_nodes=True
    n=mat.node_tree.nodes;n.clear();out=n.new('ShaderNodeOutputMaterial');mix=n.new('ShaderNodeMixShader')
    trans=n.new('ShaderNodeBsdfTransparent');gloss=n.new('ShaderNodeBsdfPrincipled')
    gloss.inputs['Base Color'].default_value=(.65,.92,.89,1);gloss.inputs['Roughness'].default_value=.12
    gloss.inputs['Metallic'].default_value=.25
    layer=n.new('ShaderNodeLayerWeight');ramp=n.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].position=.05;ramp.color_ramp.elements[0].color=(.36,.36,.36,1)
    ramp.color_ramp.elements[1].position=.48;ramp.color_ramp.elements[1].color=(.014,.014,.014,1)
    l=mat.node_tree.links;l.new(layer.outputs['Facing'],ramp.inputs[0]);l.new(ramp.outputs[0],mix.inputs[0])
    l.new(trans.outputs[0],mix.inputs[1]);l.new(gloss.outputs[0],mix.inputs[2]);l.new(mix.outputs[0],out.inputs[0]);M['Film']=mat
    for state,tint in [('Hover','Hover'),('Ready','Red')]:
        tinted=mat.copy();tinted.name='Village · '+state+' soap film'
        tinted.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=color(PALETTE[tint])
        M['Film'+state]=tinted

FONT_PATH='/System/Library/Fonts/Supplemental/Arial Rounded Bold.ttf'
BODY_PATH='/System/Library/Fonts/Supplemental/Trebuchet MS.ttf'
FONT=None;BODY=None

def attach(obj,name,mat,parent=None):
    obj.name=name
    if mat:obj.data.materials.append(M[mat])
    if COL and obj.name not in COL.objects:
        for c in list(obj.users_collection):c.objects.unlink(obj)
        COL.objects.link(obj)
    obj.parent=ROOT if parent is None else parent
    return obj

def empty(name,loc=(0,0,0),parent=None):
    ob=bpy.data.objects.new(name,None);COL.objects.link(ob);ob.parent=ROOT if parent is None else parent;ob.location=loc;return ob

def box(name,loc,size,mat,bevel=.06,rot=(0,0,0),parent=None):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=o.modifiers.new('Soft carved corners','BEVEL');mod.width=min(bevel,min(size)*.4);mod.segments=2
        bpy.ops.object.modifier_apply(modifier=mod.name)
    o.rotation_euler=rot
    return attach(o,name,mat,parent)

def sphere(name,loc,r,mat,scale=(1,1,1),segments=12,rings=8,parent=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments,ring_count=rings,radius=r,location=loc)
    o=bpy.context.object;o.scale=scale;return attach(o,name,mat,parent)

def cylinder(name,loc,r,depth,mat,vertices=12,rot=(0,0,0),parent=None,r2=None):
    bpy.ops.mesh.primitive_cone_add(vertices=vertices,radius1=r,radius2=r if r2 is None else r2,depth=depth,location=loc)
    o=bpy.context.object;o.rotation_euler=rot
    mod=o.modifiers.new('Rounded pottery edge','BEVEL');mod.width=min(.028,depth*.16,r*.1);mod.segments=2
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return attach(o,name,mat,parent)

def bar(name,a,b,r,mat,parent=None):
    a,b=Vector(a),Vector(b);o=cylinder(name,(a+b)/2,r,(b-a).length,mat,10,parent=parent)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o

def torus(name,loc,major,minor,mat,rot=(0,0,0),parent=None,majorseg=32):
    bpy.ops.mesh.primitive_torus_add(major_segments=majorseg,minor_segments=6,location=loc,major_radius=major,minor_radius=minor)
    o=bpy.context.object;o.rotation_euler=rot;return attach(o,name,mat,parent)

def curve(name,points,r,mat,parent=None,cyclic=False):
    data=bpy.data.curves.new(name,'CURVE');data.dimensions='3D';data.resolution_u=1;data.bevel_depth=r;data.bevel_resolution=2
    s=data.splines.new('POLY');s.points.add(len(points)-1)
    for p,co in zip(s.points,points):p.co=(*co,1)
    s.use_cyclic_u=cyclic;o=bpy.data.objects.new(name,data);COL.objects.link(o);o.parent=ROOT if parent is None else parent
    data.materials.append(M[mat]);return o

def arc(name,center,r,start,end,mat,width=.025,parent=None):
    x,y,z=center
    return curve(name,[(x+r*math.cos(a),y,z+r*math.sin(a)) for a in [math.radians(start+(end-start)*i/30) for i in range(31)]],width,mat,parent)

def text(name,body,loc,size=.16,mat='Ink',align='CENTER',rot=(math.pi/2,0,0),parent=None,font=None,extrude=.001):
    body=body.replace('·','/').replace('−','-').replace('→','->').replace('‹','<').replace('›','>')
    d=bpy.data.curves.new(name,'FONT');d.body=body;d.size=size;d.align_x=align;d.align_y='CENTER';d.space_character=1.05
    d.extrude=extrude;d.bevel_depth=.0005;d.font=font or BODY
    o=bpy.data.objects.new(name,d);COL.objects.link(o);o.location=loc;o.rotation_euler=rot;o.parent=ROOT if parent is None else parent;d.materials.append(M[mat]);return o

def badge(name,label,x,y,z,w=.8,h=.22,mat='Paper',fontsize=.10):
    box(name+' paper',(x,y,z),(w,.035,h),mat,.05)
    text(name+' text',label,(x,y-.026,z),fontsize)

def mesh(name,verts,faces,mat,parent=None):
    d=bpy.data.meshes.new(name);d.from_pydata(verts,[],faces);d.update();o=bpy.data.objects.new(name,d);COL.objects.link(o);o.parent=ROOT if parent is None else parent;d.materials.append(M[mat]);return o

def roof(name,loc,w,d,h,mat='Berry'):
    x,y,z=loc
    return mesh(name,[(x-w/2,y-d/2,z),(x+w/2,y-d/2,z),(x,y-d/2,z+h),(x-w/2,y+d/2,z),(x+w/2,y+d/2,z),(x,y+d/2,z+h)],[(0,1,2),(5,4,3),(0,3,4,1),(0,2,5,3),(1,4,5,2)],mat)

def leaf(name,loc,scale=.2,mat='Leaf',angle=0):
    x,y,z=loc;v=[(-.5,0,0),(0,-.2,.13),(.5,0,0),(0,.2,.13),(0,0,.22)]
    co=[(x+scale*(a*math.cos(angle)-b*math.sin(angle)),y+scale*(a*math.sin(angle)+b*math.cos(angle)),z+scale*c) for a,b,c in v]
    return mesh(name,co,[(0,1,4),(1,2,4),(2,3,4),(3,0,4),(0,3,2,1)],mat)

def star(name,loc,r=.09,mat='Butter'):
    x,y,z=loc;points=[]
    for i in range(10):
        a=math.pi/2+i*math.pi/5;rr=r if i%2==0 else r*.46;points.append((x+rr*math.cos(a),y,z+rr*math.sin(a)))
    return mesh(name,points,[tuple(range(10))],mat)

def feet(w=.9,d=.65,z=.11):
    for x in (-w/2,w/2):
        for y in (-d/2,d/2):box('Squat wooden foot',(x,y,z),(.19,.2,.22),'Wood',.05)

def molecule(loc=(0,0,0),s=1,kind='water'):
    x,y,z=loc
    atoms=[((0,0,0),'Oxygen',.15),((-.28,0,-.217),'Hydrogen',.105),((.28,0,-.217),'Hydrogen',.105)] if kind=='water' else [((-.16,0,0),'Carbon',.15),((.16,0,0),'Carbon',.15),((.42,0,.15),'Oxygen',.14),((-.34,0,.22),'Hydrogen',.09),((-.3,0,-.24),'Hydrogen',.09),((.1,0,.25),'Hydrogen',.09)]
    for p,m,r in atoms:sphere('Scientific atom '+m,(x+p[0]*s,y+p[1]*s,z+p[2]*s),r*s,m)
    for p,_,_ in atoms[1:]:bar('Scientific bond',(x+atoms[0][0][0]*s,y,z),(x+p[0]*s,y+p[1]*s,z+p[2]*s),.027*s,'Bond')

def guide():
    feet(.8,.5)
    box('Book-shaped case',(0,0,.55),(1.38,.30,.95),'Leaf',.16)
    box('Cream page block',(.04,-.17,.57),(1.21,.07,.77),'Paper',.09)
    box('Cloth spine',(-.60,-.02,.57),(.18,.38,.94),'Peach',.06)
    badge('Chapter ribbon','FIELD GUIDE',.10,-.225,.86,.95,.16,'Butter',.09)
    text('Guide chapter','A little curiosity.',(.04,-.225,.63),.105)
    text('Guide body','Pick an atom.\nMake a discovery.',(.04,-.225,.42),.095)
    star('Friendly star',(.48,-.23,.38),.09)
    return 'Book-shaped field guide with cloth spine, cream pages and sturdy toy feet.'

def periodic():
    feet(1.05,.55)
    box('Rounded classroom board',(0,0,.78),(1.75,.20,1.32),'Wood',.14)
    box('Board face',(0,-.13,.78),(1.61,.045,1.18),'Paper',.09)
    text('Table header','ELEMENT GARDEN',(0,-.17,1.28),.105,font=FONT)
    elements=json.loads((OUT.parents[2]/'Assets/DrMole/Content/Resources/DrMoleContent/periodic-table.json').read_text())['elements']
    assert {e['category'] for e in elements} == set(CATEGORY_COLORS), 'All ten scientific category mappings must remain explicit.'
    for e in elements:
        col=e['column'];row=e['row'];sym=e['symbol'];x=(col-9.5)*.083;z=1.13-(row-1)*.082
        mat='Category:'+e['category']
        box('Element tile '+sym,(x,-.18,z),(.074,.028,.074),mat,.012)
        text('Element '+sym,sym,(x,-.199,z),.036,'Ink',font=FONT)
    badge('Table caption','ELEMENTS  /  EXPLORE',(0),-.18,.26,1.25,.15,'Cream',.085)
    return 'Warm wood classroom lectern with all 118 elements in the existing verified 18-column layout and all ten exact scientific category colors.'

def cradle():
    cylinder('Pebble cradle foot',(0,0,.13),.51,.26,'Mint',12,r2=.43)
    cylinder('Thick stem',(0,0,.47),.12,.55,'Wood',10,r2=.095)
    for side in [-1,1]:bar('U cradle branch',(0,0,.64),(side*.30,0,.84),.095,'Butter')
    molecule((0,0,1.02),.85)
    badge('Cradle tag','CRADLE',0,-.48,.17,.56,.16,'Paper',.08)
    return 'Pebble base and wooden wishbone cradle with open scientific molecule support.'

def maker():
    feet(.65,.52)
    cylinder('Apricot pottery body',(0,0,.40),.57,.53,'Peach',12,r2=.48)
    cylinder('Cream landing platter',(0,0,.71),.61,.14,'Cream',16)
    torus('Mint landing rim',(0,0,.79),.51,.05,'Mint')
    molecule((0,0,.99),.86)
    badge('Maker tag','MATTER MAKER',0,-.53,.45,.82,.21,'Paper',.085)
    return 'Squat apricot model-to-sample pad with a cream landing plate and clear semantic atom colors.'

def vial_body(name,x=0,y=0,scale=1,content=True):
    cylinder(name+' glass',(x,y,.48*scale),.20*scale,.64*scale,'Glass',16)
    if content:cylinder(name+' liquid',(x,y,.29*scale),.17*scale,.22*scale,'Water',16)
    cylinder(name+' cork',(x,y,.83*scale),.23*scale,.15*scale,'WoodLight',12)
    torus(name+' cream collar',(x,y,.73*scale),.20*scale,.04*scale,'Cream')
    if content:molecule((x,y-.015,.48*scale),.40*scale)

def thermal():
    feet(.72,.66)
    box('Cream warmer base',(0,0,.28),(1.13,.91,.30),'Cream',.13)
    cylinder('Mint heater disc',(0,0,.46),.43,.11,'Mint',16)
    cylinder('Transparent sample vessel',(0,0,.91),.39,.83,'Glass',20)
    cylinder('Visible water sample',(0,0,.66),.35,.27,'Water',16)
    for x in [-.47,.47]:bar('Wood handle upright',(x,.08,.43),(x,.08,1.29),.055,'Wood')
    cylinder('Pottery vessel lid',(0,0,1.35),.48,.15,'Peach',16,r2=.42)
    sphere('Acorn knob',(0,0,1.50),.105,'Wood',scale=(1,1,.9))
    molecule((0,-.10,1.01),.85)
    badge('Temperature readout','WATER  ·  25 C',0,-.49,.31,.77,.18,'Paper',.085)
    cylinder('Functional heater knob',(.37,-.51,.28),.10,.09,'Leaf',12,rot=(math.pi/2,0,0))
    return 'Cozy ceramic sample warmer, open transparent vessel and wood handles, retaining explicit water readout.'

def lensdock():
    box('Wood pebble dock',(0,0,.17),(.92,.76,.32),'WoodLight',.16)
    box('Mint dock saddle',(0,.10,.40),(.65,.32,.28),'Mint',.09)
    box('Open lens slot',(0,.03,.48),(.28,.16,.14),'Ink',.04)
    badge('Dock label','WHY LENS',0,-.39,.19,.67,.18,'Paper',.09)
    return 'Carved wooden pebble dock with an open mint rest and clear return label.'

def whylens():
    torus('Thick mint inspection rim',(0,0,.90),.40,.095,'Mint',(math.pi/2,0,0),majorseg=20)
    torus('Cream aperture lip',(0,-.055,.90),.33,.035,'Cream',(math.pi/2,0,0),majorseg=20)
    box('Carved handle',(0,0,.29),(.18,.20,.62),'WoodLight',.08,rot=(0,math.radians(-7),0))
    cylinder('Berry hanging pin',(.035,-.115,.12),.045,.025,'Berry',12,rot=(math.pi/2,0,0))
    return 'Oversized rounded inspection magnifier, clear aperture, carved handle and berry hanging pin.'

def comparison():
    feet(.77,.42)
    box('Comparison tray',(0,0,.27),(1.21,.73,.24),'Mint',.10)
    for x in [-.32,.32]:
        cylinder('Cream vial socket',(x,0,.43),.25,.10,'Cream',12)
        vial_body('Comparison vial',x,.04,.85,False)
    badge('Paired label','A     COMPARE     B',0,-.39,.28,1.02,.18,'Paper',.085)
    return 'Two empty corked specimen vials seated in a rounded mint comparison tray, ready for app-owned comparison content.'

def vial():
    vial_body('Reference specimen',0,0,1.25)
    badge('Vial label','REFERENCE',0,-.28,.55,.49,.20,'Paper',.075)
    return 'Wide low-poly glass specimen vial with cork, paper label and visible sample.'

def reaction():
    feet(1.04,.48)
    box('Wood reaction board',(0,.10,.70),(1.62,.24,1.12),'WoodLight',.12)
    box('Cream reaction paper',(0,-.045,.72),(1.43,.035,.91),'Paper',.07)
    text('Reaction header','REACTION STATION',(0,-.08,1.08),.105,font=FONT)
    text('Balanced equation','2 H2 + O2',(0,-.09,.85),.15)
    text('Reaction arrow','→  2 H2O',(0,-.09,.64),.14)
    text('Atom and charge ledger','H 4 → 4   O 2 → 2   charge 0 → 0',(0,-.10,.48),.062)
    badge('Load reactants','Load reactants',-.35,-.11,.30,.64,.17,'Mint',.065)
    badge('React action','React',.36,-.11,.30,.60,.17,'Leaf',.065)
    box('Front experiment tray',(0,-.32,.14),(1.65,.74,.20),'Peach',.10)
    return 'Rounded recipe-board reaction station with explicit balanced water example and apricot work tray.'

def cabinet():
    feet(1.0,.57)
    box('Wood cabinet back',(0,.22,.84),(1.40,.22,1.48),'Wood',.10)
    for x in [-.65,.65]:box('Rounded cabinet side',(x,0,.85),(.16,.66,1.53),'Mint',.07)
    for z in [.20,.63,1.06,1.56]:box('Cream specimen shelf',(0,-.04,z),(1.43,.75,.12),'Cream',.05)
    for row in range(3):
        for col in range(2):
            x=(col-.5)*.63;z=.41+row*.43
            box('Empty discovery card',(x,-.32,z),(.52,.06,.28),'Paper',.04)
            text('Empty card label','YOUR DISCOVERY',(x,-.37,z+.015),.048)
            text('Empty card caption','Empty slot',(x,-.37,z-.075),.047,'Wood')
    text('Cabinet heading','DISCOVERIES',(0,-.45,1.58),.10,font=FONT)
    return 'Six-slot toy cabinet in the actual two-column three-row organization, with empty cream discovery cards.'

def recovery():
    box('Return basket base',(0,0,.16),(1.22,.86,.23),'WoodLight',.12)
    for x in [-.55,.55]:box('Basket thick side',(x,0,.34),(.15,.86,.30),'Peach',.06)
    for y in [-.36,.36]:box('Basket lip',(0,y,.34),(1.12,.15,.30),'Peach',.06)
    box('Basket cream lining',(0,0,.28),(.96,.58,.035),'Cream',.04)
    badge('Recovery tag','RECOVERY TRAY',0,-.46,.30,.90,.19,'Paper',.085)
    return 'Soft apricot return basket with wood base, cream lining and honest recovery label.'

def dial():
    cylinder('Round dial casing',(0,0,.17),.48,.34,'Cream',16)
    cylinder('Leaf-green dial',(0,0,.40),.35,.22,'Leaf',12)
    box('Cream pointer',(0,-.16,.53),(.06,.23,.045),'Butter',.02)
    for i in range(9):
        a=math.radians(30+i*33);x=.42*math.cos(a);y=.42*math.sin(a)
        sphere('Temperature tick',(x,y,.35),.028,'Wood')
    return 'Chunky rotary temperature control with a clear pointer and raised tactile ticks.'

def grip():
    for x in [-.43,.43]:box('Grip mount',(x,0,.18),(.18,.23,.32),'Leaf',.06)
    bar('Chunky wood grip',(-.43,0,.34),(.43,0,.34),.12,'WoodLight')
    for x in [-.22,0,.22]:torus('Carved finger band',(x,0,.34),.123,.012,'Wood',rot=(0,math.pi/2,0),majorseg=12)
    return 'Thick wood carrying handle with tactile carved grip bands and green mounts.'

def workbench():
    for x in [-.85,.85]:
        for y in [-.48,.48]:box('Squat table leg',(x,y,.42),(.24,.26,.84),'Leaf',.08)
    box('Thick honey tabletop',(0,0,.91),(2.10,1.38,.26),'WoodLight',.16)
    for y in [-.25,.25]:curve('Quiet wood seam',[(-.91,y,1.044),(.91,y,1.044)],.008,'Wood')
    box('Front apron',(0,-.55,.69),(1.62,.15,.24),'Peach',.07)
    return 'Sturdy village workbench with squat green legs, thick honey wood top and apricot apron.'

BUILDERS={'Guide':guide,'PeriodicTable':periodic,'Cradle':cradle,'MatterMaker':maker,'ThermalChamber':thermal,'LensDock':lensdock,'WhyLens':whylens,'ComparisonStand':comparison,'ReferenceVial':vial,'ReactionStation':reaction,'DiscoveryCabinet':cabinet,'RecoveryTray':recovery,'TemperatureDial':dial,'Grip':grip,'Workbench':workbench}

def home_icon():
    box('Little cream house',(0,0,.30),(.65,.48,.58),'Cream',.05);roof('Berry roof',(0,0,.57),.85,.63,.31)
    hinge=empty('Door hinge',(-.10,-.25,.08));box('Wooden door',(.10,-.018,.16),(.21,.055,.33),'Wood',.025,parent=hinge)
    sphere('Door knob',(.17,-.055,.16),.025,'Butter',parent=hinge)
    for x in [-.22,.22]:box('Mint window',(x,-.26,.40),(.12,.025,.14),'Mint',.02)
    hinge.rotation_euler.z=0;hinge.keyframe_insert('rotation_euler',frame=1)
    hinge.rotation_euler.z=-1.25;hinge.keyframe_insert('rotation_euler',frame=40)
    hinge.rotation_euler.z=0;hinge.keyframe_insert('rotation_euler',frame=80)

def trash_icon():
    cylinder('Peach toy bin',(0,0,.32),.29,.61,'Peach',12,r2=.34)
    cylinder('Dark open bin mouth',(0,0,.63),.29,.025,'Ink',12)
    for i in range(8):
        a=i*math.tau/8;bar('Vertical bin rib',(.28*math.cos(a),.28*math.sin(a),.1),(.32*math.cos(a),.32*math.sin(a),.58),.012,'Cream')
    lid=empty('Lid hinge',(0,.30,.65));cylinder('Cream lid',(0,-.30,0),.36,.075,'Cream',12,parent=lid)
    torus('Wood lid handle',(0,-.30,.10),.08,.025,'Wood',rot=(math.pi/2,0,0),parent=lid,majorseg=12)
    lid.rotation_euler.x=0;lid.keyframe_insert('rotation_euler',frame=1)
    lid.rotation_euler.x=-1.25;lid.keyframe_insert('rotation_euler',frame=40)
    lid.rotation_euler.x=0;lid.keyframe_insert('rotation_euler',frame=80)

def arrow_icon(direction=1,reset=False):
    pts=[]
    for i in range(25):
        a=math.radians(30+i*(-290 if reset else 220)/24);pts.append((.29*math.cos(a)*direction,0,.35+.29*math.sin(a)))
    curve('Single sculpted arrow ribbon',pts,.075,'Leaf' if reset else 'Berry')
    p=Vector(pts[-1]);t=(Vector(pts[-1])-Vector(pts[-2])).normalized();side=Vector((-t.z,0,t.x))
    verts=[tuple(p+t*.16),tuple(p-t*.10+side*.15),tuple(p-t*.10-side*.15)]
    o=mesh('One arrow tip',verts,[(0,1,2)],'Leaf' if reset else 'Berry');sol=o.modifiers.new('Thick arrow tip','SOLIDIFY');sol.thickness=.12

def generic_icon(name):
    if name=='Home':home_icon()
    elif name=='Trash':trash_icon()
    elif name in ['Undo','Redo','Reset']:arrow_icon(-1 if name=='Undo' else 1,name=='Reset')
    elif name=='Toolkit':
        box('Peach lunchbox',(0,0,.29),(.70,.42,.52),'Peach',.10);curve('Wood carrying handle',[(-.18,0,.56),(-.18,0,.72),(.18,0,.72),(.18,0,.56)],.045,'Wood');box('Cream latch',(0,-.24,.37),(.13,.06,.16),'Cream',.03)
    elif name=='Hint':
        sphere('Warm idea bulb',(0,0,.45),.24,'Butter');cylinder('Cream bulb base',(0,0,.15),.12,.22,'Cream',10)
    elif name=='Hints':
        box('Pocket hint book',(0,0,.34),(.56,.25,.62),'Mint',.06)
        box('Open hint pages',(.03,-.15,.35),(.45,.06,.49),'Cream',.025)
        star('Helpful bookmark star',(0,-.20,.43),.15,'Butter')
        for z in [.21,.28]:bar('Printed hint',(-.12,-.20,z),(.12,-.20,z),.009,'Wood')
    elif name=='WaterTour':
        sphere('Soft water droplet',(0,0,.30),.25,'Sky',scale=(1,.8,1.2))
        cylinder('Tapered water tip',(0,0,.60),.18,.34,'Sky',12,r2=0)
        torus('Mint ripple',(0,0,.06),.34,.03,'Mint',majorseg=24)
        arc('Droplet glint',(0,-.20,.30),.16,75,145,'Cream',.02)
    elif name=='Experiments':
        cylinder('Little flask body',(0,0,.27),.25,.36,'Sky',12,r2=.18);cylinder('Flask neck',(0,0,.55),.10,.22,'Cream',10);torus('Flask lip',(0,0,.67),.105,.025,'Leaf',majorseg=12)
    elif name in ['Workbench','ConfirmBench','MoveBench']:
        box('Table top',(0,0,.48),(.73,.48,.15),'WoodLight',.06)
        for x in [-.25,.25]:box('Green legs',(x,0,.22),(.12,.31,.44),'Leaf',.04)
        if name=='ConfirmBench':curve('Cream check',[(-.14,-.26,.5),(-.03,-.26,.40),(.19,-.26,.64)],.035,'Cream')
        if name=='MoveBench':arc('Move arc',(0,-.28,.63),.20,0,180,'Berry',.03)
    elif name=='Compare':
        for x in [-.23,.23]:
            cylinder('Paired comparison vial',(x,0,.30),.15,.49,'Sky' if x<0 else 'Mint',12)
            cylinder('Comparison cork',(x,0,.57),.17,.11,'WoodLight',12)
            box('Comparison paper band',(x,-.15,.28),(.20,.025,.15),'Cream',.02)
    elif name in ['Electrons','Undock']:
        molecule((0,0,.40),.9)
        if name=='Electrons':torus('Electron orbital',(0,0,.40),.39,.018,'Leaf',(math.pi/2,0,0),majorseg=32);sphere('Electron',(0,.0,.79),.06,'Butter')
        if name=='Undock':
            box('Cradle pedestal',(0,0,.04),(.61,.36,.08),'WoodLight',.03)
            bar('Lift arrow stem',(.36,0,.16),(.36,0,.65),.025,'Leaf')
            mesh('Lift arrow point',[(.25,-.01,.57),(.47,-.01,.57),(.36,-.01,.75)],[(0,1,2)],'Leaf')
    elif name=='SaveDiscovery':
        box('Saved field notebook',(0,0,.35),(.54,.23,.66),'Leaf',.06);box('Paper pages',(.03,-.14,.35),(.40,.04,.51),'Cream',.03);star('Discovery seal',(0,-.18,.39),.14,'Butter')
    elif name=='EndExperiment':
        bar('Flag staff',(-.20,0,.06),(-.20,0,.77),.035,'Wood');box('Berry stop flag',(.03,0,.60),(.42,.05,.29),'Berry',.03)
    elif name=='SkipTour':
        for x in [-.2,.1]:mesh('Forward sail',[(x,-.03,.10),(x+.28,-.03,.36),(x,-.03,.63)],[(0,1,2)],'Peach')
    elif name=='SwapHands':
        for side in [-1,1]:box('Little mitten',(side*.19,0,.35),(.25,.18,.38),'Cream',.08);sphere('Mitten thumb',(side*.33,-.02,.37),.10,'Cream')

def source_asset(name,builder,icons=False):
    global ROOT
    ROOT=None;root=empty(('Icon · ' if icons else 'Tool · ')+name);ROOT=root
    desc=builder() or ('Original toy miniature for '+name)
    ROOT=None
    if icons:ICONS[name]=root
    else:MODELS[name]=root
    return desc

def descendants(root):
    result=[root]
    for ch in root.children:result+=descendants(ch)
    return result

def duplicate(source,loc=(0,0,0),scale=1,rot=0,name=None):
    mapping={}
    for original in descendants(source):
        o=original.copy()
        if original.data:o.data=original.data
        o.animation_data_clear();COL.objects.link(o);mapping[original]=o
    for original,o in mapping.items():o.parent=mapping.get(original.parent);o.matrix_local=original.matrix_local.copy()
    root=mapping[source];root.location=loc;root.scale=(scale,)*3;root.rotation_euler.z=rot
    if name:root.name=name
    return root

def bubble(name,icon,loc,r=.50,state='idle',rot=0):
    global ROOT
    previous=ROOT;group=empty(name,loc);ROOT=group
    r*=1.10 if state=='ready' else (1.08 if state=='hover' else 1)
    tint='Red' if state=='ready' else ('Hover' if state=='hover' else 'Sky')
    film='FilmReady' if state=='ready' else ('FilmHover' if state=='hover' else 'Film')
    sphere('Transparent soap film',(0,0,0),r,film,segments=48,rings=24)
    torus('Pastel soap rim',(0,0,0),r,.012,tint,(math.pi/2,0,0),majorseg=64)
    arc('Crisp white upper glint',(0,-r*.31,0),r*.94,80,145,'White',.024)
    arc('Pearl lower glint',(0,-r*.29,0),r*.95,270,308,'Cream',.014)
    arc('Pink film streak',(0,-r*.23,0),r*.97,325,357,'Berry',.012)
    clone=duplicate(ICONS[icon],(0,0,-r*.59),r*.98,rot)
    clone.parent=group
    if state=='ready':
        for ob in descendants(clone):
            if ob.name.startswith('Lid hinge'):ob.rotation_euler.x=-1.25
    if state=='hover' and icon=='Home':
        for ob in descendants(clone):
            if ob.name.startswith('Door hinge'):ob.rotation_euler.z=-1.15
    ROOT=previous;return group

def panel(name,loc,w,h,mat='Paper',edge='WoodLight',depth=.12):
    x,y,z=loc
    def rounded(n,xx,yy,zz,ww,hh,mm):
        r=min(.22,ww*.14,hh*.40);outline=[]
        for cx,cz,start in [(ww/2-r,hh/2-r,0),(-ww/2+r,hh/2-r,90),(-ww/2+r,-hh/2+r,180),(ww/2-r,-hh/2+r,270)]:
            for i in range(7):
                a=math.radians(start+i*15);outline.append((xx+cx+r*math.cos(a),zz+cz+r*math.sin(a)))
        count=len(outline);verts=[(px,yy+side*depth/2,pz) for side in [-1,1] for px,pz in outline]
        faces=[tuple(range(count)),tuple(reversed(range(count,2*count)))]
        faces += [(i,i+count,(i+1)%count+count,(i+1)%count) for i in range(count)]
        return mesh(n,verts,faces,mm)
    rounded(name+' shadow edge',x+.025,y+.055,z-.035,w+.13,h+.13,edge)
    rounded(name+' cream sticker border',x,y+.01,z,w+.08,h+.08,'Cream')
    return rounded(name,x,y-.025,z,w,h,mat)

def wordmark(loc,scale=1,body='Dr. Mole'):
    x,y,z=loc
    back=text('Cream sticker outline',body,(x,y+.02,z),.56*scale,'Cream',font=FONT,extrude=.025)
    back.data.offset=.035*scale;back.data.bevel_depth=.009*scale
    text('Leaf puffy wordmark',body,(x,y-.035,z),.56*scale,'Leaf',font=FONT,extrude=.025)
    star('Wordmark gold star',(x+1.35*scale,y-.05,z+.17*scale),.12*scale)

def ui_button(name,label,loc,w=2.1,selected=False):
    x,y,z=loc;panel(name,loc,w,.42,'Leaf' if selected else 'Cream','Mint' if selected else 'WoodLight',.08)
    text(name+' label',label,(x,y-.085,z),.16,'Paper' if selected else 'Ink',font=FONT)

def home_panel(loc,scale=1):
    global ROOT
    previous=ROOT;group=empty('HOME · welcoming paper card',loc);group.scale=(scale,)*3;ROOT=group
    panel('Home card',(0,0,0),3.3,3.6,'Paper','Mint')
    wordmark((0,-.12,1.20),.61,"Dr. Mole's Lab")
    text('Home subtitle','Build molecules with your hands\nand see what they do.',(0,-.15,.73),.12)
    ui_button('New lab','New Lab',(0,-.13,.20),2.55,True)
    ui_button('Load lab','Load Lab',(0,-.13,-.38),2.55)
    ui_button('Settings','Settings',(0,-.13,-.96),2.55)
    text('Home footer','YOUR OWN POCKET LAB',(0,-.15,-1.46),.095,'Leaf',font=FONT)
    star('Home corner star',(-1.37,-.15,.65),.08);star('Home tiny star',(1.32,-.15,-1.33),.07)
    ROOT=previous;return group

def toolkit_panel(loc,scale=1):
    global ROOT
    previous=ROOT;group=empty('TOOLKIT · paper card collection',loc);group.scale=(scale,)*3;ROOT=group
    panel('Toolkit panel',(0,0,0),4.8,3.65,'Paper','WoodLight')
    text('Toolkit heading','Toolkit',(0,-.13,1.46),.30,'Leaf',font=FONT)
    text('Toolkit close','Close',(1.95,-.13,1.46),.12,'Ink')
    text('Toolkit subheading','A place for every curious idea.',(0,-.13,1.05),.11)
    names=['Guide','PeriodicTable','Cradle','MatterMaker','ThermalChamber','WhyLens','ComparisonStand','ReactionStation','DiscoveryCabinet','RecoveryTray']
    labels=['Guide','Periodic table','Construction cradle','Matter Maker','Thermal chamber','Why Lens','Comparison stand','Reaction station','Discovery Cabinet','Recovery tray']
    for i,key in enumerate(names):
        x=(i%5-2)*.90;z=.35-(i//5)*1.16
        panel('Toolkit card '+key,(x,-.10,z),.80,.99,'Cream','Mint',.04)
        clone=duplicate(MODELS[key],(x,-.26,z-.14),.32,math.radians(-12));clone.parent=group
        text('Toolkit name '+key,labels[i],(x,-.36,z-.35),.065,font=FONT)
        box('Take control '+key,(x,-.37,z-.50),(.61,.025,.16),'Leaf',.04)
        text('Take text '+key,'Bring here' if key=='ThermalChamber' else 'Take out',(x,-.39,z-.50),.065,'Paper')
        if key=='ThermalChamber':text('Put away text','Put away',(x,-.39,z-.65),.065,'Berry',font=FONT)
    ROOT=previous;return group

def setup_scene(name,res=(2400,1600),camera=(7,-12,8),target=(0,0,1.5),ortho=11,bg='Ground'):
    global COL,ROOT
    scene=bpy.data.scenes.new(name);bpy.context.window.scene=scene;COL=bpy.data.collections.new(name+' · editable composition');scene.collection.children.link(COL);ROOT=None
    scene.render.engine='CYCLES';scene.cycles.samples=40;scene.cycles.use_denoising=True;scene.cycles.max_bounces=6
    scene.render.threads_mode='FIXED';scene.render.threads=4;scene.render.resolution_x=res[0];scene.render.resolution_y=res[1];scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG';scene.render.film_transparent=False
    scene.world=bpy.data.worlds.new(name+' ambient');scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.80,.86,.76,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.22
    scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast';scene.view_settings.exposure=-.45
    d=bpy.data.cameras.new(name+' camera');cam=bpy.data.objects.new(name+' camera',d);COL.objects.link(cam);cam.location=camera;cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();d.type='ORTHO';d.ortho_scale=ortho;d.lens=50;scene.camera=cam
    for lname,loc,power,size,col in [('Soft window',(-5,-8,11),1100,7,(1,.89,.73)),('Sky fill',(7,-7,10),650,6,(.75,.86,1)),('Warm rim',(0,7,10),950,5,(1,.84,.64))]:
        ld=bpy.data.lights.new(lname,'AREA');lo=bpy.data.objects.new(lname,ld);COL.objects.link(lo);lo.location=loc;lo.rotation_euler=(Vector(target)-lo.location).to_track_quat('-Z','Y').to_euler();ld.energy=power;ld.shape='DISK';ld.size=size;ld.color=col
        lo.visible_camera=False
    return scene

def floor(size=200,z=-.05):box('Warm seamless studio floor',(0,0,z-.05),(size,size,.10),'Ground',0)

def hero_scene():
    global ROOT
    scene=setup_scene('01 · Village Lab Hero',(2600,1800),(8,-13,9),(0,0,2.45),14.4);floor()
    cylinder('Cream island rug',(0,0,.015),4.3,.04,'Cream',64)
    bench=duplicate(MODELS['Workbench'],(0,0,.04),2.3)
    top=2.45
    for name,loc,s,rot in [('ThermalChamber',(-.2,0,top),.95,-.1),('MatterMaker',(1.30,-.2,top),.85,-.2),('ComparisonStand',(-1.45,.10,top),.75,0),('Cradle',(.55,-.65,top),.70,0)]:duplicate(MODELS[name],loc,s,rot)
    duplicate(MODELS['DiscoveryCabinet'],(2.6,1.9,.05),1.5,-.25)
    duplicate(MODELS['PeriodicTable'],(-2.4,1.25,.1),1.20,.13)
    duplicate(MODELS['Guide'],(-2.65,-.3,.15),.90,.20)
    duplicate(MODELS['RecoveryTray'],(2.65,-1.1,.06),.95,-.25)
    mascot=empty('Original Dr Mole welcome sculpture',(-3.0,-1.55,.10));mascot.scale=(.9,)*3;ROOT=mascot
    sphere('Mole bean coat',(0,0,.42),.39,'Leaf',scale=(.95,.75,1.10))
    sphere('Mole round head',(0,-.02,.85),.32,'Wood',scale=(1,.83,.90))
    sphere('Cream mole muzzle',(0,-.25,.79),.20,'Cream',scale=(1,.67,.68))
    sphere('Apricot nose',(0,-.385,.83),.075,'Peach',scale=(1.1,.7,.8))
    for side in [-1,1]:
        sphere('Friendly eye',(side*.13,-.272,.95),.030,'Ink')
        sphere('Tiny mitten',(side*.34,-.08,.43),.12,'Wood')
        sphere('Sturdy mole foot',(side*.19,-.13,.10),.14,'Peach',scale=(1,1.35,.65))
    box('Cream coat bib',(0,-.29,.47),(.31,.03,.29),'Cream',.07)
    star('Coat curiosity star',(0,-.32,.49),.07,'Butter');ROOT=None
    home_panel((-3.25,.55,3.75),.67)
    toolkit_panel((3.5,1.2,4.3),.65)
    bubble('Palm Home hover','Home',(-1.8,-2.0,2.05),.48,'hover',-.1)
    bubble('Palm toolkit','Toolkit',(-.72,-2.2,2.50),.43)
    bubble('Palm undo','Undo',(.38,-2.2,2.12),.40)
    bubble('Trash affordance','Trash',(2.20,-2.05,1.8),.46,'ready')
    # A simple original mitten-shaped palm anchors the radial concept without copying any character.
    sphere('Simplified palm',(-.70,-2.15,.98),.54,'Peach',scale=(1,.56,.70))
    for i in range(4):sphere('Rounded finger',(-1.05+i*.23,-2.10,1.39),.15,'Peach',scale=(.85,.65,1.9))
    sphere('Thumb',(-1.23,-2.23,1.05),.21,'Peach',scale=(1.2,.6,1.2))
    # Physical paper sign, intentionally independent of floating app cards.
    panel('Study name plaque',(0,1.9,5.50),5.3,.82,'Paper','Mint')
    wordmark((-.15,1.78,5.56),.75,'The village lab')
    text('Study subtitle','OPTION 03  /  WARM TOY WORLDS',(0,1.76,5.25),.12,'Leaf',font=FONT)
    text('Hero offline note','VISUAL STYLE STUDY · NOT A LIVE APP CAPTURE',(0,-4.05,.055),.16,'Ink',rot=(0,0,0))
    return scene

def catalog_scene():
    scene=setup_scene('02 · Complete Tool And Icon Catalog',(3000,2500),(0,-15,20),(0,-.65,.3),17.0);floor()
    names=list(BUILDERS)
    for i,name in enumerate(names):
        x=(i%5-2)*3.05;y=4.5-(i//5)*3.15
        box('Catalog tile '+name,(x,y,.06),(2.78,2.86,.12),'Paper',.12)
        scale=.98 if name!='Workbench' else .78
        duplicate(MODELS[name],(x,y+.18,.14),scale,math.radians(-10))
        text('Catalog number '+name,f'{i+1:02}',(x-1.10,y-1.0,.15),.13,'Leaf',align='LEFT',rot=(0,0,0),font=FONT)
        pretty=''.join(' '+c if c.isupper() and j>0 else c for j,c in enumerate(name))
        text('Catalog label '+name,pretty,(x,y-1.12,.15),.17,'Ink',rot=(0,0,0),font=FONT)
    # Twenty individually authored menu sculptures, with complete functional names.
    for i,name in enumerate(ICONS):
        x=(i%10-4.5)*1.48;y=-6.0-(i//10)*1.75
        cylinder('Icon cream coaster',(x,y,.06),.67,.10,'Cream',32)
        duplicate(ICONS[name],(x,y,.13),.91,math.radians(-10))
        label={'ConfirmBench':'Place bench','EndExperiment':'End experiment','SaveDiscovery':'Save discovery','WaterTour':'Water tour','SkipTour':'Skip tour','SwapHands':'Swap hands','MoveBench':'Move bench'}.get(name,name)
        text('Icon catalog '+name,label,(x,y-.72,.14),.115,'Ink',rot=(0,0,0),font=FONT)
    text('Catalog headline','A whole little laboratory',(0,7.1,.1),.52,'Leaf',rot=(0,0,0),font=FONT)
    text('Catalog subtitle','15 ORIGINAL TOOLS  +  20 BUBBLE MINIATURES  /  OPTION 03',(0,6.55,.1),.19,'Ink',rot=(0,0,0))
    return scene

def ui_scene():
    scene=setup_scene('03 · Menus And Interaction Study',(3000,2300),(0,-25,6.3),(0,0,3.7),15.9);floor(z=-1.7)
    panel('Presentation backdrop',(0,.7,3.8),15.2,10.6,'Cream','WoodLight',.16)
    wordmark((-4.35,.43,8.37),1.03)
    text('UI board title','A softer place to explore.',(.4,.42,8.40),.40,'Ink',align='LEFT',font=FONT)
    text('UI board subtitle','OPTION 03   ·   PAPER CARDS / SOAP BUBBLES / TOY MINIATURES',(.4,.42,7.91),.15,'Leaf',align='LEFT')
    home_panel((-4.85,.20,5.4),1.03)
    toolkit_panel((.32,.20,5.4),1.03)
    # Palm menu occupies its own generous column.
    panel('Palm paper section',(5.15,.20,5.4),3.65,3.72,'Paper','Mint')
    text('Palm heading','At your fingertips',(5.15,.03,6.95),.23,'Leaf',font=FONT)
    cx,cz=5.15,5.25
    for i,name in enumerate(['Home','Toolkit','Workbench','Undo','Redo','Hints']):
        a=math.radians(90-i*60);bubble('Palm '+name,name,(cx+1.08*math.cos(a),-.02,cz+1.08*math.sin(a)),.37,'hover' if i==0 else 'idle')
    sphere('Palm center',(cx,-.02,4.75),.28,'Peach',scale=(1,.4,.8))
    for i in range(4):sphere('Palm finger',(cx-.19+i*.125,-.01,5.04),.08,'Peach',scale=(.8,.6,2.2))
    bubble('Previous page control','Undo',(cx-.42,-.08,5.40),.25)
    bubble('Next page control','Redo',(cx+.42,-.08,5.40),.25)
    text('Palm previous','Previous',(cx-.42,-.20,5.04),.085,'Leaf',font=FONT)
    text('Palm next','Next',(cx+.42,-.20,5.04),.085,'Leaf',font=FONT)
    text('Palm caption','A circle above your palm.  2 / 3',(5.15,.02,3.68),.12)
    # Hover and disposal storyboard, true 3D bubbles with open lid/door poses.
    text('Interaction heading','Little gestures. Clear responses.',(-6.80,.22,2.95),.32,'Leaf',align='LEFT',font=FONT)
    cells=[(-5.65,'Home','idle','01  REST','A calm, floating miniature.'),(-2.85,'Home','hover','02  HOVER','A teal glow. The door opens.'),(0,'Trash','ready','03  READY','Red tint. Lid opens on approach.'),(2.85,'Trash','ready','04  RELEASE','The item shrinks into the bin.'),(5.65,'Trash','idle','05  POP','Lid closes. A soft bubble pop.')]
    for x,icon,state,title,caption in cells:
        panel(title+' card',(x,.18,1.1),2.56,2.88,'Paper','Mint',.08)
        text(title,title,(x,.03,2.25),.17,'Leaf',font=FONT)
        if title.startswith('05'):
            duplicate(ICONS['Trash'],(x,-.16,.74),.8)
            for i in range(10):
                a=i*math.tau/10;sphere('Pop droplet',(x+.58*math.cos(a),-.15,1.35+.58*math.sin(a)),.055,'Sky' if i%2 else 'Cream')
        else:bubble('State '+title,icon,(x,-.10,1.34),.64,state)
        if title.startswith('04'):
            molecule((x+.22,-.30,1.95),.35)
            curve('Swoosh path',[(x+.52,-.20,2.08),(x+.30,-.20,1.92),(x+.04,-.20,1.61)],.018,'Mint')
        text(title+' caption',caption,(x,.01,.27),.098)
    panel('Hover tooltip',(-2.85,-.22,2.00),1.38,.29,'Ink','Mint',.04)
    text('Tooltip text','Main menu  ·  after 2 seconds',(-2.85,-.29,2.00),.077,'Paper')
    text('Interaction footnote','Retreat before release: cancel.  |  Tools return to the Toolkit.  |  Molecule deletion can be undone.',(0,.1,-.70),.14,'Ink')
    text('Offline study caption','VISUAL STYLE STUDY · NOT A LIVE APP CAPTURE',(0,.1,-1.12),.12,'Leaf',font=FONT)
    return scene

def details_scene():
    scene=setup_scene('04 · Settings Access And Experiments',(2800,1900),(0,-25,5.0),(0,0,3.7),15.8);floor(z=-1.6)
    panel('Settings study backdrop',(0,.7,3.6),15.2,9.0,'Cream','WoodLight')
    wordmark((-4.55,.43,7.31),.88)
    text('Details title','Comfort, choice, curiosity.',(-1.35,.42,7.35),.35,'Ink',align='LEFT',font=FONT)
    text('Details subtitle','OPTION 03 · SECONDARY SCREENS · ILLUSTRATIVE VALUES',(-1.35,.42,6.91),.14,'Leaf',align='LEFT')
    for x,title in [(-4.85,'Settings'),(0,'Access and comfort'),(4.85,'Experiments')]:
        panel(title+' paper',(x,.20,3.70),4.50,5.55,'Paper','Mint')
        text(title+' heading',title,(x,.04,6.03),.28,'Leaf',font=FONT)
    settings=[('Workbench','Off'),('Menu hand','Left palm'),('Water tour','Off'),('Name labels','On'),('Electrons','Off'),('Sound','−   100%   +')]
    for i,(label,value) in enumerate(settings):
        z=5.34-i*.55
        text('Setting '+label,label,(-6.77,-.02,z),.17,'Ink',align='LEFT')
        panel('Setting value '+label,(-3.66,.0,z),1.55,.37,'Cream','WoodLight',.045)
        text('Setting text '+label,value,(-3.66,-.08,z),.13,'Leaf',font=FONT)
    ui_button('Settings Back','Back',(-5.85,.0,1.40),1.70)
    ui_button('Settings Access','Access',(-3.84,.0,1.40),1.70,True)
    access=[('Text size','Normal'),('Reduced motion','Off'),('Posture','Standing'),('Reach','Normal'),('Hints','On')]
    for i,(label,value) in enumerate(access):
        z=5.34-i*.58
        text('Access '+label,label,(-1.92,-.02,z),.17,'Ink',align='LEFT')
        panel('Access value '+label,(1.19,.0,z),1.55,.37,'Cream','WoodLight',.045)
        text('Access text '+label,value,(1.19,-.08,z),.13,'Leaf',font=FONT)
    text('Comfort caption','Make the lab feel right for you.',(0,.0,2.03),.13)
    ui_button('Access Back','Back',(0,.0,1.40),2.6)
    experiments=[('Water up close','Explore a familiar molecule.'),('Same atoms,\ndifferent structure','Compare two ways to connect.'),('From gases to water','Count atoms through a reaction.')]
    for i,(label,caption) in enumerate(experiments):
        z=5.10-i*1.22
        panel('Experiment choice '+str(i),(4.85,.04,z),3.90,1.02,'Cream','WoodLight',.045)
        text('Experiment title '+str(i),label,(3.17,-.07,z+.14),.16,'Ink',align='LEFT',font=FONT)
        text('Experiment caption '+str(i),caption,(3.17,-.07,z-.25),.10,'Ink',align='LEFT')
        box('Experiment start',(6.20,-.10,z-.17),(.72,.045,.26),'Leaf',.06)
        text('Experiment start text','Start',(6.20,-.14,z-.17),.12,'Paper',font=FONT)
    ui_button('Experiments Close','Close',(4.85,.0,1.40),2.6)
    text('Details footer','One sound control. Readable text. Reduced motion. Familiar actions.',(0,.08,.43),.19,'Ink')
    text('Details offline note','VISUAL STYLE STUDY · NOT A LIVE APP CAPTURE · NO PREFERENCES OR PROGRESS CHANGED',(0,.08,-.15),.12,'Leaf',font=FONT)
    return scene

def verify_saved_study():
    library=bpy.data.scenes['00 · Editable Original Model Library']
    tools={o.name[len('Tool · '):]:o for o in library.objects if o.parent is None and o.name.startswith('Tool · ')}
    icons=[o for o in library.objects if o.parent is None and o.name.startswith('Icon · ')]
    assert set(tools)==set(BUILDERS) and len(tools)==15
    assert len(icons)==20
    camera_scenes=[s for s in bpy.data.scenes if s.camera is not None]
    assert len(camera_scenes)==4 and sum(o.type=='CAMERA' for o in bpy.data.objects)==4
    elements=json.loads((OUT.parents[2]/'Assets/DrMole/Content/Resources/DrMoleContent/periodic-table.json').read_text())['elements']
    symbols=[o.data.body for o in descendants(tools['PeriodicTable']) if o.type=='FONT' and o.name.startswith('Element ')]
    assert len(symbols)==118 and set(symbols)=={e['symbol'] for e in elements}
    tiles={o.name[len('Element tile '):]:o for o in descendants(tools['PeriodicTable']) if o.type=='MESH' and o.name.startswith('Element tile ')}
    for element in elements:
        expected=((element['column']-9.5)*.083,-.18,1.13-(element['row']-1)*.082)
        assert all(abs(a-b)<1e-6 for a,b in zip(tiles[element['symbol']].location,expected))
    source=(OUT.parents[2]/'Assets/DrMole/Presentation/PeriodicTable.cs').read_text()
    canonical={name:tuple(float(v.strip().removesuffix('f')) for v in values.split(','))
        for name,values in re.findall(r'case "([^"]+)": return new Color\(([^)]+)\);',source)}
    assert canonical==CATEGORY_COLORS
    categories=[m for m in bpy.data.materials if m.name.startswith('Scientific category · ')]
    assert len(categories)==10
    for category,rgb in CATEGORY_COLORS.items():
        actual=bpy.data.materials['Scientific category · '+category].node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value
        assert all(abs(a-b)<1e-6 for a,b in zip(actual[:3],rgb))
    dimensions={}
    for name,expected in {'hero.png':(2600,1800),'catalog.png':(3000,2500),'ui.png':(3000,2300),'ui-details.png':(2800,1900)}.items():
        data=(OUT/name).read_bytes();assert data[:8]==b'\x89PNG\r\n\x1a\n'
        size=struct.unpack('>II',data[16:24]);assert size==expected;dimensions[name]=size
    report={'status':'passed','blender':bpy.app.version_string,'blend':bpy.data.filepath,
        'tool_masters':len(tools),'icon_masters':len(icons),'presentation_scenes':len(camera_scenes),
        'cameras':4,'total_scenes_including_library':len(bpy.data.scenes),'periodic_symbols':len(symbols),
        'periodic_positions_match_json':True,'category_colors_match_runtime_source':True,
        'unique_scientific_category_materials':len(categories),'exact_category_rgb_values':CATEGORY_COLORS,
        'external_font_files':sorted({font.filepath for font in bpy.data.fonts if font.filepath and font.filepath!='<builtin>'}),
        'packed_font_files':sum(getattr(font,'packed_file',None) is not None for font in bpy.data.fonts),
        'animated_icon_parts':{o.name:list(o.animation_data.action.frame_range) for root in icons for o in descendants(root)
            if o.animation_data and o.animation_data.action},
        'render_dimensions':dimensions,'scope':'Saved Blender geometry and final PNG checks only. No Unity, build or device validation.'}
    (OUT/'validation.json').write_text(json.dumps(report,indent=2)+'\n')
    print('OPTION3_VALIDATION '+json.dumps(report),flush=True)

def main():
    global ROOT,COL,FONT,BODY
    parser=argparse.ArgumentParser();parser.add_argument('--draft',action='store_true');parser.add_argument('--only',nargs='*');parser.add_argument('--verify',action='store_true');args=parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
    if args.verify:
        verify_saved_study();return
    OUT.mkdir(parents=True,exist_ok=True);(OUT/'renders').mkdir(exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True);materials();FONT=bpy.data.fonts.load(FONT_PATH);BODY=bpy.data.fonts.load(BODY_PATH)
    scene=bpy.context.scene;scene.name='00 · Editable Original Model Library'
    COL=bpy.data.collections.new('Original editable tool and icon masters');scene.collection.children.link(COL)
    descriptions={}
    for name,builder in BUILDERS.items():descriptions[name]=source_asset(name,builder)
    names=['Home','Toolkit','ConfirmBench','Experiments','Hint','EndExperiment','Workbench','Electrons','Undo','Redo','Reset','Undock','Compare','SaveDiscovery','SkipTour','WaterTour','Hints','MoveBench','SwapHands','Trash']
    for name in names:source_asset(name,lambda n=name:generic_icon(n),True)
    scene.frame_set(1)
    scenes=[hero_scene(),catalog_scene(),ui_scene(),details_scene()]
    # Source masters are laid out for straightforward editing in their own scene.
    for i,o in enumerate(MODELS.values()):o.location=((i%5)*3,(i//5)*3,0)
    for i,o in enumerate(ICONS.values()):o.location=((i%10)*1.5,-3-(i//10)*2,0)
    manifests={}
    for name,root in MODELS.items():
        obs=descendants(root);polys=sum(len(o.data.polygons) for o in obs if o.type=='MESH')
        tris=sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in obs if o.type=='MESH')
        manifests[name]={'description':descriptions[name],'mesh_parts':sum(o.type=='MESH' for o in obs),'triangles':tris,'polygons':polys}
    manifest={'option':3,'direction':'Original warm toy-village chemistry lab','scope':'Isolated visual study. No app assets or runtime integration. Relative study proportions are not drop-in production geometry.','tools':manifests,'icons':names,'scenes':[s.name for s in scenes],'palette':PALETTE,'scientific_category_colors':CATEGORY_COLORS,'category_color_source':'Assets/DrMole/Presentation/PeriodicTable.cs:CategoryColor','animation':'Home door and trash lid masters have editable pose keys at frames 1, 40, 80. UI storyboards show designed poses, not runtime implementation.','science':'Scientific atom color meanings preserved. All 118 periodic elements read from existing verified JSON and retain ten exact application category RGB values. Water uses bent geometry. No user progress or saved records invented. App data is untouched.','references':'User supplied five Pinterest style references, viewed by parent agent. No third-party models, art, textures or logos included.'}
    (OUT/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
    bpy.context.window.scene=scenes[0]
    for s in bpy.data.scenes:s.frame_set(1)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.region_3d.view_perspective='CAMERA'
                area.spaces.active.shading.color_type='MATERIAL'
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Option3_VillageLab.blend'))
    filenames=['hero','catalog','ui','ui-details']
    for i,s in enumerate(scenes):
        if args.only and str(i+1) not in args.only:continue
        bpy.context.window.scene=s
        if args.draft:s.render.resolution_percentage=40;s.cycles.samples=12
        s.render.filepath=str((OUT/'renders' if args.draft else OUT)/(filenames[i]+('-draft' if args.draft else '')+'.png'))
        bpy.ops.render.render(write_still=True)
    print('OPTION3_COMPLETE '+str(OUT),flush=True)

if __name__=='__main__':main()
