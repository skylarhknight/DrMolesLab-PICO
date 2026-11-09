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
# Match the approved Village Lab study. This namespace never overwrites the
# earlier Bubble_* materials or any Tool_*/Dr. Mole/workbench material.
PALETTE_HEX = {
    "Cream": "#fff1cc", "Paper": "#fff9e8", "Leaf": "#668447", "Mint": "#b6d5a4",
    "Peach": "#edaa7b", "Berry": "#b9565c", "Sky": "#a4cad2", "Butter": "#f2cf75",
    "Wood": "#bc8658", "WoodLight": "#dab17c", "Ink": "#414f38", "Plum": "#664754",
}
PALETTE = {name: tuple(int(value[i:i+2], 16)/255 for i in (1, 3, 5))+(1,)
           for name, value in PALETTE_HEX.items()}
MATERIAL_PREFIX = "VillageBubble_"


def linear_color(rgba):
    return tuple(v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4
                 for v in rgba[:3]) + (rgba[3],)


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
    # Low-sided pottery and soft carved edges retain dimensional toy facets.
    for poly in obj.data.polygons:
        poly.use_smooth = False
    return obj


def box(name, loc, size, color, parent=None, bevel=0.012, rot=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        mod = obj.modifiers.new("Soft carved corner", "BEVEL")
        mod.width = min(bevel, min(size) * 0.38)
        mod.segments = 2
        mod.affect = "EDGES"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if rot:
        obj.rotation_euler = rot
    return finish(obj, name, color, parent)


def sphere(name, loc, radius, color, parent=None, scale=(1, 1, 1), subdivisions=1):
    # Low-poly rounded pottery silhouettes match the Village Lab study.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12 if subdivisions == 1 else 14,
        ring_count=6 if subdivisions == 1 else 8, radius=radius, location=loc)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(obj, name, color, parent)


def loft(name, sections, color, parent=None, loc=(0, 0, 0), sides=8, phase=0):
    """Low-sided pottery/wood silhouette between elliptical profile rings."""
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
    box("Cream toy cottage", (0,0,-.035), (.38,.28,.34), "Cream", bevel=.035)
    prism("Cream cottage gable", [(-.19,.11),(0,.29),(.19,.11)], .28, "Cream")
    prism("Thick berry roof", [(-.235,.105),(-.235,.155),(0,.345),(.235,.155),(.235,.105),(0,.287)], .35, "Berry")
    box("Wood cottage doorstep", (0,-.02,-.224), (.42,.34,.045), "WoodLight", bevel=.016)
    box("Little chimney", (.115,.055,.265), (.055,.06,.13), "Wood", bevel=.01)
    box("Door shadow", (-.015,-.148,-.075), (.137,.018,.235), "Ink", bevel=.02)
    pivot=empty("DoorHinge",(-.078,-.166,-.19))
    box("Rounded wooden door",(.065,0,.113),(.13,.028,.226),"Wood",pivot,bevel=.019)
    sphere("Butter door knob",(.103,-.024,.11),.014,"Butter",pivot)
    for x in (-.137,.137):
        box("Cream window frame",(x,-.147,.045),(.082,.022,.091),"Paper",bevel=.012)
        box("Mint cottage window",(x,-.162,.046),(.061,.012,.067),"Mint",bevel=.008)
        box("Wood window mullion",(x,-.17,.046),(.008,.007,.067),"WoodLight",bevel=.002)
    animate(pivot,"open",-100,2)
    return "Village cream toy cottage with berry roof, mint windows and a rounded wooden door", "The large hinged door opens invitingly, pauses, and closes"


