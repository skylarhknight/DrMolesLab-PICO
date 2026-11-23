"""SOFT MATTER / Option 02. Original, isolated, editable Blender design study.

No Unity assets or application files are written. All geometry is authored here;
the periodic table reads the project's verified element layout without changing it.
Run Blender --background --threads 4 --python generate.py -- --preview
or omit --preview for the three final renders. --scene hero|catalog|ui is optional.
Design units, Blender Z-up, front -Y. This is a visual study, not runtime-ready art.
"""
import bpy, math, json, sys, argparse
from mathutils import Vector
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
TAU = math.tau
args = argparse.ArgumentParser()
args.add_argument('--preview', action='store_true')
args.add_argument('--scene', choices=['hero', 'catalog', 'ui', 'ui-details', 'all'], default='all')
ARGS = args.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
for d in list(bpy.data.materials): bpy.data.materials.remove(d)
bpy.context.preferences.filepaths.save_version = 0
FONT = bpy.data.fonts.load('/System/Library/Fonts/Supplemental/Arial.ttf')
BOLD = bpy.data.fonts.load('/System/Library/Fonts/Supplemental/Arial Rounded Bold.ttf')
C = None
M = {}

def material(name, color, rough=.28, trans=0, emit=0, metal=0, subsurface=0):
    m=bpy.data.materials.new('SoftMatter / '+name); m.diffuse_color=(*color,1); m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF'); p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Roughness'].default_value=rough; p.inputs['Metallic'].default_value=metal
    p.inputs['Transmission Weight'].default_value=trans; p.inputs['IOR'].default_value=1.36 if trans else 1.46
    p.inputs['Coat Weight'].default_value=.32 if trans else .13
    p.inputs['Coat Roughness'].default_value=.12
    p.inputs['Subsurface Weight'].default_value=subsurface
    p.inputs['Emission Color'].default_value=(*color,1); p.inputs['Emission Strength'].default_value=emit
    M[name]=m; return m

material('Pearl',(.86,.84,.82),.28,.28,subsurface=.1)
material('Rose',(.80,.18,.36),.20,.48,subsurface=.05)
material('Aqua',(.12,.66,.72),.18,.52,subsurface=.045)
material('Lilac',(.39,.27,.74),.24,.50,subsurface=.055)
material('Lime',(.67,.84,.18),.21,.42,subsurface=.055)
material('Apricot',(1,.48,.18),.24,.32,.1,subsurface=.06)
material('Cobalt',(.065,.12,.50),.19,.35)
material('Ink',(.045,.018,.065),.5)
material('Milk',(.94,.91,.87),.38,subsurface=.04)
material('Teal',(.045,.72,.58),.2,.2,.28)
material('Red',(.95,.10,.16),.2,.35,.18)
material('White',(1,.94,.85),.3,emit=.08)
material('Glass',(.89,.95,1),.14,.94)
material('Film',(.84,.90,1),.05,1)
material('HoverFilm',(.64,.95,.84),.075,.97)
material('ReadyFilm',(.98,.64,.65),.075,.97)
M['Film'].node_tree.nodes.get('Principled BSDF').inputs['IOR'].default_value=1.12
for k in ['HoverFilm','ReadyFilm']:M[k].node_tree.nodes.get('Principled BSDF').inputs['IOR'].default_value=1.13
for k in ['Film','HoverFilm','ReadyFilm']:
    p=M[k].node_tree.nodes.get('Principled BSDF');p.inputs['Coat Weight'].default_value=0;p.inputs['Roughness'].default_value=.095
film=M['Film'].node_tree.nodes.get('Principled BSDF')
if 'Thin Film Thickness' in film.inputs:
    film.inputs['Thin Film Thickness'].default_value=430
    film.inputs['Thin Film IOR'].default_value=1.34
material('Background',(.035,.013,.055),.55)
material('Ivory',(.82,.79,.73),.6)
material('Panel',(.72,.75,.87),.32,.25,subsurface=.07)
material('UIFace',(.85,.85,.84),.8)
material('Oxygen',(1,.025,.08),.35)
material('Hydrogen',(.78,.84,.90),.35)
material('ChemicalBond',(.18,.66,.86),.40)
# Semantic family colors copied from PeriodicTable.CategoryColor; cosmetic gel
# gradients must not replace this established scientific color encoding.
FAMILY_COLORS={'Alkali metal':(.84,.33,.31),'Alkaline earth metal':(.88,.56,.24),'Transition metal':(.76,.62,.22),'Post-transition metal':(.40,.60,.46),'Metalloid':(.27,.60,.60),'Nonmetal':(.29,.52,.84),'Halogen':(.47,.68,.24),'Noble gas':(.57,.42,.80),'Lanthanide':(.80,.40,.62),'Actinide':(.68,.34,.44)}
for family,col in FAMILY_COLORS.items():material('Element family / '+family,col,.50)
for key,low,high in [('Aqua',(.06,.30,.58),(.22,.87,.77)),('Rose',(.58,.065,.23),(.98,.40,.44)),('Lilac',(.16,.13,.51),(.66,.46,.92)),('Lime',(.32,.55,.09),(.89,.96,.29))]:
    nt=M[key].node_tree;tex=nt.nodes.new('ShaderNodeTexCoord');sep=nt.nodes.new('ShaderNodeSeparateXYZ');ramp=nt.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.elements[0].color=(*low,1);ramp.color_ramp.elements[1].color=(*high,1)
    nt.links.new(tex.outputs['Generated'],sep.inputs[0]);nt.links.new(sep.outputs['Z'],ramp.inputs[0]);nt.links.new(ramp.outputs['Color'],nt.nodes.get('Principled BSDF').inputs['Base Color'])
    p=nt.nodes.get('Principled BSDF');p.inputs['Roughness'].default_value=.31;p.inputs['Transmission Weight'].default_value=.64;p.inputs['Emission Strength'].default_value=.035
    nt.links.new(ramp.outputs['Color'],p.inputs['Emission Color'])
for key,col in [('Ink',(.017,.008,.027)),('White',(.95,.92,.86)),('Ivory',(.78,.75,.70)),('Background',(.035,.014,.055)),('UIFace',(.87,.87,.85))]:
    nt=M[key].node_tree;nt.nodes.clear();out=nt.nodes.new('ShaderNodeOutputMaterial');em=nt.nodes.new('ShaderNodeEmission');em.inputs[0].default_value=(*col,1);em.inputs[1].default_value=1;nt.links.new(em.outputs[0],out.inputs['Surface'])
for key in ['Film','HoverFilm','ReadyFilm']:
    nt=M[key].node_tree;p=nt.nodes.get('Principled BSDF');p.inputs['Roughness'].default_value=.16
    p.inputs['Transmission Weight'].default_value=.70
    fr=nt.nodes.new('ShaderNodeFresnel');fr.inputs['IOR'].default_value=1.12
    mul=nt.nodes.new('ShaderNodeMath');mul.operation='MULTIPLY';mul.inputs[1].default_value=.38
    transparent=nt.nodes.new('ShaderNodeBsdfTransparent');mix=nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(fr.outputs[0],mul.inputs[0]);nt.links.new(mul.outputs[0],mix.inputs[0]);nt.links.new(transparent.outputs[0],mix.inputs[1]);nt.links.new(p.outputs[0],mix.inputs[2]);nt.links.new(mix.outputs[0],nt.nodes.get('Material Output').inputs['Surface'])

