"""Author the Bubble Menu miniature library. Run with Blender, not system Python.

    Blender --background --python tools/art/bubble_icons.py

No external packages, imported art, fonts, textures or armatures are required. The
editable .blend files deliberately live outside Assets; Unity imports the FBX
exports. Materials and motion are intentionally simple enough for mobile XR.
"""

import argparse
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector


REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "ArtSource/BubbleMenu"
EXPORT = REPO / "Assets/DrMole/Art/BubbleMenu/Models"
FPS = 30
PALETTE = {
    "Cream": (0.82, 0.71, 0.51, 1),
    "Coral": (0.78, 0.30, 0.22, 1),
    "Teal": (0.075, 0.43, 0.37, 1),
    "Mustard": (0.91, 0.61, 0.22, 1),
    "Ink": (0.10, 0.14, 0.14, 1),
    "Mint": (0.37, 0.68, 0.47, 1),
    "Paper": (0.97, 0.90, 0.75, 1),
}
RANGES = {"Idle": (1, 121), "Hover": (131, 191), "Activate": (201, 219)}
TRASH_RANGES = {"Ready": (231, 240), "Cancel": (251, 260), "Dispose": (271, 300)}
MATERIALS = {}
FLOAT = None
PARTS = []
HOVER = []


def rad(degrees):
    return math.radians(degrees)


def parent_object(obj, parent=None):
    obj.parent = FLOAT if parent is None else parent
    return obj


def empty(name, loc=(0, 0, 0), parent=None):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    parent_object(obj, parent)
    return obj


def finish(obj, name, color, parent=None):
    obj.name = name
    obj.data.name = name + "_Mesh"
    obj.data.materials.append(MATERIALS[color])
    parent_object(obj, parent)
    # Keep explicit faceted normals: these miniatures are sculpture, not smooth UI glyphs.
    for poly in obj.data.polygons:
        poly.use_smooth = False
    return obj


def box(name, loc, size, color, parent=None, bevel=0.012, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = obj.modifiers.new("Paper edge plane", "BEVEL")
        mod.width = min(bevel, min(size) * 0.22)
        mod.segments = 1
        mod.affect = "EDGES"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if rot:
        obj.rotation_euler = rot
    return finish(obj, name, color, parent)


def sphere(name, loc, radius, color, parent=None, scale=(1, 1, 1), subdivisions=1):
    # Broad latitude planes read as folded paper rather than a triangulated gemstone.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=8 if subdivisions == 1 else 10,
        ring_count=4 if subdivisions == 1 else 6, radius=radius, location=loc)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, name, color, parent)


def loft(name, sections, color, parent=None, loc=(0, 0, 0), sides=8, phase=0):
    """Authored broad paper planes between (z, rx, ry, x, y) elliptical rings."""
    vertices = []
    for z, rx, ry, offset_x, offset_y in sections:
        for i in range(sides):
            angle = math.tau * i / sides + rad(phase)
            vertices.append((offset_x + rx * math.cos(angle), offset_y + ry * math.sin(angle), z))
    faces = [tuple(reversed(range(sides)))]
    for j in range(len(sections) - 1):
        for i in range(sides):
            a = j * sides + i
            b = j * sides + (i + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    faces.append(tuple((len(sections) - 1) * sides + i for i in range(sides)))
    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    return finish(obj, name, color, parent)


def paper_leaf(name, loc, size, color, parent=None, rot=None):
    """A pointed folded leaf with an intentional front ridge, not an ellipsoid."""
    width, depth, height = size
    vertices = [(0, 0, -height * .5), (-width * .5, 0, -height * .04),
                (width * .5, 0, height * .06), (0, 0, height * .5),
                (-width * .06, -depth, height * .04), (0, depth * .16, 0)]
    faces = [(0, 4, 1), (1, 4, 3), (3, 4, 2), (2, 4, 0),
             (1, 5, 0), (3, 5, 1), (2, 5, 3), (0, 5, 2)]
    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.location = loc
    if rot: obj.rotation_euler = rot
    return finish(obj, name, color, parent)


def cone(name, loc, r1, r2, depth, color, parent=None, verts=12):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2,
                                    depth=depth, location=loc)
    return finish(bpy.context.object, name, color, parent)


def tube(name, a, b, radius, color, parent=None, verts=8):
    a, b = Vector(a), Vector(b)
    obj = cone(name, (a + b) / 2, radius, radius, (b - a).length, color, parent, verts)
    obj.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler()
    return obj