def toolkit():
    box("Peach lunchbox case",(0,0,-.064),(.43,.27,.265),"Peach",bevel=.045)
    box("Wood lunchbox sole",(0,0,-.19),(.405,.25,.035),"Wood",bevel=.012)
    box("Dark lunchbox opening",(0,0,.07),(.36,.22,.014),"Ink",bevel=.025)
    pivot=empty("ToolboxLidHinge",(0,.13,.073))
    box("Peach lunchbox lid",(0,-.13,.018),(.44,.28,.064),"Peach",pivot,bevel=.024)
    # A single open arch leaves real negative space through the carrying handle.
    prism("Carved wood carry handle",[(-.10,.045),(-.10,.13),(-.075,.16),(.075,.16),(.10,.13),(.10,.045),(.066,.045),(.066,.115),(.051,.126),(-.051,.126),(-.066,.115),(-.066,.045)],.045,"Wood",pivot,y=-.13)
    box("Cream case clasp",(0,-.151,.025),(.079,.037,.09),"Cream",bevel=.018)
    tool=empty("RisingSpanner",(-.07,0,.02))
    tool.rotation_euler.y=rad(-12)
    prism("Little leaf spanner",[(-.019,-.065),(.019,-.065),(.023,.095),(.06,.125),(.06,.178),(.027,.203),(.026,.155),(-.026,.155),(-.027,.203),(-.06,.178),(-.06,.125),(-.023,.095)],.036,"Leaf",tool)
    animate(pivot,"open",-80,0)
    animate(tool,"rise",.055,2)
    return "Peach lunchbox toolkit with carved wood carrying arch, cream clasp and leaf-green spanner", "Lid opens while the spanner peeks out"


def bench_parts(parent=None):
    # This is only a navigation miniature; it never modifies the protected workbench tool.
    box("Carved wood bench top",(0,0,.06),(.46,.27,.085),"WoodLight",parent,bevel=.027)
    box("Leaf bench apron",(0,.008,-.005),(.35,.19,.07),"Leaf",parent,bevel=.014)
    for x in (-.15,.15):
        for y in (-.073,.073):
            box("Squat green table leg",(x,y,-.115),(.067,.066,.215),"Leaf",parent,bevel=.016)
    box("Wood front edge",(0,-.135,.06),(.35,.012,.022),"Wood",parent,bevel=.004)


def confirm_bench():
    bench_parts()
    tick=check("Placement check",(0,-.03,.18),.70,"Cream")
    animate(tick,"stamp",.055,2)
    return "Carved wood miniature workbench with stout green legs and a cream placement check", "Check stamps down onto the confirmed bench"


def flask(name, loc, color="Sky", parent=None, scale=1):
    p=empty(name,loc,parent)
    loft("Pottery flask body",[(-.17,.075,.067,0,0),(-.145,.125,.106,0,0),(-.055,.143,.12,0,0),(.02,.125,.105,0,0),(.10,.045,.041,0,0),(.19,.045,.041,0,0)],"Cream",p,sides=12,phase=15)
    loft("Pastel flask contents",[(-.167,.076,.068,0,0),(-.143,.127,.108,0,0),(-.055,.145,.122,0,0),(.018,.128,.108,0,0)],color,p,sides=12,phase=15)
    cone("Leaf flask lip",(0,0,.19),.058,.058,.031,"Leaf",p,verts=12)
    box("Cream flask glint",(-.055,-.112,-.04),(.023,.012,.092),"Paper",p,bevel=.009,rot=(0,rad(-12),0))
    p.scale=(scale,)*3
    return p


def experiments():
    f=flask("ExperimentFlask",(0,0,-.03))
    for x,z,r in ((-.02,.22,.028),(.06,.275,.021),(-.06,.30,.015)):
        bubble=sphere("Floating experiment bubble",(x,0,z),r,"Mint")
        animate(bubble,"bubble",.035,2,x*10)
    animate(f,"rock",9,1)
    return "Sky-blue pottery flask with a cream neck, leaf-green lip and mint bubbles", "Flask swirls gently as three reagent bubbles rise"


def bulb(prefix="Bulb", parent=None):
    p=empty(prefix,(0,0,.02),parent)
    sphere("Butter idea globe",(0,0,.08),.155,"Butter",p,scale=(1,.88,1.12))
    box("Idea globe highlight",(-.06,-.127,.11),(.027,.016,.079),"Paper",p,bevel=.012,rot=(0,rad(-20),0))
    cone("Cream bulb collar",(0,0,-.077),.073,.085,.07,"Cream",p,verts=12)
    cone("Wood bulb base",(0,0,-.145),.049,.065,.08,"Wood",p,verts=12)
    for z in (-.125,-.15):cone("Cream screw ring",(0,0,z),.066,.066,.012,"Cream",p,verts=12)
    return p


def hint():
    b=bulb()
    animate(b,"nod",13,1)
    for i,angle in enumerate((25,90,155)):
        a=rad(angle)
        sparkle=star("Idea sparkle",(.225*math.cos(a),0,.08+.225*math.sin(a)),.038,"Cream")
        animate(sparkle,"sparkle",.28,0,i*.7)
    return "Round butter-yellow idea bulb with a wooden base and cream sparkle rays", "Bulb nods and its idea sparkles twinkle in sequence"