def attach(o,name,mat):
    o.name=name
    for co in list(o.users_collection): co.objects.unlink(o)
    C.objects.link(o)
    if mat: o.data.materials.append(M[mat])
    return o

def smooth(o):
    if o.type=='MESH':
        for p in o.data.polygons: p.use_smooth=True
    return o

def box(name,loc,size,mat='Pearl',r=.12,rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc); o=attach(bpy.context.object,name,mat); o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if r:
        b=o.modifiers.new('Soft continuous edge','BEVEL'); b.width=min(r,min(size)*.48); b.segments=6
        n=o.modifiers.new('Weighted surface normals','WEIGHTED_NORMAL')
    if rot:o.rotation_euler=rot
    return smooth(o)

def orb(name,loc,scale,mat='Rose'):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40,ring_count=24,location=loc)
    o=attach(bpy.context.object,name,mat); o.scale=scale; return smooth(o)

def mesh(name,verts,faces,mat='Pearl'):
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    o=bpy.data.objects.new(name,me); C.objects.link(o); me.materials.append(M[mat]); return smooth(o)

def loft(name,sections,mat='Pearl',n=64):
    # z, x radius, y radius, x offset, y offset. Gentle swelling, unequal shoulders.
    verts=[]
    for z,rx,ry,ox,oy in sections:
        for i in range(n):
            a=TAU*i/n; verts.append((ox+rx*math.cos(a),oy+ry*math.sin(a),z))
    faces=[tuple(reversed(range(n)))]
    for j in range(len(sections)-1):
        for i in range(n): faces.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
    faces.append(tuple((len(sections)-1)*n+i for i in range(n)))
    return mesh(name,verts,faces,mat)

def tube(name,points,r,mat='Pearl',closed=False):
    cu=bpy.data.curves.new(name,'CURVE'); cu.dimensions='3D'; cu.resolution_u=16
    cu.bevel_depth=r; cu.bevel_resolution=5; cu.resolution_u=18
    sp=cu.splines.new('BEZIER'); sp.bezier_points.add(len(points)-1)
    for b,p in zip(sp.bezier_points,points):b.co=p;b.handle_left_type='AUTO';b.handle_right_type='AUTO'
    sp.use_cyclic_u=closed
    o=bpy.data.objects.new(name,cu); C.objects.link(o); cu.materials.append(M[mat]); return o

def ring(name,loc,r,thick,mat='Pearl',vertical=False,ratio=1):
    pts=[]
    for i in range(12):
        a=TAU*i/12
        pts.append((loc[0]+r*math.cos(a),loc[1] if vertical else loc[1]+r*ratio*math.sin(a),loc[2]+r*ratio*math.sin(a) if vertical else loc[2]))
    return tube(name,pts,thick,mat,True)

def text(body,loc,size=.15,mat='Ink',align='CENTER',bold=False):
    cu=bpy.data.curves.new('Type / '+body[:30],'FONT'); cu.body=body;cu.size=size;cu.align_x=align;cu.align_y='CENTER'
    cu.font=BOLD if bold and body.isascii() else FONT;cu.space_character=1.05;cu.resolution_u=6
    o=bpy.data.objects.new('Type / '+body[:30],cu);C.objects.link(o);o.location=loc;o.rotation_euler=(math.pi/2,0,0);cu.materials.append(M[mat]);return o

def rod(name,a,b,r,mat='Pearl'):
    return tube(name,[a,b],r,mat)

def capsule(name,loc,length,r,mat='Pearl',axis='Z'):
    s=[r,r,r];s['XYZ'.index(axis)]=length/2; return orb(name,loc,s,mat)

def flat_outline(name,pts,depth,mat='Pearl',bevel=.06):
    n=len(pts);vs=[(x,y,z) for y in [-depth/2,depth/2] for x,z in pts]
    fs=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    o=mesh(name,vs,fs,mat)
    b=o.modifiers.new('Poured gel edge','BEVEL');b.width=bevel;b.segments=5
    o.modifiers.new('Soft normals','WEIGHTED_NORMAL');return o

def petal(name,loc,scale,mat,phase=0):
    # Broad organic folded sheet; a gentle central basin, wavy asymmetric lip.
    nr,nt=10,64;vs=[]
    for j in range(nr+1):
        t=j/nr
        for i in range(nt):
            a=TAU*i/nt;rad=t*(1+.09*math.sin(3*a+phase)+.06*math.cos(2*a-.5))
            vs.append((loc[0]+scale[0]*rad*math.cos(a),loc[1]+scale[1]*rad*math.sin(a),loc[2]+scale[2]*(t*t+.15*t*math.sin(2*a+phase))))
    fs=[]
    for j in range(nr):
        for i in range(nt):fs.append((j*nt+i,j*nt+(i+1)%nt,(j+1)*nt+(i+1)%nt,(j+1)*nt+i))
    o=mesh(name,vs,fs,mat);sol=o.modifiers.new('Gel membrane thickness','SOLIDIFY');sol.thickness=.045
    sub=o.modifiers.new('Fluid continuity','SUBSURF');sub.levels=1;return o

def water(loc=(0,0,.7),s=1):
    a=Vector(loc);oxy=orb('Water / oxygen',a,(.23*s,)*3,'Oxygen')
    for sign in [-1,1]:
        b=a+Vector((sign*.36*s,0,-.279*s));rod('Water / single bond',a,b,.057*s,'ChemicalBond');orb('Water / hydrogen',b,(.14*s,)*3,'Hydrogen')

def vial(loc=(0,0,0),s=1,color='Aqua'):
    x,y,z=loc
    loft('Vial / clear body',[(z,.27*s,.27*s,x,y),(z+.05*s,.30*s,.30*s,x,y),(z+.66*s,.28*s,.28*s,x,y),(z+.73*s,.24*s,.24*s,x,y)],'Glass')
    loft('Vial / colored core',[(z+.06*s,.235*s,.235*s,x,y),(z+.29*s,.24*s,.24*s,x,y),(z+.30*s,.23*s,.23*s,x,y)],color)
    ring('Vial / rolled mouth',(x,y,z+.75*s),.265*s,.045*s,'Pearl')
    orb('Vial / gel foot',(x,y,z+.025*s),(.31*s,.31*s,.075*s),color)