def prism(name, points, depth, color, parent=None, y=0):
    """Extrude a simple x/z outline, front facing negative Y."""
    # Outlines arrive in either winding (stars/annuli are CCW, roof/check CW).
    # Normalize to clockwise in x/z so the front's reversed face points -Y.
    signed_area=sum(points[i][0]*points[(i+1)%len(points)][1]
                    -points[(i+1)%len(points)][0]*points[i][1]
                    for i in range(len(points)))
    if signed_area>0:points=list(reversed(points))
    vertices = [(x, y - depth / 2, z) for x, z in points]
    vertices += [(x, y + depth / 2, z) for x, z in points]
    n = len(points)
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    mesh = bpy.data.meshes.new(name + "_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    if mesh.polygons[0].normal.dot(Vector((0,-1,0))) < .999:
        raise ValueError("Front-face normal is not facing negative Y: "+name)
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return finish(obj, name, color, parent)


def ring(name, radius, width, color, parent=None, start=0, end=360, y=0, steps=20):
    """Thick planar curved ribbon; optional open arc for directional arrows."""
    points = []
    for r, angles in ((radius + width / 2, range(steps + 1)),
                      (radius - width / 2, reversed(range(steps + 1)))):
        for index in angles:
            angle = rad(start + (end - start) * index / steps)
            points.append((r * math.cos(angle), r * math.sin(angle)))
    return prism(name, points, 0.032, color, parent, y)


def star(name, loc, radius, color, parent=None):
    points = []
    for i in range(8):
        angle = math.pi / 2 + i * math.pi / 4
        r = radius if i % 2 == 0 else radius * 0.31
        points.append((math.cos(angle) * r, math.sin(angle) * r))
    obj = prism(name, points, 0.025, color, parent)
    obj.location = loc
    return obj


def check(name, loc, scale=1, color="Cream", parent=None):
    points = [(-.13, .00), (-.08, .05), (-.015, -.015), (.13, .14),
              (.18, .09), (-.015, -.11)]
    obj = prism(name, [(x * scale, z * scale) for x, z in points], .045, color, parent)
    obj.location = loc
    return obj


def animate(obj, kind="rock", amount=1, axis=1, phase=0):
    HOVER.append((obj, kind, amount, axis, phase))
    return obj


def home():
    # A broad, gently leaning shell: large wall planes, small corner folds, and a
    # generous offset roof give this cottage a silhouette rather than a box stack.
    outline=[(-1,-.65),(-.72,-1),(.72,-1),(1,-.65),
             (1,.65),(.72,1),(-.72,1),(-1,.65)]
    sections=[(-.205,.157,.132,0),(-.16,.18,.145,0),
              (.115,.166,.133,-.012),(.15,.159,.13,-.018)]
    vertices=[(x*rx+offset,y*ry,z) for z,rx,ry,offset in sections for x,y in outline]
    faces=[tuple(reversed(range(8)))]
    for row in range(len(sections)-1):
        for i in range(8):
            j=(i+1)%8;faces.append((row*8+i,row*8+j,(row+1)*8+j,(row+1)*8+i))
    faces.append(tuple(range((len(sections)-1)*8,len(sections)*8)))
    mesh=bpy.data.meshes.new("Folded cottage walls mesh");mesh.from_pydata(vertices,[],faces);mesh.update()
    obj=bpy.data.objects.new("Gently leaning cottage walls",mesh);bpy.context.collection.objects.link(obj)
    finish(obj,obj.name,"Cream")
    prism("Cream gable",[(-.17,.13),(-.035,.285),(.165,.13)],.265,"Cream")
    prism("Thick asymmetrical folded roof",[(-.235,.105),(-.223,.148),(-.035,.325),
          (.233,.15),(.248,.105),(-.023,.278)],.345,"Coral")
    loft("Clipped stone doorstep",[(-.228,.201,.171,0,-.012),(-.203,.207,.174,0,-.012)],
         "Teal",sides=8,phase=22.5)
    loft("Crooked chimney",[(0,.032,.032,0,0),(.10,.029,.027,.018,.004),
          (.13,.036,.033,.022,.005)],"Ink",loc=(.112,.065,.205),sides=4,phase=45)
    door_points=[(0,0),(.112,0),(.113,.191),(.093,.218),(.020,.222),(0,.198)]
    recess=prism("Dark clipped door recess",door_points,.012,"Ink",y=-.151)
    recess.location=(-.112,0,-.185)
    pivot=empty("DoorHinge",(-.112,-.165,-.185))
    prism("Clipped mustard paper door",door_points,.027,"Mustard",pivot)
    box("Square brass door latch",(.087,-.021,.102),(.016,.014,.026),"Cream",pivot,bevel=0)
    window=prism("Uneven teal window",[(-.041,-.038),(.041,-.034),(.035,.044),(-.037,.04)],
                 .017,"Teal",y=-.145)
    window.location=(.087,0,.034)
    box("Single window mullion",(.087,-.159,.038),(.009,.009,.072),"Paper",bevel=0)
    box("Window bottom sill",(.09,-.162,-.007),(.093,.035,.012),"Paper",bevel=0)
    loft("Tiny porch pot",[(0,.025,.024,0,0),(.04,.035,.030,.004,0)],"Mustard",
         loc=(.143,-.175,-.201),sides=5,phase=18)
    paper_leaf("Porch leaf left",(.143,-.175,-.16),(.034,.009,.074),"Teal",rot=(0,rad(-26),0))
    paper_leaf("Porch leaf right",(.143,-.171,-.16),(.032,.008,.056),"Mint",rot=(0,rad(31),0))
    animate(pivot, "open", -100, 2)
    return "Leaning cream paper cottage with an oversized offset coral roof, clipped mustard door and tiny porch plant", "The large hinged door opens invitingly, pauses, and closes"


def toolkit():
    loft("Bellied coral toolcase",[(-.19,.169,.098,-.008,0),(-.135,.214,.133,-.004,0),
          (-.025,.220,.139,.004,0),(.047,.199,.117,.012,0)],"Coral",sides=8,phase=22.5)
    loft("Broad dark case sole",[(-.198,.170,.100,-.008,0),(-.181,.178,.106,-.008,0)],
         "Ink",sides=8,phase=22.5)
    loft("Dark inset toolcase opening",[(.048,.178,.098,.012,0),(.050,.178,.098,.012,0)],
         "Ink",sides=8,phase=22.5)
    pivot=empty("ToolboxLidHinge",(.012,.117,.047))
    loft("Hipped mustard lid",[(0,.216,.139,0,0),(.027,.226,.143,0,0),
          (.064,.192,.117,-.014,.004)],"Mustard",pivot,loc=(0,-.117,0),sides=8,phase=22.5)
    prism("Angular carrying handle",[(-.097,.052),(-.101,.124),(-.064,.167),(.064,.158),
          (.104,.119),(.101,.054),(.063,.054),(.065,.107),(.044,.121),(-.047,.126),
          (-.063,.108),(-.061,.052)],.044,"Ink",pivot,y=-.117)
    clasp=prism("Large folded case clasp",[(-.036,-.05),(.032,-.045),(.038,.033),
                (.025,.050),(-.033,.045)],.022,"Cream",y=-.135)
    clasp.location=(.025,0,.014)
    tool=empty("RisingSpanner",(-.079,-.002,.019))
    tool.rotation_euler.y=rad(-12)
    prism("One-piece folded spanner",[(-.020,-.068),(.023,-.068),(.028,.100),(.071,.127),
          (.070,.188),(.034,.218),(.030,.164),(-.029,.162),(-.034,.216),(-.071,.182),
          (-.068,.126),(-.027,.098)],.038,"Teal",tool)
    animate(pivot, "open", -80, 0)
    animate(tool, "rise", .055, 2)
    return "Bellied coral paper toolcase with a broad hipped mustard lid, oversized angular handle and tilted teal spanner", "Lid opens while the spanner peeks out"


def bench_parts(parent=None):
    box("Bench top", (0, 0, .055), (.44, .255, .075), "Cream", parent, bevel=.026)
    box("Bench apron", (0, .015, -.005), (.34, .17, .075), "Teal", parent, bevel=.018)
    for x in (-.14, .14):
        for y in (-.065, .065):
            loft("Bench tapered leg", [(-.205,.024,.023,x*1.14,y*1.16),
                 (-.035,.033,.031,x,y),(.012,.032,.030,x,y)], "Teal", parent, sides=4, phase=45)
    # A broad lighter strip suggests a folded front lip, not many tiny plank grooves.
    box("Table edge fold", (0,-.124,.065), (.35,.012,.024), "Paper", parent, bevel=.004)


def confirm_bench():
    bench_parts()
    tick = check("Placement check", (0, -.025, .17), .65, "Mustard")
    animate(tick, "stamp", .055, 2)
    return "Miniature cream workbench carrying a raised golden check", "Check stamps down onto the confirmed bench"


def flask(name, loc, color="Teal", parent=None, scale=1):
    p = empty(name, loc, parent)
    loft("Folded flask body", [(-.17,.080,.070,-.010,0),(-.13,.15,.115,0,0),
         (.005,.142,.110,.010,0),(.105,.045,.038,.025,0),(.185,.043,.038,.035,0)], "Cream", p, phase=22.5)
    loft("Flask colored contents", [(-.166,.082,.071,-.010,0),(-.128,.153,.118,0,0),
         (.004,.145,.113,.010,0),(.025,.123,.096,.013,0)],color,p,phase=22.5)
    loft("Folded flask lip", [(.175,.051,.047,.035,0),(.195,.059,.052,.035,0),
         (.213,.050,.043,.038,0)],"Mustard",p,phase=22.5)
    paper_leaf("Flask paper reflection",(-.061,-.108,-.02),(.027,.004,.095),"Paper",p,rot=(0,rad(-12),0))
    p.scale = (scale,)*3
    return p


def experiments():
    f = flask("ExperimentFlask", (0,0,-.03))
    for x,z,r in ((-.02,.22,.028),(.06,.275,.021),(-.06,.30,.015)):
        b = sphere("Floating reagent bubble", (x, 0, z), r, "Mint")
        animate(b,"bubble",.035,2, x * 10)
    animate(f,"rock",9,1)
    return "Broad folded flask with an off-center neck, teal contents and mint bubbles", "Flask swirls gently as three reagent bubbles rise"


def bulb(prefix="Bulb", parent=None):
    p = empty(prefix, (0,0,.02), parent)
    loft("Faceted light globe", [(-.07,.063,.06,0,0),(-.015,.125,.105,0,0),
         (.08,.16,.13,-.01,0),(.16,.115,.10,-.02,0),(.195,.035,.03,-.025,0)],"Mustard",p,phase=22.5)
    paper_leaf("Light globe fold",(-.068,-.118,.075),(.040,.006,.12),"Paper",p,rot=(0,rad(-20),0))
    loft("Bulb collar",[(-.115,.065,.055,0,0),(-.065,.085,.075,0,0)],"Cream",p,phase=22.5)
    loft("Bulb screw",[(-.19,.044,.041,0,0),(-.16,.067,.059,0,0),(-.11,.064,.055,0,0)],"Teal",p,phase=22.5)
    for z in (-.13,-.16):
        cone("Bulb screw ridge",(0,0,z),.07,.07,.013,"Cream",p,verts=8)
    return p


def hint():
    b=bulb()
    animate(b,"nod",13,1)
    for i,angle in enumerate((25,90,155)):
        a=rad(angle)
        p=star("Idea sparkle",(.225*math.cos(a),0,.08+.225*math.sin(a)),.038,"Cream")
        animate(p,"sparkle",.28,0,i*.7)
    return "Warm faceted idea bulb with three cream sparkle rays", "Bulb nods and its idea sparkles twinkle in sequence"


def end_experiment():
    clipboard=empty("Clipboard",(0,0,0))
    board=prism("Clipboard board",[(-.15,-.17),(-.12,-.205),(.13,-.19),(.16,-.15),(.145,.18),(.11,.205),(-.13,.195),(-.155,.16)],.075,"Coral",clipboard)
    sheet=prism("Paper",[(-.12,-.16),(.115,-.16),(.12,.12),(.075,.165),(-.115,.16)],.015,"Paper",clipboard,y=-.048)
    prism("Turned paper corner",[(.075,.165),(.075,.12),(.12,.12)],.019,"Cream",clipboard,y=-.060)
    box("Clipboard clip",(-.01,-.055,.18),(.135,.035,.065),"Mustard",clipboard,bevel=.016,rot=(0,rad(-5),0))
    tick=check("Completion tick",(0,-.066,.005),.65,"Teal",clipboard)
    for z in (-.09,-.135):
        box("Result line",(0,-.052,z),(.15,.012,.012),"Cream",clipboard)
    animate(tick,"stamp",.045,1)
    animate(clipboard,"rock",6,1)
    return "Coral results clipboard with a paper sheet and teal completion tick", "Completed result receives a confident check-mark stamp"


def workbench():
    bench_parts()
    f=flask("BenchFlask",(.085,0,.168),"Coral",scale=.43)
    block=box("Folded lab notebook",(-.105,-.01,.115),(.15,.16,.045),"Mustard",bevel=.013,rot=(0,0,rad(-9)))
    animate(f,"hop",.045,2)
    animate(block,"rock",9,1)
    return "Cream and teal workbench with a flask and mustard notebook", "Flask gives a little welcoming hop and notebook tilts"


def electrons():
    nucleus=empty("Nucleus",(0,0,0))
    for i,(x,y,z) in enumerate(((-.035,0,0),(.035,0,.025),(0,-.035,-.04))):
        sphere("Nucleus bead",(x,y,z),.066,"Coral" if i%2==0 else "Mustard",nucleus)
    for i,angle in enumerate((0,60,120)):
        orbit=empty("ElectronOrbit",(0,0,0))
        orbit.rotation_euler[1]=rad(angle)
        ribbon=ring("Orbit ribbon",.24,.018,"Teal",orbit,steps=12)
        ribbon.scale=(1,.6,.56)
        ellipse=empty("EllipseSpace",(0,0,0),orbit)
        ellipse.scale=(1,1,.56)
        motion=empty("ElectronMotion",(0,0,0),ellipse)
        motion.rotation_euler.y=i*2.1
        sphere("Electron bead",(.24,0,0),.035,"Paper",motion)
        animate(motion,"orbit",360,1,i*2.1)
    animate(nucleus,"rock",10,2)
    return "Sculptural coral nucleus with three cream electrons on teal paths", "Electrons orbit the nucleus at staggered phases; decorative symbol, not a scientific model"


def curved_arrow_mesh(name, parent, color, start, end, radius, half_width,
                      head_length, head_half_width, center_z=0, mirrored=False):
    """One continuous outline: the arrowhead joins the shaft on its final tangent."""
    steps=18
    angles=[rad(start+(end-start)*i/steps) for i in range(steps+1)]
    outer=[((radius+half_width)*math.cos(a),center_z+(radius+half_width)*math.sin(a)) for a in angles]
    inner=[((radius-half_width)*math.cos(a),center_z+(radius-half_width)*math.sin(a)) for a in reversed(angles)]
    a=angles[-1]
    direction=1 if end>start else -1
    tangent=Vector((-math.sin(a)*direction,math.cos(a)*direction))
    radial=Vector((math.cos(a),math.sin(a)))
    base=Vector((radius*math.cos(a),center_z+radius*math.sin(a)))
    points=outer+[tuple(base+radial*head_half_width),tuple(base+tangent*head_length),
                  tuple(base-radial*head_half_width)]+inner
    if mirrored: points=[(-x,z) for x,z in points]
    obj=prism(name,points,.065,color,parent)
    # A single watertight mesh, with broad front/side planes and a slim folded edge.
    # The head is part of the same perimeter, so it cannot float over or cut into the stem.
    bpy.context.view_layer.objects.active=obj
    obj.select_set(True)
    bevel=obj.modifiers.new("Folded arrow edge","BEVEL")
    bevel.width=.007
    bevel.segments=1
    bevel.limit_method="ANGLE"
    bevel.angle_limit=rad(30)
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    for polygon in obj.data.polygons: polygon.use_smooth=False
    return obj


def arrow_icon(name, mirrored=False, color="Teal"):
    p=empty(name,(0,0,0))
    # A return hook: curved tail at the bottom, horizontal arrow pointing left at the top.
    # Redo mirrors the complete silhouette rather than rotating or overlaying a second head.
    curved_arrow_mesh("Continuous return arrow",p,color,-145,90,.17,.033,.14,.065,
                      center_z=-.02,mirrored=mirrored)
    return p


def undo():
    p=arrow_icon("UndoCurl")
    animate(p,"turn_return",-12,1)
    return "Continuous teal return arrow with a clear left-pointing head", "Arrow turns slightly backward and gently returns"


def redo():
    p=arrow_icon("RedoCurl",True,"Coral")
    animate(p,"turn_return",12,1)
    return "Continuous coral return arrow, exactly mirroring Undo with a right-pointing head", "Arrow turns slightly forward and gently returns"


def reset():
    p=empty("ResetLoop",(0,0,0))
    curved_arrow_mesh("Continuous reset ring",p,"Mustard",25,-270,.19,.028,.118,.057)
    sprout=empty("FreshSprout",(0,0,-.025))
    sprout.scale=(.68,)*3
    loft("Sprout stem",[(-.09,.018,.014,0,0),(.005,.015,.012,-.008,0),
                         (.09,.009,.009,.012,0)],"Teal",sprout,sides=5,phase=18)
    paper_leaf("Left new leaf",(-.038,-.008,.025),(.083,.023,.12),"Mint",sprout,
               rot=(0,rad(-58),rad(-8)))
    paper_leaf("Right new leaf",(.039,-.012,.07),(.074,.023,.115),"Teal",sprout,
               rot=(0,rad(52),rad(7)))
    animate(p,"orbit",360,1)
    animate(sprout,"grow",.16,2)
    return "Clockwise mustard circular arrow with a tangent head and a clear center around a small mint sprout", "Loop completes one clockwise turn while the separate sprout grows"


def undock():
    loft("Dock base",[(-.215,.12,.075,0,0),(-.195,.19,.13,0,0),(-.135,.17,.115,0,0)],"Teal",phase=22.5)
    for x in (-.11,.11):
        loft("Dock cradle jaw",[(-.155,.034,.08,x,0),(-.10,.037,.075,x,0),
             (-.045,.024,.055,x*.86,0)],"Cream",sides=6)
    sample=empty("LiftingSample",(0,0,.035))
    sphere("Sample center",(0,0,0),.075,"Coral",sample)
    for x,z in ((-.12,.055),(.12,.055)):
        tube("Sample bond",(0,0,0),(x,0,z),.022,"Cream",sample)
        sphere("Sample satellite",(x,0,z),.048,"Mustard",sample)
    arrow=prism("Lift arrow",[(-.025,.16),(.025,.16),(.025,.23),(.07,.23),(0,.30),(-.07,.23),(-.025,.23)],.035,"Mint")
    animate(sample,"rise",.065,2)
    animate(arrow,"rise",.025,2)
    return "Coral molecular sculpture lifting from a cream and teal docking cradle", "Sample lifts clear of its cradle beneath an upward arrow"


def compare():
    loft("Comparison plinth",[(-.235,.18,.085,0,0),(-.205,.225,.115,0,0),
         (-.18,.19,.09,0,0)],"Cream",phase=22.5)
    for x in (-.14,.14):
        tube("Comparison support",(x,0,-.18),(x,0,-.075),.02,"Ink")
    left=empty("LeftComparison",(-.14,0,.02))
    right=empty("RightComparison",(.14,0,.02))
    sphere("Round sample",(0,0,0),.09,"Coral",left,subdivisions=1)
    box("Square sample",(0,0,0),(.16,.14,.16),"Teal",right,bevel=.026,rot=(rad(8),rad(-12),rad(7)))
    for z in (.18,.225):
        box("Equals bar",(0,0,z),(.095,.035,.018),"Mustard")
    animate(left,"hop",.06,2,0)
    animate(right,"hop",.06,2,math.pi)
    return "Two differently shaped specimens on a shared cream stand", "The two specimens take alternating turns presenting themselves"


def save_discovery():
    loft("Discovery archive",[(-.20,.15,.105,0,0),(-.16,.19,.145,0,0),
         (.045,.18,.14,-.01,0),(.10,.15,.115,-.015,0)],"Teal",phase=22.5)
    box("Archive foot",(0,0,-.205),(.29,.21,.035),"Ink",bevel=.009)
    box("Archive slot",(-.01,-.126,.055),(.22,.026,.041),"Ink",bevel=.009)
    label=prism("Archive label",[(-.075,-.03),(.068,-.027),(.08,.025),(-.065,.032)],.013,"Cream",y=-.143)
    label.location.z=-.075
    card=empty("DiscoveryCard",(0,0,.145))
    prism("Filed card",[(-.115,-.09),(.105,-.09),(.118,.06),(.09,.095),(-.11,.085)],.035,"Paper",card)
    star("Card discovery star",(0,-.026,.015),.055,"Mustard",card)
    animate(card,"file",.085,2)
    return "Teal discovery archive receiving a cream star-marked specimen card", "Discovery card settles into the archive then rises for the next loop"


def skip_tour():
    for x in (-.085,.085):
        p=empty("ForwardChevron",(x,0,0))
        outline=[(-.065,-.16),(.09,0),(-.065,.16),(-.12,.105),(-.025,0),(-.12,-.105)]
        vertices=[(a,-.065 if i in (1,4) else -.025,b) for i,(a,b) in enumerate(outline)]
        vertices += [(a,.035,b) for a,b in outline]
        # Two deliberately pitched paper faces meet at the central fold.
        faces=[(0,1,4,5),(1,2,3,4),(11,10,7,6),(10,9,8,7)]
        faces += [(i,i+6,(i+1)%6+6,(i+1)%6) for i in range(6)]
        mesh=bpy.data.meshes.new("Folded skip mesh");mesh.from_pydata(vertices,[],faces);mesh.update()
        obj=bpy.data.objects.new("Skip ribbon",mesh);bpy.context.collection.objects.link(obj)
        finish(obj,obj.name,"Coral" if x<0 else "Mustard",p)
        animate(p,"nudge",.045,0,x*12)
    return "Two thick coral and mustard chevrons with a visible central paper fold", "Chevrons step forward in a quick sequential invitation"


def water_tour():
    p=empty("WaterDrop",(0,0,0))
    # Broad unequal planes and a leaning tip give the droplet a cut-paper silhouette.
    loft("Faceted water drop",[(-.19,.052,.051,-.026,0),(-.13,.133,.107,-.025,.006),
                                (-.015,.162,.118,-.012,.012),(.085,.108,.081,.018,.012),
                                (.19,.044,.040,.061,.003),(.285,.005,.005,.088,-.009)],
         "Teal",p,sides=7,phase=12)
    paper_leaf("Drop highlight",(-.078,-.106,.015),(.033,.012,.112),"Paper",p,
               rot=(0,rad(-16),rad(-8)))
    ripple=ring("Water ripple",.17,.022,"Mint",steps=10)
    ripple.rotation_euler[0]=rad(90)
    ripple.scale=(1.10,1,.76)
    ripple.location.x=-.016
    ripple.location.z=-.21
    animate(p,"squish",.10,2)
    return "Leaning teal water droplet with broad cut planes and a folded paper glint", "Water droplet bounces softly and squashes on its mint ripple"


def hints():
    book=empty("HintsBook",(0,0,-.02))
    box("Book spine",(0,.012,0),(.046,.10,.34),"Coral",book,bevel=.012)
    left=empty("LeftBookHinge",(-.015,0,0),book)
    right=empty("RightBookHinge",(.015,0,0),book)
    left.rotation_euler[2]=rad(16)
    right.rotation_euler[2]=rad(-20)
    for side,p in ((-1,left),(1,right)):
        prism("Book cover",[(side*.005,-.17),(side*.17,-.153),(side*.184,.145),(side*.014,.177)],
              .055,"Teal",p,y=.014)
        prism("Cream page block",[(side*.012,-.143),(side*.163,-.129),(side*.166,.128),(side*.015,.15)],
              .028,"Cream",p,y=-.025)
        # Thick paper folds over a raised center crease; both open wings form a visible V.
        columns=((.014,-.045,-.142,.148),(.084,-.062,-.139,.153),(.163,-.032,-.127,.128))
        front=[(side*x,y,z) for x,y,low,high in columns for z in (low,high)]
        vertices=front+[(x,y+.012,z) for x,y,z in front]
        faces=[(0,2,3,1),(2,4,5,3),(6,7,9,8),(8,9,11,10)]
        border=(0,2,4,5,3,1)
        for i,a in enumerate(border):
            b=border[(i+1)%len(border)]
            faces.append((b,a,a+6,b+6))
        if side<0:faces=[tuple(reversed(face)) for face in faces]
        mesh=bpy.data.meshes.new("Folded book page mesh")
        mesh.from_pydata(vertices,[],faces);mesh.update()
        page=bpy.data.objects.new("Folded thick page",mesh);bpy.context.collection.objects.link(page)
        finish(page,page.name,"Paper",p)
        for z,width in ((.047,.087),(-.019,.066)):
            box("Printed suggestion",(side*.082,-.065,z),(width,.006,.014),"Cream",p,bevel=0)
        for y in (-.016,-.005):
            box("Layered page edge",(side*.166,y,-.006),(.006,.004,.24),"Paper",p,bevel=0)
    box("Coral page marker",(.115,-.016,-.178),(.03,.014,.064),"Coral",right,
        rot=(0,rad(-7),rad(-4)))
    bookmark=star("Helpful star",(0,-.06,.215),.06,"Mustard")
    animate(left,"open",-20,2)
    animate(right,"open",20,2)
    animate(bookmark,"sparkle",.2,0)
    return "V-fold teal hint book with thick creased paper, uneven covers and a golden guiding star", "Book pages fan open while its guiding star twinkles"


def move_bench():
    p=empty("MovableBench",(0,0,0))
    bench_parts(p)
    for side in (-1,1):
        arrow=prism("Move direction",[(.0,-.035),(.07,-.035),(.07,-.075),(.14,0),(.07,.075),(.07,.035),(0,.035)],.04,"Mustard")
        arrow.location=(side*.18,-.015,.16)
        if side<0:arrow.rotation_euler[1]=math.pi
    animate(p,"slide",.065,0)
    return "A miniature workbench between two mustard directional arrows", "Bench glides left then right to demonstrate repositioning"


def hand(name, loc, color, mirror=False):
    p=empty(name,loc)
    side=-1 if mirror else 1
    loft("Mitten palm",[(-.077,.043,.031,-.004*side,0),(-.035,.061,.039,.004*side,0),
                         (.026,.058,.034,.009*side,-.003),(.066,.047,.027,.010*side,-.004)],
         color,p,sides=6,phase=30)
    for x,h,width,lean in ((-.041,.092,.014,-.017),(-.012,.126,.016,-.004),
                           (.021,.109,.015,.009),(.048,.077,.013,.016)):
        loft("Tapered folded finger",[(0,width,.026,0,0),
                                       (h*.50,width*.92,.024,lean*.35*side,-.007),
                                       (h*.86,width*.75,.020,lean*side,-.017),
                                       (h,width*.35,.011,lean*1.1*side,-.024)],
             color,p,loc=(x*side,0,.046),sides=6,phase=30)
    loft("Mitten thumb",[(0,.021,.028,0,0),(.042,.022,.024,-.027*side,-.007),
                          (.079,.014,.018,-.037*side,-.015),(.09,.007,.010,-.034*side,-.019)],
         color,p,loc=(-.05*side,0,-.019),sides=6,phase=30)
    loft("Cuff",[(-.112,.053,.042,-.004*side,.002),(-.085,.060,.044,-.002*side,.002),
                 (-.076,.054,.039,0,0)],"Cream",p,sides=6,phase=30)
    return p


def swap_hands():
    left=hand("LeftHand",(-.12,0,-.025),"Coral")
    right=hand("RightHand",(.12,0,-.025),"Teal",True)
    for x,sgn in ((-.04,1),(.04,-1)):
        arrow=prism("Swap arrow",[(-.06,-.015),(.025,-.015),(.025,-.04),(.075,0),(.025,.04),(.025,.015),(-.06,.015)],.025,"Mustard")
        arrow.location=(x,-.06,.245 if sgn==1 else -.19)
        if sgn<0:arrow.rotation_euler[1]=math.pi
    animate(left,"wave",18,1,0)
    animate(right,"wave",-18,1,math.pi)
    return "Coral and teal sculpted hands with tapered palms, curled paper fingers and opposing swap arrows", "Left and right hands wave in alternating greeting"


def trash():
    # The presentation's cosmetic intake follows this authored point after fitting/export.
    empty("IntakeAnchor", (.006, 0, .035))
    # Taller, slightly narrower classic-bin proportions retain the broad paper
    # planes and real cavity. The lid keeps its shallow folded dome profile.
    n=8;phase=rad(22.5);vertices=[];radial=.9
    body_height=lambda z:1.2*(z+.025)-.025
    rings=[(-.18,.13,.112,-.004),(-.12,.181,.151,-.006),(-.025,.194,.160,0),
           (.075,.165,.142,.006),(.075,.142,.119,.006),(-.145,.105,.088,-.004)]
    for z,rx,ry,offset in rings:
        vertices += [(radial*(offset+rx*math.cos(phase+i*math.tau/n)),
                      radial*ry*math.sin(phase+i*math.tau/n),body_height(z)) for i in range(n)]
    faces=[]
    for row in range(len(rings)-1):
        for i in range(n):
            j=(i+1)%n;faces.append((row*n+i,row*n+j,(row+1)*n+j,(row+1)*n+i))
    faces.append(tuple((len(rings)-1)*n+i for i in range(n)))
    faces.append(tuple(reversed(range(n))))
    mesh=bpy.data.meshes.new("Hollow bellied paper can mesh");mesh.from_pydata(vertices,[],faces);mesh.update()
    obj=bpy.data.objects.new("Hollow eight-plane paper can",mesh);bpy.context.collection.objects.link(obj)
    finish(obj,obj.name,"Teal")
    obj.data.materials.append(MATERIALS["Ink"])
    obj.data.materials.append(MATERIALS["Mint"])
    for poly in obj.data.polygons:
        if 3*n<=poly.index<4*n:poly.material_index=2
        elif poly.index>=4*n:poly.material_index=1
    for rib_index in range(4):
        angle=rad(45+rib_index*90)
        verts=[]
        for z,rx,ry,offset in ((-.13,.1725,.1445,-.0057),(-.025,.194,.160,0),(.050,.17225,.1465,.0045)):
            for width,bump in ((-.042,.004),(0,.012),(.042,.004)):
                a=angle+width
                # The support is a flat octagon face, not the circumscribed ellipse.
                face_radius=math.cos(rad(22.5))/math.cos(width)
                verts.append((radial*(offset+(rx*face_radius+bump)*math.cos(a)),
                              radial*(ry*face_radius+bump)*math.sin(a),body_height(z)))
        ribbon_faces=[]
        for row in range(2):
            for col in range(2):
                a=row*3+col;ribbon_faces.append((a,a+1,a+4,a+3))
        rib_mesh=bpy.data.meshes.new("Folded rib mesh")
        rib_mesh.from_pydata(verts,[],ribbon_faces);rib_mesh.update()
        rib=bpy.data.objects.new("Broad folded mint rib",rib_mesh);bpy.context.collection.objects.link(rib)
        finish(rib,rib.name,"Mint")
    foot=[(-.194,.128,.112,-.004,0),(-.177,.138,.119,-.004,0)]
    loft("Clipped cream can foot",[(body_height(z),rx*radial,ry*radial,ox*radial,oy*radial)
          for z,rx,ry,ox,oy in foot],
         "Cream",sides=8,phase=22.5)
    for side in (-1,1):
        handle=prism("Folded side carry handle",[(0,.053),(.063,.039),(.074,-.015),
            (.019,-.025),(.013,0),(.044,.006),(.039,.023),(0,.026)],.042,"Cream")
        handle.scale=(.72,radial,1)
        handle.location=(side*.17*radial,0,body_height(.005))
        if side<0:handle.rotation_euler.z=math.pi
    pivot=empty("LidHinge",(.006*radial,.139*radial,body_height(.075)+.017))
    lid=[(-.012,.179,.157,0,0),(.011,.185,.163,0,0),
         (.046,.143,.125,-.014,.007),(.064,.058,.051,-.022,.011)]
    loft("Low folded cream dome lid",[(z,rx*radial,ry*radial,ox*radial,oy*radial)
          for z,rx,ry,ox,oy in lid],
         "Cream",pivot,loc=(0,-.139*radial,0),sides=8,phase=22.5)
    grip=prism("Oversized angular lid grip",[(-.058,.050),(-.057,.094),(-.035,.120),
          (.043,.112),(.062,.088),(.060,.047),(.035,.047),(.036,.079),
          (.026,.088),(-.025,.093),(-.034,.081),(-.033,.050)],
          .036,"Mustard",pivot,y=-.129)
    grip.scale=(radial,radial,1)
    box("Broad rear hinge fold",(.006*radial,.139*radial,body_height(.075)+.007),
        (.078*radial,.032*radial,.041),"Ink",bevel=0)
    animate(pivot,"open",-80,0)
    return "Tall bellied eight-plane teal paper bin with a deep cavity, four folded ribs, compact handles and a cream dome lid", "The hinged dome tips open invitingly, then reseats; Ready/Cancel/Dispose are separate actions"


BUILDERS = {
    "Home": home, "Toolkit": toolkit, "ConfirmBench": confirm_bench,
    "Experiments": experiments, "Hint": hint, "EndExperiment": end_experiment,
    "Workbench": workbench, "Electrons": electrons, "Undo": undo, "Redo": redo,
    "Reset": reset, "Undock": undock, "Compare": compare,
    "SaveDiscovery": save_discovery, "SkipTour": skip_tour, "WaterTour": water_tour,
    "Hints": hints, "MoveBench": move_bench, "SwapHands": swap_hands, "Trash": trash,
}


def set_key(obj, frame):
    for prop in ("location", "rotation_euler", "scale"):
        obj.keyframe_insert(data_path=prop, frame=frame, group="Sculpture motion")


def transforms(obj):
    return (obj.location.copy(), obj.rotation_euler.copy(), obj.scale.copy())


def restore(obj, rest):
    obj.location, obj.rotation_euler, obj.scale = rest


def ease(t):
    return t*t*(3-2*t)


def opening(t):
    # Zero at either seam, with a generous readable hold in the middle.
    if t < .26:return ease(t/.26)
    if t > .72:return ease((1-t)/.28)
    return 1


def author_animation(name, rig, rests, fit):
    scene=bpy.context.scene
    ranges=dict(RANGES)
    if name=="Trash":ranges.update(TRASH_RANGES)
    for clip,(first,last) in ranges.items():
        for frame in range(first,last+1):
            t=(frame-first)/(last-first)
            for obj,rest in rests.items():restore(obj,rest)
            if clip=="Idle":
                rig.location.z=.009*math.sin(t*math.tau)
                rig.rotation_euler.z=rad(9)*math.sin(t*math.tau)
                rig.rotation_euler.x=rad(2)*math.sin(t*math.tau)
            elif clip=="Hover":
                rig.location.z=.005*math.sin(t*math.tau)
                for obj,kind,amount,axis,phase in HOVER:
                    wave=math.sin(t*math.tau)
                    pulse=math.sin(t*math.pi)**2
                    if kind=="open":obj.rotation_euler[axis]+=rad(amount)*opening(t)
                    elif kind in ("rock","nod"):obj.rotation_euler[axis]+=rad(amount)*wave
                    elif kind=="turn_return":obj.rotation_euler[axis]+=rad(amount)*pulse
                    elif kind=="orbit":obj.rotation_euler[axis]+=rad(amount)*t
                    elif kind in ("rise","hop"):obj.location[axis]+=amount*(math.sin(t*math.pi)**2 if not phase else math.sin(t*math.tau)**2)
                    elif kind=="bubble":
                        obj.location[axis]+=amount*math.sin(t*math.tau+phase)*pulse
                        obj.scale*=1+.18*pulse
                    elif kind=="sparkle":obj.scale*=1+amount*pulse*math.sin(t*math.tau*2+phase)**2
                    elif kind=="stamp":obj.location[axis]-=amount*opening(t)
                    elif kind=="grow":obj.scale[axis]*=1+amount*pulse
                    elif kind=="file":obj.location[axis]-=amount*opening(t)
                    elif kind=="nudge":obj.location[axis]+=amount*pulse*(.6+.4*math.sin(t*math.tau+phase))
                    elif kind=="slide":obj.location[axis]+=amount*wave
                    elif kind=="squish":
                        obj.location.z+=.035*pulse
                        obj.scale.z*=1-amount*math.sin(t*math.tau)**2
                        obj.scale.x*=1+amount*.5*math.sin(t*math.tau)**2
                    elif kind=="wave":obj.rotation_euler[axis]+=rad(amount)*math.sin(t*math.tau*2)*pulse
            elif clip=="Activate":
                # Whole miniature anticipates, springs, then pinches away with its bubble.
                pop=(1+.1*math.sin(t/.30*math.pi)) if t<.30 else max(.01,(1-ease((t-.30)/.70)))
                rig.scale=(fit*pop,)*3
                rig.location.z=.025*math.sin(t*math.pi)
                rig.rotation_euler.y=rad(15)*math.sin(t*math.pi)
            elif name=="Trash":
                lid=next(o for o in rests if o.name=="LidHinge")
                if clip=="Ready":fraction=ease(t)
                elif clip=="Cancel":fraction=1-ease(t)
                else:
                    # Object suction belongs to the presenter. Keep lid wide open while
                    # it enters, then close before the external shell pops.
                    fraction=1 if t<.48 else 1-ease(min(1,(t-.48)/.40))
                    rig.location.z=-.009*math.sin(t*math.pi)
                lid.rotation_euler.x=rad(-108)*fraction
            for obj in rests:set_key(obj,frame)
    scene.frame_start=1
    scene.frame_end=300 if name=="Trash" else 219
    for clip,(first,last) in ranges.items():
        marker=scene.timeline_markers.new(clip,frame=first)
        marker.camera=None
    scene.frame_set(1)
    return ranges


def prepare_scene(name):
    global FLOAT, MATERIALS, HOVER
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for datablocks in (bpy.data.actions,bpy.data.meshes,bpy.data.materials,bpy.data.cameras,bpy.data.lights):
        for item in list(datablocks):
            if item.users==0:datablocks.remove(item)
    HOVER=[]
    MATERIALS={}
    for color,rgba in PALETTE.items():
        material=bpy.data.materials.new("Bubble_"+color)
        material.diffuse_color=rgba
        material.use_nodes=True
        bsdf=material.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value=rgba
        bsdf.inputs["Roughness"].default_value=.78
        MATERIALS[color]=material
    FLOAT=None
    root=empty("Icon")
    FLOAT=empty("Float",parent=root)
    root["icon_id"]=name
    root["style"]="Original paper-fold miniature; chunky tapered volumes, broad planes, matte color blocks"
    return root,FLOAT


def join_static_siblings():
    """One renderer per rigid sculpture, without losing a moving-part pivot."""
    moving={obj for obj,*_ in HOVER}
    groups={}
    for obj in list(bpy.context.scene.objects):
        if obj.type=="MESH" and obj not in moving:
            groups.setdefault(obj.parent,[]).append(obj)
    for parent,objects in groups.items():
        if len(objects)<2:continue
        bpy.ops.object.select_all(action="DESELECT")
        for obj in objects:obj.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.object.join()
        objects[0].name="Sculpture_"+(parent.name if parent else "Root")
        objects[0].data.name=objects[0].name+"_Mesh"


def author(name,builder):
    root,rig=prepare_scene(name)
    description,motion=builder()
    join_static_siblings()
    scene=bpy.context.scene
    scene.render.fps=FPS
    scene.unit_settings.system="METRIC"
    scene.unit_settings.scale_length=1
    bpy.context.view_layer.update()
    objects=list(scene.objects)
    mesh_objects=[o for o in objects if o.type=="MESH"]
    radius=max((o.matrix_world @ v.co).length for o in mesh_objects for v in o.data.vertices)
    fit=.325/radius
    rig.scale=(fit,)*3
    bpy.context.view_layer.update()
    rests={o:transforms(o) for o in objects if o!=root}
    ranges=author_animation(name,rig,rests,fit)
    # Opening hinges may extend much farther than a closed rest pose. Validate
    # every baked frame, then fit the entire miniature using the unanimated root.
    # This preserves every local pivot and every authored transform animation.
    animated_radius=0
    for frame in range(scene.frame_start,scene.frame_end+1):
        scene.frame_set(frame)
        for obj in mesh_objects:
            world=obj.matrix_world
            animated_radius=max(animated_radius,max((world @ v.co).length for v in obj.data.vertices))
    animation_fit=min(1,.43/animated_radius)
    root.scale=(animation_fit,)*3
    animated_radius*=animation_fit
    if animated_radius>.430001:
        raise ValueError(name+" animated geometry exceeds bubble safety radius")
    scene.frame_set(1)
    tris=0
    for obj in mesh_objects:
        obj.data.calc_loop_triangles()
        tris+=len(obj.data.loop_triangles)
    root["triangle_count"]=tris
    root["hover_action"]=motion
    root["clip_ranges"]=json.dumps(ranges)
    # Make source files pleasant to inspect immediately in Blender.
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=="VIEW_3D":
                area.spaces.active.shading.type="MATERIAL"
                area.spaces.active.region_3d.view_distance=1.5
    blend=SOURCE/(name+".blend")
    fbx=EXPORT/(name+".fbx")
    bpy.ops.wm.save_as_mainfile(filepath=str(blend),check_existing=False)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active=root
    bpy.ops.export_scene.fbx(
        filepath=str(fbx),use_selection=True,object_types={"EMPTY","MESH"},
        axis_forward="-Z",axis_up="Y",global_scale=1.0,
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
        use_mesh_modifiers=True,mesh_smooth_type="FACE",use_triangles=True,
        add_leaf_bones=False,bake_anim=True,bake_anim_use_all_bones=False,
        bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,bake_anim_step=1.0,bake_anim_simplify_factor=0,
        path_mode="AUTO",embed_textures=False,
    )
    return {
        "name":name,"description":description,"hoverAction":motion,
        "sourcePath":str(blend.relative_to(REPO)),"modelPath":str(fbx.relative_to(REPO)),
        "triangles":tris,"meshCount":len(mesh_objects),"restRadius":.325*animation_fit,
        "animatedRadius":animated_radius,"animationFit":animation_fit,
        "animationFps":FPS,"clips":[
            {"name":clip,"firstFrame":first,"lastFrame":last,"loop":clip in ("Idle","Hover")}
            for clip,(first,last) in ranges.items()],
    }


def main():
    SOURCE.mkdir(parents=True,exist_ok=True)
    EXPORT.mkdir(parents=True,exist_ok=True)
    # Do not create .blend1 churn on a deterministic regeneration.
    bpy.context.preferences.filepaths.save_version=0
    parser=argparse.ArgumentParser(description="Regenerate authored bubble miniatures")
    parser.add_argument("--only",nargs="+",choices=list(BUILDERS),help="Regenerate selected models, retaining the rest of the existing manifest")
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    selected=set(args.only) if args.only else set(BUILDERS)
    existing={}
    if selected!=set(BUILDERS):
        manifest_path=SOURCE/"manifest.json"
        if not manifest_path.exists(): raise ValueError("Run a full generation before using --only")
        existing={icon["name"]:icon for icon in json.loads(manifest_path.read_text())["icons"]}
        if set(existing)!=set(BUILDERS): raise ValueError("Partial generation requires a complete existing icon manifest")
    records=[author(name,builder) if name in selected else existing[name] for name,builder in BUILDERS.items()]
    manifest={
        "schemaVersion":1,"generator":"tools/art/bubble_icons.py","fps":FPS,
        "coordinateSystem":"Blender Z up, front -Y; FBX export forward -Z, up Y",
        "bubbleRadius":.5,"iconRestRadius":.325,"iconAnimatedRadiusMaximum":.43,
        "intendedBubbleDiameterMeters":.065,
        "materials":[{"name":"Bubble_"+name,"color":list(rgba)} for name,rgba in PALETTE.items()],
        "animationNotes":[
            "Idle and Hover have matching endpoint poses; no skeletal animation is used.",
            "Activate includes miniature shrink; shell pop and audio are presenter effects.",
            "Trash Ready holds the lid open; Cancel reseats it without disposing anything.",
            "Trash Dispose reserves its first half for external held-object shrink/suction.",
            "Electron icon is decorative, not a scientific depiction of an atom.",
        ],
        "icons":records,
    }
    (SOURCE/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n")
    print("BUBBLE_LIBRARY_COMPLETE "+json.dumps({
        "icons":len(records),"regeneratedIcons":[name for name in BUILDERS if name in selected],
        "triangles":sum(r["triangles"] for r in records),
        "maxTriangles":max(r["triangles"] for r in records),
        "manifest":str(SOURCE/"manifest.json")}))


if __name__=="__main__":
    main()