def end_experiment():
    clipboard=empty("Clipboard",(0,0,0))
    box("Wood results clipboard",(0,0,0),(.32,.075,.42),"Wood",clipboard,bevel=.036)
    box("Cream result sheet",(0,-.045,-.01),(.263,.018,.335),"Paper",clipboard,bevel=.018)
    box("Berry clipboard clip",(0,-.056,.185),(.13,.035,.064),"Berry",clipboard,bevel=.018)
    tick=check("Completion tick",(0,-.066,.025),.65,"Leaf",clipboard)
    for z in (-.085,-.132):box("Result line",(0,-.059,z),(.145,.012,.012),"WoodLight",clipboard,bevel=.004)
    animate(tick,"stamp",.045,1)
    animate(clipboard,"rock",6,1)
    return "Rounded wood clipboard with a cream result sheet, berry clip and leaf-green check", "Completed result receives a confident check-mark stamp"


def workbench():
    bench_parts()
    f=flask("BenchFlask",(.085,0,.168),"Sky",scale=.43)
    notebook=box("Little field notebook",(-.11,-.01,.119),(.15,.16,.055),"Peach",bevel=.016,rot=(0,0,rad(-9)))
    animate(f,"hop",.045,2)
    animate(notebook,"rock",9,1)
    return "Small wooden workbench with green legs, a sky-blue flask and peach field notebook", "Flask gives a little welcoming hop and notebook tilts"


def electrons():
    nucleus=empty("Nucleus",(0,0,0))
    for i,(x,y,z) in enumerate(((-.035,0,0),(.035,0,.025),(0,-.035,-.04))):
        sphere("Nucleus bead",(x,y,z),.066,"Berry" if i%2==0 else "Butter",nucleus)
    for i,angle in enumerate((0,60,120)):
        orbit=empty("ElectronOrbit",(0,0,0));orbit.rotation_euler[1]=rad(angle)
        ribbon=ring("Leaf orbital ribbon",.24,.021,"Leaf",orbit,steps=18);ribbon.scale=(1,.6,.56)
        ellipse=empty("EllipseSpace",(0,0,0),orbit);ellipse.scale=(1,1,.56)
        motion=empty("ElectronMotion",(0,0,0),ellipse);motion.rotation_euler.y=i*2.1
        sphere("Electron bead",(.24,0,0),.035,"Cream",motion)
        animate(motion,"orbit",360,1,i*2.1)
    animate(nucleus,"rock",10,2)
    return "Rounded berry-and-butter nucleus with cream electrons on three leaf-green ribbons", "Electrons orbit the nucleus at staggered phases; decorative symbol, not a scientific model"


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
    bevel=obj.modifiers.new("Soft carved arrow edge","BEVEL")
    bevel.width=.007
    bevel.segments=2
    bevel.limit_method="ANGLE"
    bevel.angle_limit=rad(30)
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    for polygon in obj.data.polygons: polygon.use_smooth=False
    return obj


def arrow_icon(name, mirrored=False, color="Berry"):
    p=empty(name,(0,0,0))
    # A return hook: curved tail at the bottom, horizontal arrow pointing left at the top.
    # Redo mirrors the complete silhouette rather than rotating or overlaying a second head.
    curved_arrow_mesh("Continuous return arrow",p,color,-145,90,.17,.033,.14,.065,
                      center_z=-.02,mirrored=mirrored)
    return p


def undo():
    p=arrow_icon("UndoCurl")
    animate(p,"turn_return",-12,1)
    return "Rounded berry return arrow with a clear left-pointing head", "Arrow turns slightly backward and gently returns"


def redo():
    p=arrow_icon("RedoCurl",True,"Berry")
    animate(p,"turn_return",12,1)
    return "Rounded berry return arrow, exactly mirroring Undo with a right-pointing head", "Arrow turns slightly forward and gently returns"