def tool(name):
    if name=='Guide':
        box('Guide / opal jacket',(0,.07,.75),(1.65,.23,1.55),'Aqua',.23)
        box('Guide / dark optical screen',(0,-.07,.75),(1.45,.08,1.29),'Ink',.12)
        text('HELLO, EXPLORER',(0,-.13,1.18),.13,'White',bold=True)
        text('A little curiosity.\nA whole world of molecules.',(0,-.13,.86),.09,'White')
        box('Guide / go button',(0,-.14,.44),(1.08,.06,.25),'Lime',.12);text('Begin exploring',(0,-.18,.44),.10,'Ink',bold=True)
        capsule('Guide / apricot bookmark',(.6,-.03,1.5),.46,.11,'Apricot','X')
    elif name=='PeriodicTable':
        box('Table / fluid glass tablet',(0,.07,.83),(2.65,.26,1.64),'Aqua',.24)
        box('Table / milk display',(0,-.09,.83),(2.48,.06,1.46),'Milk',.12)
        data=json.loads((REPO/'Assets/DrMole/Content/Resources/DrMoleContent/periodic-table.json').read_text())
        for e in data['elements']:
            x=(e['column']-9.5)*.132;z=1.38-(e['row']-1)*.123
            col='Element family / '+e['category'];assert e['category'] in FAMILY_COLORS
            box('Element '+e['symbol'],(x,-.135,z),(.117,.026,.104),col,.024)
            text(e['symbol'],(x,-.153,z),.047,'Ink',bold=True)
        text('THE ELEMENTS',(0,-.135,1.53),.07,'Ink',bold=True)
        orb('Table / left soft foot',(-.72,.16,.05),(.30,.36,.10),'Lilac');orb('Table / right soft foot',(.72,.16,.05),(.30,.36,.10),'Lilac')
    elif name=='Cradle':
        orb('Cradle / gel pebble',(0,0,.10),(.58,.43,.15),'Lilac')
        tube('Cradle / left stem',[(-.32,0,.14),(-.34,.01,.39),(-.45,0,.65)],.10,'Aqua')
        tube('Cradle / right stem',[(.28,0,.14),(.34,.02,.39),(.46,0,.65)],.10,'Aqua')
        orb('Cradle / soft receiver left',(-.45,0,.65),(.17,.21,.11),'Pearl');orb('Cradle / soft receiver right',(.46,0,.65),(.17,.21,.11),'Pearl')
    elif name=='MatterMaker':
        petal('Maker / lilac underpetal',(0,0,.08),(.72,.56,.18),'Lilac',.8)
        petal('Maker / luminous inner leaf',(0,0,.13),(.60,.46,.12),'Rose',2)
        orb('Maker / opal landing pad',(0,0,.17),(.39,.31,.06),'Pearl')
        orb('Maker / warm seed',(-.47,.2,.25),(.13,.11,.12),'Apricot')
    elif name=='ThermalChamber':
        orb('Chamber / lavender foot',(0,0,.12),(.62,.56,.16),'Lilac')
        loft('Chamber / clear vessel',[(.18,.45,.42,0,0),(.28,.48,.43,0,0),(1.32,.44,.41,.03,0),(1.50,.37,.36,.02,0)],'Glass')
        loft('Chamber / visible water',[(.25,.38,.35,0,0),(.66,.40,.36,.01,0),(.68,.39,.35,.01,0)],'Aqua')
        ring('Chamber / lower pearl lip',(0,0,.24),.47,.08,'Pearl',ratio=.94)
        ring('Chamber / tulip shoulder',(.02,0,1.44),.39,.10,'Pearl',ratio=.94)
        orb('Chamber / translucent lid',(.02,0,1.54),(.44,.41,.13),'Rose')
        orb('Chamber / warm lid seed',(.02,0,1.67),(.12,.12,.075),'Apricot')
        box('Chamber / readout',(0,-.48,.91),(.65,.09,.30),'Milk',.12);text('25.0°C',(0,-.535,.96),.13,'Ink',bold=True);text('WATER  /  LIQUID',(0,-.535,.83),.057,'Ink')
    elif name=='LensDock':
        orb('Dock / opal cushion',(0,0,.09),(.55,.38,.12),'Pearl')
        tube('Dock / crescent',[(-.34,0,.15),(-.40,.06,.47),(-.12,.15,.62),(.27,.10,.55),(.35,0,.20)],.105,'Lilac')
        capsule('Dock / aqua seat',(0,-.03,.18),.45,.10,'Aqua','X')
    elif name=='WhyLens':
        ring('Lens / frosted outer rim',(0,0,.80),.51,.12,'Aqua',True)
        ring('Lens / luminous optical edge',(0,-.025,.80),.41,.025,'Apricot',True)
        orb('Lens / transparent aperture',(0,.01,.80),(.42,.026,.42),'Glass')
        capsule('Lens / droplet handle',(-.09,0,.13),.73,.14,'Lilac')
        orb('Lens / handle seed',(-.09,-.035,-.10),(.085,.095,.14),'Rose')
    elif name=='ComparisonStand':
        orb('Compare / double pebble left',(-.40,0,.08),(.58,.45,.13),'Rose')
        orb('Compare / double pebble right',(.40,0,.08),(.58,.45,.13),'Aqua')
        box('Compare / connecting opal',(0,0,.08),(.80,.65,.16),'Pearl',.08)
        vial((-.43,0,.17),.68,'Rose');vial((.43,0,.17),.68,'Aqua')
    elif name=='ReferenceVial': vial(color='Lime')
    elif name=='ReactionStation':
        petal('Reaction / tray',(0,-.1,.08),(1.12,.65,.15),'Aqua',.2)
        box('Reaction / ledger jacket',(0,.45,.84),(2.12,.18,1.22),'Lilac',.20)
        box('Reaction / ledger face',(0,.34,.84),(1.91,.07,1.01),'Milk',.13)
        text('A REACTION TO EXPLORE',(0,.295,1.16),.10,'Ink',bold=True)
        text('2 H2 + O2 -> 2 H2O',(0,.295,.90),.17,'Ink',bold=True)
        text('Conserved atoms',(0,.295,.67),.09,'Ink')
        capsule('Reaction / load gel',(-.42,.28,.46),.76,.11,'Rose','X');text('Load reactants',(-.42,.16,.46),.077,'Ink',bold=True)
        capsule('Reaction / react gel',(.46,.28,.46),.55,.11,'Aqua','X');text('React',(.46,.16,.46),.10,'Ink',bold=True)
        text('Virtual demonstration',(0,-.57,.23),.07,'Ink')
    elif name=='DiscoveryCabinet':
        box('Archive / pill case',(0,.05,1.0),(1.45,.40,1.94),'Lilac',.25)
        box('Archive / opal inside',(0,-.18,1.0),(1.20,.08,1.60),'Milk',.16)
        for j in range(3):
            for i in range(2):
                x=(i-.5)*.59;z=1.49-j*.48
                box('Archive / discovery card',(x,-.255,z),(.50,.11,.38),['Aqua','Rose','Lime'][(i+j)%3],.085)
                ring('Archive / card seal',(x,-.32,z+.02),.07,.013,'Milk',True)
                text('Empty',(x,-.32,z-.11),.058,'Ink')
        text('DISCOVERIES',(0,-.18,1.89),.10,'Ink',bold=True)
        orb('Archive / gel footing',(0,.05,.06),(.81,.38,.11),'Rose')
    elif name=='RecoveryTray':
        petal('Recovery / outer petal',(0,0,.04),(.90,.57,.22),'Aqua',1)
        petal('Recovery / opal hollow',(0,-.01,.08),(.76,.45,.15),'Pearl',1)
        orb('Recovery / apricot tab',(.65,.17,.24),(.18,.12,.08),'Apricot')
    elif name=='TemperatureDial':
        orb('Dial / swollen rim',(0,0,.50),(.52,.18,.52),'Rose')
        orb('Dial / milk center',(0,-.15,.50),(.39,.08,.39),'Pearl')
        capsule('Dial / tactile ridge',(0,-.25,.57),.52,.07,'Apricot')
    elif name=='Grip':
        capsule('Grip / optical shell',(0,0,.20),1.6,.20,'Glass','X')
        capsule('Grip / colored core',(0,0,.20),1.30,.12,'Lilac','X')
        for x in [-.60,.60]:ring('Grip / soft end seam',(x,0,.20),.17,.03,'Aqua',True)
    elif name=='Workbench':
        box('Bench / floating opal top',(0,0,1.62),(3.6,1.80,.25),'Pearl',.12)
        box('Bench / luminous gel skirt',(0,.01,1.48),(3.40,1.62,.17),'Aqua',.08)
        for x in [-1.35,1.35]:
            tube('Bench / curved soft support',[(x,.37,.10),(x*.90,.35,.75),(x,.38,1.47)],.18,'Lilac')
            orb('Bench / stable foot',(x,.25,.09),(.39,.52,.10),'Pearl')

def arrow(name='Arrow',mat='Aqua',mirror=False,full=False):
    # Continuous, open curved gesture with unequivocal tangent arrowhead.
    start,end=(-150,95) if not full else (-235,58)
    sign=-1 if mirror else 1
    ps=[]
    for i in range(15):
        a=math.radians(start+(end-start)*i/14);ps.append((sign*.42*math.cos(a),0,.52+.42*math.sin(a)))
    tube(name+' / ribbon',ps,.078,mat)
    tip=Vector(ps[-1]);a=math.radians(end);t=Vector((-sign*math.sin(a),0,math.cos(a)))
    q=tip-t*.20;normal=Vector((t.z,0,-t.x))
    p=[(tip.x+t.x*.12,tip.z+t.z*.12),(q.x+normal.x*.19,q.z+normal.z*.19),(q.x-normal.x*.19,q.z-normal.z*.19)]
    flat_outline(name+' / head',p,.16,mat,.045)

def icon(name):
    if name=='Home':
        box('Home / milk house',(0,0,.36),(.84,.58,.70),'Pearl',.15)
        flat_outline('Home / flowing coral roof',[(-.56,.64),(-.40,.91),(.03,1.13),(.58,.71),(.48,.57),(.02,.88),(-.40,.58)],.73,'Rose',.10)
        box('Home / dark doorway',(-.05,-.302,.28),(.28,.025,.45),'Ink',.08)
        box('Home / lilac door',(-.05,-.33,.28),(.28,.10,.45),'Lilac',.10)
        orb('Home / warm window',(.25,-.32,.49),(.11,.035,.11),'Apricot')
        capsule('Home / chimney',(-.29,.10,.94),.45,.09,'Aqua')
    elif name=='Toolkit':
        box('Toolkit / gel case',(0,0,.36),(1.0,.52,.66),'Aqua',.22)
        box('Toolkit / inner warm core',(0,-.15,.39),(.73,.20,.39),'Lime',.12)
        tube('Toolkit / handle',[(-.23,0,.66),(-.21,0,.92),(.21,0,.92),(.23,0,.66)],.075,'Pearl')
        capsule('Toolkit / clasp',(0,-.30,.52),.22,.06,'Rose')
    elif name=='ConfirmBench':
        box('Confirm / bench',(0,0,.20),(1,.58,.20),'Lilac',.10)
        tube('Confirm / check',[(-.34,-.04,.56),(-.10,-.04,.35),(.37,-.04,.87)],.105,'Lime')
    elif name=='Experiments':
        for x,s,c in [(-.28,.65,'Aqua'),(.26,.80,'Rose')]:
            loft('Experiment / gel flask',[(.05,.22*s,.19*s,x,0),(.20,.30*s,.23*s,x,0),(.45,.15*s,.14*s,x,0),(.78*s,.10*s,.10*s,x,0)],'Glass')
            orb('Experiment / inner core',(x,-.01,.21),(.18*s,.15*s,.16),c);ring('Experiment / lip',(x,0,.78*s),.11*s,.045,'Pearl')
    elif name in ['Hint','Hints']:
        orb('Idea / luminous core',(0,0,.65),(.26,.22,.30),'Apricot');orb('Idea / frosted bulb',(0,0,.65),(.38,.31,.39),'Glass')
        box('Idea / lilac base',(0,0,.22),(.36,.30,.28),'Lilac',.11)
        if name=='Hints':
            box('Hints / left page',(-.29,0,.12),(.52,.45,.15),'Pearl',.06,rot=(0,-.10,0));box('Hints / right page',(.29,0,.12),(.52,.45,.15),'Aqua',.06,rot=(0,.10,0))
    elif name=='EndExperiment':
        capsule('End / stem',(-.23,0,.49),.92,.065,'Pearl')
        flat_outline('End / soft pennant',[(-.23,.89),(.48,.80),(.24,.55),(-.23,.60)],.18,'Rose',.10)
        orb('End / foot',(-.23,0,.08),(.25,.23,.08),'Lilac')
    elif name=='Workbench':
        box('Bench icon / top',(0,0,.68),(1.08,.57,.19),'Pearl',.09)
        for x in [-.34,.34]:capsule('Bench icon / leg',(x,0,.31),.68,.10,'Aqua')
    elif name=='Electrons':
        orb('Electron overlay / decorative core',(0,0,.5),(.17,)*3,'Apricot')
        for tilt in [-.65,.65]:
            o=ring('Electron overlay / ribbon',(0,0,.5),.46,.035,'Aqua',True,ratio=.68);o.rotation_euler.z=tilt
        orb('Electron overlay / bead',(.42,-.1,.63),(.10,)*3,'Lilac')
    elif name in ['Undo','Redo','Reset']:arrow(name,'Aqua' if name!='Reset' else 'Lilac',name in ['Redo','Reset'],name=='Reset')
    elif name=='Undock':
        petal('Undock / soft dock',(0,0,.10),(.51,.38,.12),'Aqua')
        orb('Undock / floating bead',(0,0,.77),(.25,)*3,'Rose')
        tube('Undock / lift arc',[(-.20,0,.38),(0,0,.50),(.20,0,.38)],.045,'Pearl')
    elif name=='Compare':
        vial((-.27,0,.08),.65,'Aqua');vial((.27,0,.08),.65,'Rose')
        capsule('Compare / shared footing',(0,0,.06),1.05,.12,'Pearl','X')
    elif name=='SaveDiscovery':
        box('Save / frosted card',(0,0,.49),(.78,.25,.90),'Lilac',.16)
        box('Save / opal label',(0,-.15,.50),(.54,.08,.55),'Pearl',.10)
        ring('Save / warm seal',(0,-.22,.56),.14,.045,'Apricot',True)
        capsule('Save / bookmark',(.22,-.16,.88),.32,.055,'Rose')
    elif name=='SkipTour':
        for x in [-.25,.22]:tube('Skip / flowing chevron',[(x-.16,0,.18),(x+.16,0,.51),(x-.16,0,.84)],.085,'Aqua')
    elif name=='WaterTour':
        loft('Water / gel drop',[(.04,.05,.05,0,0),(.13,.30,.27,0,0),(.40,.36,.30,0,0),(.65,.23,.20,.02,0),(.93,.04,.04,.07,0)],'Aqua')
        orb('Water / inner light',(-.06,-.03,.32),(.18,.17,.20),'Pearl')
    elif name=='MoveBench':
        box('Move / table',(0,0,.50),(.85,.46,.18),'Pearl',.08)
        for x in [-.28,.28]:capsule('Move / leg',(x,0,.24),.45,.065,'Lilac')
        tube('Move / lateral gesture',[(-.55,-.1,.75),(0,-.1,.86),(.55,-.1,.75)],.055,'Aqua')
        for s in [-1,1]:orb('Move / end',(s*.53,-.1,.75),(.10,.07,.08),'Aqua')
    elif name=='SwapHands':
        for s,col in [(-1,'Rose'),(1,'Aqua')]:
            orb('Swap / palm',(s*.25,0,.39),(.20,.13,.24),col)
            for i in range(3):capsule('Swap / finger',(s*.25+(i-1)*.105,0,.65),.41-.06*abs(i-1),.06,col)
            orb('Swap / thumb',(s*.43,-.02,.48),(.09,.10,.16),col)
    elif name=='Trash':
        # Hollow wall, separate lid. Wide rounded lip stays legible through the shell.
        n=64;vs=[]
        for z,r in [(.06,.27),(.20,.35),(.66,.39),(.72,.37),(.72,.29),(.22,.27),(.12,.21)]:
            vs.extend([(r*math.cos(TAU*i/n),r*math.sin(TAU*i/n),z) for i in range(n)])
        fs=[]
        for j in range(6):
            for i in range(n):fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
        fs.append(tuple(range(6*n,7*n)));mesh('Trash / hollow gel vessel',vs,fs,'Aqua')
        ring('Trash / rolled mouth',(0,0,.72),.33,.05,'Pearl')
        lid=orb('Trash / separate opal lid',(0,0,.80),(.41,.38,.10),'Pearl')
        orb('Trash / warm handle',(0,0,.91),(.12,.10,.07),'Apricot')
        for x in [-.39,.39]:orb('Trash / soft side handle',(x,0,.57),(.09,.12,.08),'Lilac')