def reset():
    p=empty("ResetLoop",(0,0,0))
    curved_arrow_mesh("Continuous reset ring",p,"Leaf",25,-270,.19,.028,.118,.057)
    sprout=empty("FreshSprout",(0,0,-.025))
    sprout.scale=(.68,)*3
    loft("Sprout stem",[(-.09,.018,.014,0,0),(.005,.015,.012,-.008,0),
                         (.09,.009,.009,.012,0)],"Leaf",sprout,sides=5,phase=18)
    paper_leaf("Left new leaf",(-.038,-.008,.025),(.083,.023,.12),"Mint",sprout,
               rot=(0,rad(-58),rad(-8)))
    paper_leaf("Right new leaf",(.039,-.012,.07),(.074,.023,.115),"Leaf",sprout,
               rot=(0,rad(52),rad(7)))
    animate(p,"orbit",360,1)
    animate(sprout,"grow",.16,2)
    return "Clockwise leaf-green circular arrow with a connected tangent head around a small mint sprout", "Loop completes one clockwise turn while the separate sprout grows"


def undock():
    box("Wood cradle pedestal",(0,0,-.185),(.38,.25,.075),"WoodLight",bevel=.025)
    for x in (-.11,.11):box("Cream cradle jaw",(x,0,-.107),(.06,.17,.11),"Cream",bevel=.023)
    sample=empty("LiftingSample",(0,0,.035))
    sphere("Sample center",(0,0,0),.075,"Berry",sample)
    for x,z in ((-.12,.055),(.12,.055)):
        tube("Sample bond",(0,0,0),(x,0,z),.022,"Sky",sample)
        sphere("Sample satellite",(x,0,z),.048,"Paper",sample)
    arrow=prism("Lift arrow",[(-.025,.16),(.025,.16),(.025,.23),(.07,.23),(0,.30),(-.07,.23),(-.025,.23)],.035,"Leaf")
    animate(sample,"rise",.065,2);animate(arrow,"rise",.025,2)
    return "Berry-and-cream molecular symbol above a rounded wooden docking cradle", "Sample lifts clear of its cradle beneath an upward arrow"


def compare():
    box("Wood comparison plinth",(0,0,-.205),(.47,.23,.06),"WoodLight",bevel=.022)
    left=empty("LeftComparison",(-.135,0,-.035));right=empty("RightComparison",(.135,0,-.035))
    for p,color in ((left,"Sky"),(right,"Mint")):
        cone("Little comparison vial",(0,0,.015),.084,.084,.285,color,p,verts=12)
        cone("Wood comparison cork",(0,0,.175),.094,.094,.055,"Wood",p,verts=12)
        box("Cream vial label",(0,-.082,.015),(.108,.014,.083),"Cream",p,bevel=.012)
    for z in (.25,.29):box("Comparison equal sign",(0,0,z),(.085,.035,.018),"Leaf",bevel=.006)
    animate(left,"hop",.06,2,0);animate(right,"hop",.06,2,math.pi)
    return "Sky-blue and mint specimen vials with wooden corks on a shared wood stand", "The two specimens take alternating turns presenting themselves"


def save_discovery():
    box("Leaf discovery archive",(0,0,-.055),(.35,.25,.31),"Leaf",bevel=.035)
    box("Wood archive foot",(0,0,-.211),(.36,.26,.036),"Wood",bevel=.013)
    box("Archive card slot",(0,-.132,.065),(.23,.014,.035),"Ink",bevel=.008)
    box("Cream archive label",(0,-.135,-.09),(.16,.015,.065),"Cream",bevel=.015)
    card=empty("DiscoveryCard",(0,0,.155))
    box("Cream field card",(0,0,0),(.245,.035,.20),"Paper",card,bevel=.018)
    star("Card discovery star",(0,-.026,.015),.055,"Butter",card)
    animate(card,"file",.085,2)
    return "Rounded leaf-green discovery archive receiving a cream field card with a butter star", "Discovery card settles into the archive then rises for the next loop"


def skip_tour():
    for x in (-.085,.085):
        p=empty("ForwardChevron",(x,0,0))
        o=prism("Chunky forward chevron",[(-.065,-.16),(.09,0),(-.065,.16),(-.12,.105),(-.025,0),(-.12,-.105)],.075,"Peach" if x<0 else "Butter",p)
        bpy.context.view_layer.objects.active=o
        bevel=o.modifiers.new("Soft toy chevron edge","BEVEL");bevel.width=.009;bevel.segments=2
        bpy.ops.object.modifier_apply(modifier=bevel.name)
        animate(p,"nudge",.045,0,x*12)
    return "Two substantial peach and butter forward chevrons with rounded toy edges", "Chevrons step forward in a quick sequential invitation"