TOOLS=['Guide','PeriodicTable','Cradle','MatterMaker','ThermalChamber','LensDock','WhyLens','ComparisonStand','ReferenceVial','ReactionStation','DiscoveryCabinet','RecoveryTray','TemperatureDial','Grip','Workbench']
ICONS=['Home','Toolkit','ConfirmBench','Experiments','Hint','EndExperiment','Workbench','Electrons','Undo','Redo','Reset','Undock','Compare','SaveDiscovery','SkipTour','WaterTour','Hints','MoveBench','SwapHands','Trash']
LIB={}

def bounds(co):
    deps=bpy.context.evaluated_depsgraph_get();vs=[]
    for o in co.objects:
        if o.type not in ['MESH','CURVE','FONT']:continue
        e=o.evaluated_get(deps);me=e.to_mesh();vs += [o.matrix_world@v.co for v in me.vertices];e.to_mesh_clear()
    return Vector(tuple(min(v[i] for v in vs) for i in range(3))),Vector(tuple(max(v[i] for v in vs) for i in range(3)))

def library():
    global C
    for family,names,fn in [('Tool',TOOLS,tool),('Icon',ICONS,icon)]:
        for name in names:
            C=bpy.data.collections.new(family+' / '+name);C.use_fake_user=True;bpy.context.scene.collection.children.link(C);fn(name)
            bpy.context.view_layer.update();lo,hi=bounds(C)
            LIB[family+name]={'collection':C,'min':list(lo),'max':list(hi)}
            bpy.context.scene.collection.children.unlink(C)
    # Authored mechanism poses, kept as editable objects rather than faked images.
    for source,variant in [('IconHome','IconHomeHover'),('IconTrash','IconTrashReady')]:
        base=LIB[source];C=bpy.data.collections.new(variant);C.use_fake_user=True;bpy.context.scene.collection.children.link(C)
        for obj in base['collection'].objects:
            o=obj.copy();C.objects.link(o)
            if source=='IconHome' and 'lilac door' in o.name:
                pivot=Vector((-.19,-.33,.28));v=o.location-pivot;o.rotation_euler.z=math.radians(-72);o.location=pivot+o.rotation_euler.to_matrix()@v
            if source=='IconTrash' and ('separate opal lid' in o.name or 'warm handle' in o.name):
                pivot=Vector((0,.33,.75));v=o.location-pivot;o.rotation_euler.x=math.radians(-72);o.location=pivot+o.rotation_euler.to_matrix()@v
        bpy.context.view_layer.update();lo,hi=bounds(C);LIB[variant]={'collection':C,'min':list(lo),'max':list(hi)}
        bpy.context.scene.collection.children.unlink(C)

def inst(key,loc=(0,0,0),scale=1,rot=(0,0,0),fit=None):
    d=LIB[key];co=d['collection'];o=bpy.data.objects.new(key+' / instance',None);o.instance_type='COLLECTION';o.instance_collection=co;C.objects.link(o)
    o.location=loc;o.scale=(scale,)*3;o.rotation_euler=rot
    if fit:
        lo,hi=Vector(d['min']),Vector(d['max']);s=fit/max(hi-lo);o.scale=(s,)*3
        center=(lo+hi)/2;o.location=Vector(loc)-o.rotation_euler.to_matrix()@(center*s)
    return o

def bubble(name,loc,r=.55,state='idle',rotation=(0,0,0)):
    key='Icon'+name+('Hover' if name=='Home' and state=='hover' else ('Ready' if name=='Trash' and state=='ready' else ''))
    inst(key,loc,rot=rotation,fit=r*1.26)
    shell=orb(name+' / soap film',loc,(r,)*3,'Film' if state=='idle' else ('HoverFilm' if state=='hover' else 'ReadyFilm'))
    sol=shell.modifiers.new('Thin soap membrane','SOLIDIFY');sol.thickness=.006
    if state!='idle':ring(name+' / state halo',loc,r*.99,r*.017,'Teal' if state=='hover' else 'Red',True)
    # Split interference ribbons follow the outer shell. They remain restrained.
    for start,end,mat in [(18,104,'Aqua'),(194,263,'Rose')]:
        ps=[]
        for i in range(13):
            a=math.radians(start+(end-start)*i/12);ps.append((loc[0]+r*.98*math.cos(a),loc[1]-.12*r,loc[2]+r*.98*math.sin(a)))
        tube(name+' / iridescent edge',ps,r*.015,mat)
    orb(name+' / soft catchlight',(loc[0]-r*.31,loc[1]-r*.90,loc[2]+r*.28),(r*.11,r*.015,r*.18),'White')

def scene(name,bg='Background',width=16,res=(2560,1600)):
    global C
    sc=bpy.data.scenes.new(name);bpy.context.window.scene=sc
    C=bpy.data.collections.new(name+' / composition');sc.collection.children.link(C)
    sc.render.engine='CYCLES';sc.cycles.samples=24 if ARGS.preview else 96;sc.cycles.use_denoising=True
    sc.cycles.max_bounces=10;sc.cycles.transmission_bounces=8;sc.cycles.transparent_max_bounces=8
    sc.render.threads_mode='FIXED';sc.render.threads=4
    sc.render.resolution_x=res[0];sc.render.resolution_y=res[1];sc.render.resolution_percentage=45 if ARGS.preview else 100
    sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_mode='RGB';sc.render.film_transparent=False
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast';sc.view_settings.exposure=.1
    w=bpy.data.worlds.new(name+' / studio');sc.world=w;w.use_nodes=True;w.node_tree.nodes['Background'].inputs[0].default_value=(.20,.15,.24,1) if bg=='Background' else (.72,.77,.85,1);w.node_tree.nodes['Background'].inputs[1].default_value=.35
    box('Infinite background',(0,12,0),(80,.15,60),bg,.02)
    bpy.ops.object.camera_add(location=(0,-25,0));cam=bpy.context.object;attach(cam,'Camera',None);cam.rotation_euler=(math.pi/2,0,0);cam.data.type='ORTHO';cam.data.ortho_scale=width;sc.camera=cam
    for name,loc,power,color,size in [('Key',(-5,-8,9),1800,(1,.83,.69),8),('Aqua rim',(7,0,6),1500,(.46,.80,1),7),('Rose fill',(-7,-1,1),1100,(1,.46,.64),6)]:
        bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;attach(o,name,None);o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.data.color=color;o.rotation_euler=(Vector((0,0,0))-o.location).to_track_quat('-Z','Y').to_euler()
        o.visible_camera=False
    nt=bpy.data.node_groups.new(name+' / subtle optical bloom','CompositorNodeTree');sc.compositing_node_group=nt
    nt.interface.new_socket(name='Image',in_out='OUTPUT',socket_type='NodeSocketColor')
    rl=nt.nodes.new('CompositorNodeRLayers');rl.scene=sc
    g=nt.nodes.new('CompositorNodeGlare');g.inputs['Type'].default_value='Fog Glow';g.inputs['Quality'].default_value='High'
    if 'Threshold' in g.inputs:g.inputs['Threshold'].default_value=1.7
    if 'Strength' in g.inputs:g.inputs['Strength'].default_value=.06
    out=nt.nodes.new('NodeGroupOutput');nt.links.new(rl.outputs['Image'],g.inputs['Image']);nt.links.new(g.outputs['Image'],out.inputs['Image'])
    return sc

def panel(title,loc,w,h,subtitle=None):
    x,y,z=loc;box(title+' / frosted slab',loc,(w,.18,h),'Panel',.28)
    # Solid milk type layer is deliberately separate from optical backing.
    box(title+' / readable face',(x,y-.11,z),(w-.12,.04,h-.12),'UIFace',.20)
    text(title,(x-w/2+.26,y-.15,z+h/2-.35),.25,'Ink','LEFT',True)
    if subtitle:text(subtitle,(x-w/2+.26,y-.15,z+h/2-.67),.115,'Ink','LEFT')

def home_panel(loc=(0,0,0),w=3.7,h=3.3):
    x,y,z=loc;panel('Dr. Mole’s Lab',loc,w,h,'A LITTLE CURIOSITY. A WORLD OF DISCOVERY.')
    text('Build. Discover. Wonder.',(x-w/2+.26,y-.16,z+.35),.16,'Ink','LEFT')
    for i,(s,col) in enumerate([('New Lab','Aqua'),('Load Lab','Lilac'),('Settings & access','Pearl')]):
        zz=z-.12-i*.48;box('Home / '+s,(x,y-.18,zz),(w-.5,.12,.37),col,.16);text(s,(x,y-.255,zz),.15,'Ink',bold=True)
    text('New Lab starts a fresh workspace.',(x,y-.16,z-h/2+.22),.10,'Ink')