def water_tour():
    p=empty("WaterDrop",(0,0,0))
    loft("Soft sky water droplet",[(-.19,.055,.05,0,0),(-.15,.12,.098,0,0),(-.06,.157,.123,0,0),(.04,.14,.112,0,0),(.13,.09,.074,0,0),(.285,.003,.003,0,0)],"Sky",p,sides=12,phase=15)
    box("Cream water glint",(-.063,-.109,.005),(.026,.015,.10),"Paper",p,bevel=.011,rot=(0,rad(-18),0))
    ripple=ring("Mint water ripple",.178,.027,"Mint",steps=20)
    ripple.rotation_euler[0]=rad(90);ripple.scale=(1.10,1,.76);ripple.location.z=-.21
    animate(p,"squish",.10,2)
    return "Soft sky-blue water droplet with a cream glint and a mint ripple", "Water droplet bounces softly and squashes on its mint ripple"


def hints():
    book=empty("HintsBook",(0,0,-.02))
    box("Wood field-guide spine",(0,.012,0),(.05,.10,.34),"Wood",book,bevel=.017)
    left=empty("LeftBookHinge",(-.015,0,0),book)
    right=empty("RightBookHinge",(.015,0,0),book)
    left.rotation_euler[2]=rad(16);right.rotation_euler[2]=rad(-20)
    for side,p in ((-1,left),(1,right)):
        box("Rounded mint book cover",(side*.09,.015,0),(.19,.063,.35),"Mint",p,bevel=.024)
        box("Thick cream page block",(side*.088,-.025,.003),(.157,.035,.302),"Cream",p,bevel=.012)
        box("Paper top page",(side*.086,-.047,.006),(.145,.014,.285),"Paper",p,bevel=.009)
        for z,width in ((.055,.093),(.003,.077),(-.05,.088)):
            box("Printed field-guide hint",(side*.087,-.059,z),(width,.008,.011),"WoodLight",p,bevel=.004)
        for y in (-.019,-.009):
            box("Layered cream page edge",(side*.168,y,0),(.006,.004,.25),"Paper",p,bevel=.002)
    box("Peach cloth bookmark",(.115,-.023,-.177),(.032,.016,.065),"Peach",right,bevel=.008)
    bookmark=star("Helpful star",(0,-.06,.222),.062,"Butter")
    animate(left,"open",-20,2);animate(right,"open",20,2)
    animate(bookmark,"sparkle",.2,0)
    return "Rounded mint field-guide book with thick cream pages, wood spine and a butter guiding star", "Book pages fan open while its guiding star twinkles"


def move_bench():
    p=empty("MovableBench",(0,0,0))
    bench_parts(p)
    for side in (-1,1):
        arrow=prism("Move direction",[(.0,-.035),(.07,-.035),(.07,-.075),(.14,0),(.07,.075),(.07,.035),(0,.035)],.04,"Butter")
        arrow.location=(side*.18,-.015,.16)
        if side<0:arrow.rotation_euler[1]=math.pi
    animate(p,"slide",.065,0)
    return "A miniature workbench between two mustard directional arrows", "Bench glides left then right to demonstrate repositioning"


def hand(name, loc, color, mirror=False):
    p=empty(name,loc);side=-1 if mirror else 1
    box("Rounded mitten palm",(0,0,-.006),(.12,.078,.16),color,p,bevel=.035)
    for x,h in ((-.039,.085),(-.013,.115),(.015,.105),(.040,.075)):
        finger=box("Soft mitten finger",(x*side,-.002,.047+h/2),(.027,.061,h),color,p,bevel=.013)
        finger.rotation_euler.y=rad(x*180*side)
    thumb=box("Little mitten thumb",(-.064*side,-.005,.005),(.04,.07,.10),color,p,bevel=.019)
    thumb.rotation_euler.y=rad(-28*side)
    box("Knitted toy cuff",(0,.002,-.096),(.13,.092,.05),"Mint" if mirror else "Peach",p,bevel=.016)
    return p