def toolkit_panel(loc=(0,0,0),w=4.1,h=4.0):
    x,y,z=loc;panel('Your toolkit',loc,w,h,'TAKE OUT A LITTLE POSSIBILITY')
    text('Close ×',(x+w/2-.25,y-.17,z+h/2-.35),.11,'Ink','RIGHT')
    names=['PeriodicTable','Cradle','MatterMaker','ThermalChamber','WhyLens','ComparisonStand','ReactionStation','DiscoveryCabinet','RecoveryTray','Guide']
    short=['Elements','Cradle','Matter maker','Chamber','Why lens','Compare','Reactions','Discoveries','Recovery','Guide']
    for i,(n,label) in enumerate(zip(names,short)):
        xx=x+(i%5-2)*(w-.40)/5;zz=z+.39-(i//5)*1.17
        box('Toolkit / tile',(xx,y-.19,zz),((w-.55)/5,.09,.92),'Pearl',.14)
        inst('Tool'+n,(xx,y-.34,zz+.11),rot=(.07,0,-.08),fit=.56)
        text(label,(xx,y-.35,zz-.31),.077,'Ink')
    text('Take out  ·  Bring here  ·  Put away',(x,y-.17,z-h/2+.29),.105,'Ink')

def palm(loc=(0,0,0),scale=1):
    x,y,z=loc;orb('Palm / soft glove',(x,y,z),(.48*scale,.22*scale,.55*scale),'Pearl')
    for i in range(4):capsule('Palm / finger',(x+(i-1.5)*.20*scale,y,z+.59*scale),(.73-.12*abs(i-1.3))*scale,.11*scale,'Pearl')
    o=capsule('Palm / thumb',(x-.51*scale,y-.02,z+.07*scale),.66*scale,.14*scale,'Pearl');o.rotation_euler.y=-.55
    capsule('Palm / cuff',(x,y,z-.51*scale),.75*scale,.19*scale,'Lilac','X')

def palm_circle(loc,r=1.7,bubble_r=.44):
    x,y,z=loc;names=['Home','Toolkit','Hint','Undo','Redo','Electrons','Compare','SaveDiscovery']
    for i,n in enumerate(names):
        a=TAU*i/8+math.pi/2;bubble(n,(x+r*math.cos(a),y,z+r*math.sin(a)),bubble_r,'hover' if i==0 else 'idle')
    palm((x,y+.2,z-.16),.78)

def catalog():
    sc=scene('catalog','Ivory',24,(2800,1900))
    text('02  /  SOFT MATTER',(-11,-.5,7.45),.51,'Ink','LEFT',True)
    text('Frosted skins. Luminous cores. A softer kind of laboratory.',(-11,-.5,6.85),.23,'Ink','LEFT')
    text('15 LAB TOOLS',(-11,-.5,6.15),.18,'Ink','LEFT',True);text('20 BUBBLE ACTIONS',(-.40,-.5,6.15),.18,'Ink','LEFT',True)
    rod('Catalog / divider',(-.9,.2,-6.5),(-.9,.2,6.25),.012,'Pearl')
    nice={'PeriodicTable':'Periodic table','MatterMaker':'Matter maker','ThermalChamber':'Thermal chamber','LensDock':'Lens dock','WhyLens':'Why lens','ComparisonStand':'Comparison stand','ReferenceVial':'Reference vial','ReactionStation':'Reaction station','DiscoveryCabinet':'Discovery cabinet','RecoveryTray':'Recovery tray','TemperatureDial':'Temperature dial','ConfirmBench':'Confirm bench','EndExperiment':'End experiment','SaveDiscovery':'Save discovery','SkipTour':'Skip tour','WaterTour':'Water tour','MoveBench':'Move bench','SwapHands':'Swap hands'}
    for i,n in enumerate(TOOLS):
        x=-9.55+(i%3)*3.15;z=4.95-(i//3)*2.42
        inst('Tool'+n,(x,0,z),rot=(.14,0,-.12),fit=2.14)
        text(nice.get(n,n),(x,-1.3,z-1.15),.18,'Ink',bold=True)
    for i,n in enumerate(ICONS):
        x=.60+(i%4)*2.9;z=4.95-(i//4)*2.42
        bubble(n,(x,0,z),.73,rotation=(.10,0,-.10))
        text(nice.get(n,n),(x,-1.3,z-1.15),.17,'Ink',bold=True)
    for i,(name,lab) in enumerate([('Pearl','PEARL'),('Rose','ROSE'),('Aqua','AQUA'),('Lilac','LILAC'),('Lime','LIME'),('Apricot','APRICOT')]):
        x=-9.8+i*2.1;orb('Material / '+name,(x,-.2,-7.05),(.17,.08,.17),name);text(lab,(x+.28,-.4,-7.05),.11,'Ink','LEFT')
    text('ORIGINAL 3D DESIGN STUDY  /  EDITABLE BLENDER GEOMETRY',(10.8,-.4,-7.05),.10,'Ink','RIGHT')
    return sc

def hero():
    sc=scene('hero','Background',16,(2560,1700))
    text('02 / SOFT MATTER',(-7.25,-1,4.65),.57,'White','LEFT',True)
    text('A luminous little world, held in your hands.',(-7.23,-1,3.94),.23,'White','LEFT')
    # Large abstract thin sheets establish the reference-inspired material language.
    p=petal('Backdrop / flowing rose sheet',(0,0,0),(3.2,.7,2.3),'Rose',1.3);p.rotation_euler.x=.65;p.location=(.3,5,-1.1)
    p=petal('Backdrop / icy ribbon',(0,0,0),(2.9,.7,1.9),'Aqua',2.5);p.rotation_euler.x=.25;p.location=(-.8,4,-1.7)
    home_panel((-4.95,.2,1.42),3.8,3.5)
    toolkit_panel((4.65,.5,1.47),4.25,3.65)
    # The real application's default is free-floating tools, with bench optional.
    inst('ToolThermalChamber',(.25,-.1,.80),rot=(.08,0,-.13),fit=2.5)
    inst('ToolCradle',(1.40,-.30,-.40),rot=(.18,0,-.18),fit=1.65)
    water((1.40,-.4,.48),.72)
    inst('ToolMatterMaker',(-1.30,-.20,-.52),rot=(.26,0,.06),fit=1.6)
    inst('ToolWhyLens',(-1.50,-.10,1.18),rot=(.10,.02,-.27),fit=1.57)
    text('WATER',(1.43,-.65,1.10),.13,'White',bold=True);text('H2O · 25.0°C · Liquid',(1.43,-.65,.88),.095,'White')
    palm_circle((-.25,-.25,-2.68),1.44,.38)
    text('A small circle of possibilities.',(-.25,-1,-4.52),.17,'White')
    bubble('Trash',(4.75,-.2,-2.40),.77,'ready')
    text('Release to put away',(4.75,-1,-3.48),.18,'White',bold=True)
    text('Move away to keep it',(4.75,-1,-3.79),.13,'White')
    bubble('Home',(-4.70,-.10,-2.45),.69,'hover')
    box('Hover / delayed tooltip',(-4.70,-.30,-1.50),(1.38,.10,.34),'Milk',.15);text('Home',(-4.70,-.37,-1.50),.13,'Ink',bold=True)
    text('Teal glow. A gentle pulse.',(-4.70,-1,-3.48),.17,'White',bold=True);text('A hint after two seconds.',(-4.70,-1,-3.79),.13,'White')
    text('EXPERIMENTAL VISUAL DIRECTION  /  ISOLATED VISUAL STUDY',(7.18,-1,-4.68),.09,'White','RIGHT')
    return sc

def ui():
    sc=scene('ui','Ivory',20,(2800,2000))
    text('SOFT MATTER / IN YOUR HANDS',(-9.2,-1,6.35),.44,'Ink','LEFT',True)
    text('Clear type on frosted surfaces. Expressive objects inside quiet bubbles.',(-9.2,-1,5.77),.20,'Ink','LEFT')
    home_panel((-6.75,0,2.93),4.6,3.9)
    toolkit_panel((-.85,0,2.93),5.75,3.9)
    palm_circle((6.12,.15,2.91),1.54,.39)
    text('PALM MENU',(6.12,-1,.90),.18,'Ink',bold=True)
    text('Eight actions in easy reach.',(6.12,-1,.57),.13,'Ink')
    text('SETTINGS & ACCESS   /   Reduced motion · Text size · Comfortable reach',(-9.05,-1,.56),.125,'Ink','LEFT')
    text('ONE BUBBLE. A LITTLE PERSONALITY.',(-9.2,-1,-.18),.21,'Ink','LEFT',True)
    for i,(n,state,headline,detail) in enumerate([
        ('Home','idle','01  REST','Slowly floats and turns'),
        ('Home','hover','02  HOVER','Grows · teal glow · door opens'),
        ('Home','hover','03  DWELL','Tooltip appears after 2 seconds'),
        ('Trash','ready','04  APPROACH','Lid opens · red target expands'),
        ('Trash','idle','05  MOVE AWAY','Target resets · object stays')]):
        x=-7.60+i*3.80;z=-1.69
        bubble(n,(x,0,z),.72 if state=='idle' else .79,state)
        if i==2:
            box('Dwell / tooltip',(x,-.8,z+.99),(1.35,.08,.32),'Milk',.12);text('Home',(x,-.86,z+.99),.14,'Ink',bold=True)
        if i==3:water((x+.77,-.35,z+.38),.45)
        text(headline,(x,-1,z-1.08),.17,'Ink',bold=True);text(detail,(x,-1,z-1.40),.12,'Ink')
    box('Disposal / explanatory card',(0,.2,-4.66),(18.35,.15,2.38),'Panel',.26)
    text('RELEASE TO DISPOSE',(-8.65,-.1,-4.04),.24,'Ink','LEFT',True)
    text('The item shrinks into the open bin.\nA soft swoosh, a closing lid, then a pop.',(-8.65,-.1,-4.66),.18,'Ink','LEFT')
    text('Moving away cancels. Only a release inside the target disposes.',(-8.65,-.1,-5.35),.13,'Ink','LEFT')
    for i,(r,label) in enumerate([(.53,'RELEASE'),(.34,'SWOOSH'),(.10,'POP')]):
        x=2.1+i*2.5
        if i<2:
            bubble('Trash',(x,-.2,-4.55),.62,'ready');water((x,-.85,-4.16),r)
        else:
            ring('Pop / fine rim',(x,-.2,-4.55),.48,.025,'Aqua',True)
            for j in range(7):
                a=TAU*j/7;orb('Pop / gel droplet',(x+.67*math.cos(a),-.2,-4.55+.67*math.sin(a)),(.05,.04,.085),'Rose' if j%2 else 'Aqua')
        text(label,(x,-1,-5.43),.13,'Ink',bold=True)
    return sc

def ui_details():
    sc=scene('ui-details','Ivory',20,(3000,1800))
    text('SOFT MATTER / MAKE IT YOURS',(-9.22,-1,5.40),.43,'Ink','LEFT',True)
    text('Quiet controls. Clear choices. Comfort without losing the character.',(-9.20,-1,4.84),.20,'Ink','LEFT')
    centers=[-6.35,0,6.35]
    for x,title,sub in zip(centers,['Settings','Access and comfort','Experiments'],['YOUR LAB, YOUR WAY','FIND A COMFORTABLE FIT','A QUESTION IS A GOOD BEGINNING']):
        panel(title,(x,0,-.08),5.8,8.70,sub)
    def setting(x,z,label,value,color='Aqua'):
        text(label,(x-2.50,-.17,z),.22,'Ink','LEFT')
        box('Setting / '+label,(x+1.30,-.20,z),(2.25,.10,.53),color,.22)
        text(value,(x+1.30,-.27,z),.18,'Ink',bold=True)
    for i,(label,value) in enumerate([('Workbench','Off'),('Menu hand','Left palm'),('Water tour','Off'),('Name labels','On'),('Electrons','Off'),('Sound','-   100%   +')]):
        setting(centers[0],2.83-i*1.00,label,value,'Lilac' if value=='Off' else 'Aqua')
    for i,(label,value) in enumerate([('Text size','Normal'),('Reduced motion','Off'),('Posture','Standing'),('Reach','Normal'),('Hints','On')]):
        setting(centers[1],2.83-i*1.02,label,value,'Lilac' if label=='Reduced motion' else 'Aqua')
    text('Reduced motion keeps the feedback\nwithout the continuous bob and pulse.',(0,-.17,-2.80),.16,'Ink')
    titles=['Water up close','Same atoms, different structure','Double and triple bonds','From gases to water','Boiling vs reacting']
    for i,title in enumerate(titles):
        x=centers[2];z=2.79-i*1.20
        box('Experiment / '+title,(x,-.15,z),(5.20,.08,1.01),'Pearl',.18)
        text(title,(x-2.35,-.21,z+.20),.19,'Ink','LEFT',True)
        text('Explore the question',(x-2.35,-.21,z-.20),.135,'Ink','LEFT')
        box('Experiment / Start',(x+1.72,-.23,z-.15),(1.0,.10,.40),'Rose',.18);text('Start',(x+1.72,-.30,z-.15),.16,'Ink',bold=True)
    for x in centers:
        box('Navigation / Back',(x-1.43,-.20,-3.83),(2.10,.12,.50),'Pearl',.20);text('Back' if x!=centers[2] else 'Close',(x-1.43,-.28,-3.83),.19,'Ink',bold=True)
    box('Navigation / Access',(centers[0]+1.20,-.20,-3.83),(2.10,.12,.50),'Aqua',.20);text('Access',(centers[0]+1.20,-.28,-3.83),.19,'Ink',bold=True)
    text('ILLUSTRATIVE DEFAULT STATES  /  EDITABLE 3D UI STUDY, NOT A LIVE APP CAPTURE',(-9.10,-1,-5.14),.13,'Ink','LEFT')
    text('02',(9.10,-1,-5.14),.22,'Ink','RIGHT',True)
    return sc

def main():
    library()
    manifest={'title':'Soft Matter','option':2,'kind':'Isolated editable visual study; not integrated into app','coordinateSystem':'Blender Z up, front -Y; design units','materials':[{'name':k,'color':list(v.diffuse_color)} for k,v in M.items()],'models':[{'family':'Tool' if k.startswith('Tool') else 'Icon','name':k[4:] if k.startswith('Tool') else k[4:],'collection':d['collection'].name,'boundsMin':d['min'],'boundsMax':d['max'],'objects':len(d['collection'].objects)} for k,d in LIB.items()],'renders':['hero.png','catalog.png','ui.png'],'sources':['hero.blend','catalog.blend','ui.blend'],'periodicTableSource':'Assets/DrMole/Content/Resources/DrMoleContent/periodic-table.json','notes':['All 15 tool concepts and all 20 bubble icons are original editable geometry.','Concept UI is Blender geometry and sharp editable text, not application UI.','Water model uses one oxygen and two hydrogens in a bent geometry.','Glass transmission and offline lighting are visual exploration, not headset performance evidence.']}
    (HERE/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
    manifest['models']=[m for m in manifest['models'] if m['name'] not in ['HomeHover','TrashReady']]
    manifest['statePoses']=['IconHomeHover','IconTrashReady']
    manifest['renders'].append('ui-details.png');manifest['sources'].append('ui-details.blend')
    (HERE/'manifest.json').write_text(json.dumps(manifest,indent=2)+'\n')
    makers={'hero':hero,'catalog':catalog,'ui':ui,'ui-details':ui_details}
    for name in makers:
        if ARGS.scene!='all' and name!=ARGS.scene:continue
        sc=makers[name]();bpy.context.view_layer.update()
        sc.render.filepath=str(HERE/(name+('-preview' if ARGS.preview else '')+'.png'))
        bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(name+'.blend')))
        bpy.ops.render.render(write_still=True)
        print('SOFT_MATTER_RENDER_COMPLETE',name,sc.render.filepath,flush=True)

if __name__=='__main__':main()