def swap_hands():
    left=hand("LeftHand",(-.12,0,-.025),"Cream")
    right=hand("RightHand",(.12,0,-.025),"Cream",True)
    for x,sgn in ((-.04,1),(.04,-1)):
        arrow=prism("Swap arrow",[(-.06,-.015),(.025,-.015),(.025,-.04),(.075,0),(.025,.04),(.025,.015),(-.06,.015)],.03,"Leaf")
        arrow.location=(x,-.06,.245 if sgn==1 else -.19)
        if sgn<0:arrow.rotation_euler[1]=math.pi
    animate(left,"wave",18,1,0);animate(right,"wave",-18,1,math.pi)
    return "Cream toy mittens with peach and mint cuffs and opposing leaf-green swap arrows", "Left and right hands wave in alternating greeting"


def trash():
    # Keep the existing intake coordinate and positive mouth clearance. All meshes
    # follow Float and both the can and lid fit the same measured animation envelope.
    empty("IntakeAnchor",(.006,0,.035))
    n=12;vertices=[]
    rings=[(-.235,.125),(-.205,.134),(.065,.17),(.09,.17),(.09,.145),(-.195,.112)]
    for z,r in rings:
        vertices += [(r*math.cos(i*math.tau/n),r*math.sin(i*math.tau/n),z) for i in range(n)]
    faces=[]
    for row in range(len(rings)-1):
        for i in range(n):
            j=(i+1)%n;faces.append((row*n+i,row*n+j,(row+1)*n+j,(row+1)*n+i))
    faces.append(tuple((len(rings)-1)*n+i for i in range(n)))
    faces.append(tuple(reversed(range(n))))
    mesh=bpy.data.meshes.new("Hollow pottery can mesh");mesh.from_pydata(vertices,[],faces);mesh.update()
    obj=bpy.data.objects.new("Hollow peach village bin",mesh);bpy.context.collection.objects.link(obj)
    finish(obj,obj.name,"Peach")
    obj.data.materials.append(MATERIALS["Ink"]);obj.data.materials.append(MATERIALS["Cream"])
    for poly in obj.data.polygons:
        if 3*n<=poly.index<4*n:poly.material_index=2
        elif poly.index>=4*n:poly.material_index=1
    for i in range(8):
        a=i*math.tau/8
        tube("Cream pottery rib",(.133*math.cos(a),.133*math.sin(a),-.19),(.164*math.cos(a),.164*math.sin(a),.055),.009,"Cream",verts=6)
    cone("Wood can foot",(0,0,-.235),.13,.13,.028,"Wood",verts=12)
    for side in (-1,1):
        box("Wood side handle",(side*.177,0,-.005),(.061,.055,.067),"Wood",bevel=.018)
    pivot=empty("LidHinge",(0,.155,.107))
    cone("Cream pottery lid",(0,-.155,0),.19,.18,.047,"Cream",pivot,verts=16)
    # Open wooden arch, matching the concept's handle without closing the hole.
    prism("Carved wooden lid grip",[(-.055,.021),(-.055,.076),(-.035,.098),(.035,.098),(.055,.076),(.055,.021),(.029,.021),(.029,.064),(.016,.073),(-.016,.073),(-.029,.064),(-.029,.021)],.036,"Wood",pivot,y=-.155)
    box("Dark rear hinge",(0,.154,.094),(.075,.035,.035),"Ink",bevel=.009)
    animate(pivot,"open",-80,0)
    return "Hollow peach pottery bin with cream ribs, a cream lid and carved wooden handles", "The hinged lid tips open invitingly, then reseats; Ready/Cancel/Dispose are separate actions"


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
        material=bpy.data.materials.new(MATERIAL_PREFIX+color)
        material.diffuse_color=linear_color(rgba)
        material.use_nodes=True
        bsdf=material.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value=linear_color(rgba)
        bsdf.inputs["Roughness"].default_value=.78
        bsdf.inputs["Specular IOR Level"].default_value=.25
        MATERIALS[color]=material
    FLOAT=None
    root=empty("Icon")
    FLOAT=empty("Float",parent=root)
    root["icon_id"]=name
    root["style"]="Village Lab; cozy low-poly ceramic and carved wood toys, soft corners, warm pastel blocks"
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
        "style":"Village Lab production icons",
        "materialColorSpace":"sRGB; Blender node colors are explicitly converted to linear",
        "materials":[{"name":MATERIAL_PREFIX+name,"color":list(rgba),"colorHex":PALETTE_HEX[name]}
                     for name,rgba in PALETTE.items()],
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
