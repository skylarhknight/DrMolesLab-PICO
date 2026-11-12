"""Author static, metric Village Lab chemistry-tool skins in Blender.

Blender --background --python tools/art/chemistry_tools.py [-- --only WhyLens VillageGrip]

Geometry is authored in Unity-local coordinates, then mapped to Blender (x,z,y).
Unity presentation uses a 180-degree Y wrapper, validated by the exported axis probes.
No fit-to-bounds step is applied. Grip and VillageGrip are normalized unit-size assets.
Chemistry state, glass, masks, labels, controls and interaction stay runtime-owned.
Guide, Grip and Workbench are protected legacy assets and are never regenerated.
"""

import argparse
import hashlib
import json
import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector


REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "ArtSource/ChemistryTools"
EXPORT = REPO / "Assets/DrMole/Art/ChemistryTools/Models"
PALETTE = {
    "Cream": (0.82, 0.71, 0.51, 1),
    "Coral": (0.78, 0.30, 0.22, 1),
    "Teal": (0.075, 0.43, 0.37, 1),
    "Mustard": (0.91, 0.61, 0.22, 1),
    "Ink": (0.10, 0.14, 0.14, 1),
    "Mint": (0.37, 0.68, 0.47, 1),
    "Paper": (0.97, 0.90, 0.75, 1),
}
# Preserve the legacy palette verbatim: protected furniture and Dr. Mole/Guide
# still reference it. Village materials use distinct IDs, never recolored aliases.
VILLAGE_HEX = {
    "Cream": "fff1cc", "Paper": "fff9e8", "Leaf": "668447", "Mint": "b6d5a4",
    "Peach": "edaa7b", "Berry": "b9565c", "Butter": "f2cf75", "Wood": "bc8658",
    "WoodLight": "dab17c", "Ink": "414f38",
}
VILLAGE_SRGB = {key: tuple(int(h[i:i+2],16)/255 for i in (0,2,4))+(1,)
                for key,h in VILLAGE_HEX.items()}
PROTECTED = frozenset({"Guide", "Grip", "Workbench"})
MATERIALS = {}
PARTS = []
ROOT = None


def unity(v):
    return (v[0], v[2], v[1])


def from_blender(v):
    return (v[0], v[2], v[1])


def mesh(name, vertices, faces, color):
    data = bpy.data.meshes.new(name + "_Mesh")
    data.from_pydata([unity(v) for v in vertices], [], faces)
    data.update()
    # Every component is closed. Recalculate outward normals before consolidation.
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    obj.parent = ROOT
    data.materials.append(MATERIALS[color])
    for polygon in data.polygons:
        polygon.use_smooth = False
    PARTS.append(obj)
    return obj


def outline(width, depth, cut=.16):
    x, z = width / 2, depth / 2
    cx, cz = width * cut, depth * cut
    return [(-x + cx, -z), (x - cx, -z), (x, -z + cz), (x, z - cz),
            (x - cx, z), (-x + cx, z), (-x, z - cz), (-x, -z + cz)]


def ring_mesh(name, loops, color, caps=True):
    """Closed loft from equal-count Unity-local vertex rings."""
    count = len(loops[0])
    vertices = [v for loop in loops for v in loop]
    faces = []
    for j in range(len(loops) - 1):
        for i in range(count):
            a, b = j * count + i, j * count + (i + 1) % count
            faces.append((a, b, b + count, a + count))
    if caps:
        faces += [tuple(reversed(range(count))),
                  tuple((len(loops) - 1) * count + i for i in range(count))]
    return mesh(name, vertices, faces, color)


def rect_loft(name, sections, color, cut=.16):
    """Sections (y,width,depth,offset_x,offset_z), with broad clipped-corner planes."""
    return ring_mesh(name, [[(x + ox, y, z + oz) for x, z in outline(w, d, cut)]
        for y, w, d, ox, oz in sections], color)


def loft(name, sections, color, sides=10, phase=18):
    """Sections (y,rx,rz,offset_x,offset_z), elliptical folded-paper lathe."""
    return ring_mesh(name, [[(ox + rx * math.cos(math.radians(phase) + math.tau * i / sides),
                             y, oz + rz * math.sin(math.radians(phase) + math.tau * i / sides))
        for i in range(sides)] for y, rx, rz, ox, oz in sections], color)


def plate(name, points, front, back, color):
    """Extruded Unity XY silhouette; front and back are Z coordinates."""
    n = len(points)
    vertices = [(x, y, z) for z in (front, back) for x, y in points]
    faces = [tuple(reversed(range(n))), tuple(range(n, n * 2))]
    faces += [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    return mesh(name, vertices, faces, color)


def panel(name, center, size, color, cut=.1):
    x, y, z = center
    w, h, d = size
    return plate(name, [(px + x, py + y) for px, py in outline(w, h, cut)], z - d / 2, z + d / 2, color)


def slab(name, center, size, color, bevel=.002, cut=.15):
    x, y, z = center
    w, h, d = size
    e = min(bevel, h * .35, w * .1, d * .1)
    return rect_loft(name, [(y-h/2, w-e*2, d-e*2, x, z), (y-h/2+e, w, d, x, z),
                            (y+h/2-e, w, d, x, z), (y+h/2, w-e*2, d-e*2, x, z)], color, cut)


def annulus(name, center, profile, color, sides=12, axis="y", phase=15):
    """Closed annular cross section [(axial position,radius)] including inside wall."""
    loops = []
    for along, radius in profile:
        loop = []
        for i in range(sides):
            a = math.radians(phase) + math.tau * i / sides
            if axis == "y": p = (radius*math.cos(a), along, radius*math.sin(a))
            else: p = (radius*math.cos(a), radius*math.sin(a), along)
            loop.append(tuple(p[j] + center[j] for j in range(3)))
        loops.append(loop)
    loops.append(loops[0])
    # Share the seam vertices so every edge has exactly two faces.
    count = sides
    vertices = [v for loop in loops[:-1] for v in loop]
    faces = []
    for j in range(len(loops)-1):
        nxt = (j+1) % (len(loops)-1)
        for i in range(count):
            faces.append((j*count+i, j*count+(i+1)%count, nxt*count+(i+1)%count, nxt*count+i))
    return mesh(name, vertices, faces, color)


def bowl(name, center, size, color, inner_color="Paper", depth=.012):
    x, y, z = center
    w, d = size
    sections = [(y, w-.012, d-.012), (y+.003, w, d), (y+depth, w-.002, d-.002),
                (y+depth-.002, w-.016, d-.016), (y+.006, w-.022, d-.022)]
    loops = [[(px+x, height, pz+z) for px,pz in outline(width, length, .14)]
             for height,width,length in sections]
    obj = ring_mesh(name, loops, color)
    # The inner rim and floor receive a restrained contrasting paper lining.
    obj.data.materials.append(MATERIALS[inner_color])
    for polygon in obj.data.polygons:
        if 24 <= polygon.index < 32 or polygon.index == len(obj.data.polygons)-1:
            polygon.material_index = 1
    return obj


def transform_parts(objects, rotate=(0, 0, 0), offset=(0, 0, 0)):
    rx, ry, rz = [math.radians(a) for a in rotate]
    for obj in objects:
        for vertex in obj.data.vertices:
            x, y, z = from_blender(vertex.co)
            y, z = y*math.cos(rx)-z*math.sin(rx), y*math.sin(rx)+z*math.cos(rx)
            x, z = x*math.cos(ry)+z*math.sin(ry), -x*math.sin(ry)+z*math.cos(ry)
            x, y = x*math.cos(rz)-y*math.sin(rz), x*math.sin(rz)+y*math.cos(rz)
            vertex.co = unity((x+offset[0], y+offset[1], z+offset[2]))
        obj.data.update()


def rounded_outline(width, height, radius, steps=3):
    """A continuous low-poly toy corner, rather than a clipped paper polygon."""
    r = min(radius, width*.49, height*.49)
    points = []
    for cx,cy,start in ((width/2-r,-height/2+r,-90),(width/2-r,height/2-r,0),
                        (-width/2+r,height/2-r,90),(-width/2+r,-height/2+r,180)):
        for i in range(steps+1):
            a=math.radians(start+90*i/steps)
            points.append((cx+r*math.cos(a),cy+r*math.sin(a)))
    return points


def soft_panel(name, center, size, color, radius=.008, edge=.0015):
    """Rounded wooden/ceramic panel, in XY with front toward -Z."""
    x,y,z=center;w,h,d=size;e=min(edge,d*.35,w*.08,h*.08)
    loops=[]
    for along,inset in ((-d/2,e),(-d/2+e,0),(d/2-e,0),(d/2,e)):
        loops.append([(x+px,y+py,z+along) for px,py in
            rounded_outline(w-inset*2,h-inset*2,max(.0001,radius-inset))])
    return ring_mesh(name,loops,color)


def soft_slab(name, center, size, color, radius=.008, edge=.0015):
    """Rounded horizontal timber/ceramic slab, in XZ with top toward +Y."""
    x,y,z=center;w,h,d=size;e=min(edge,h*.35,w*.08,d*.08)
    loops=[]
    for along,inset in ((-h/2,e),(-h/2+e,0),(h/2-e,0),(h/2,e)):
        loops.append([(x+px,y+along,z+pz) for px,pz in
            rounded_outline(w-inset*2,d-inset*2,max(.0001,radius-inset))])
    return ring_mesh(name,loops,color)


def timber(name, a, b, radius, color, sides=10, radius_end=None):
    """Solid tapered beam between metric points; no transform-derived state."""
    a,b=Vector(a),Vector(b);direction=(b-a).normalized()
    ref=Vector((0,0,1)) if abs(direction.z)<.9 else Vector((0,1,0))
    right=direction.cross(ref).normalized();up=direction.cross(right).normalized()
    r2=radius if radius_end is None else radius_end
    loops=[]
    for center,r in ((a,radius),(b,r2)):
        loops.append([tuple(center+right*(r*math.cos(math.tau*i/sides))+
                             up*(r*math.sin(math.tau*i/sides))) for i in range(sides)])
    return ring_mesh(name,loops,color)


def guide():
    start = len(PARTS)
    panel("Folded teal clipboard", (0,0,.013), (.49,.194,.018), "Teal", .06)
    panel("Matte ink caption inset", (0,0,.0065), (.467,.177,.007), "Ink", .045)
    panel("Bottom folded lip", (.002,-.093,-.001), (.472,.011,.017), "Cream", .08)
    panel("Left mustard folded tab", (-.244,.055,-.003), (.017,.043,.012), "Mustard", .2)
    plate("Coral folded corner", [(.226,-.088),(.245,-.079),(.245,-.054),(.231,-.063)], -.005,.007,"Coral")
    # Only the case is tilted; the runtime Face retains its authored -15 degree pose.
    transform_parts(PARTS[start:], rotate=(-15,0,0))
    return "Matte ink caption clipboard in a broad teal folded frame with cream binding, asymmetric mustard tab and coral corner; root-space -15 degree face tilt preserves live captions."


def periodic_table():
    start = len(PARTS)
    soft_panel("Rounded wood classroom board", (0,.095,.019), (.504,.326,.024), "VWood", .018,.002)
    soft_panel("Cream paper tile backing", (0,.096,.0065), (.478,.309,.007), "VPaper", .011,.001)
    soft_panel("Honey wood key ledge", (0,-.061,-.001), (.494,.009,.022), "VWoodLight", .004,.001)
    soft_panel("Berry classroom bookmark", (.245,.222,.008), (.013,.045,.009), "VBerry", .005,.001)
    # All 118 tiles, scientific family colors and type remain runtime data.
    # Matches PeriodicTable.Tilt: the board leans back 20 degrees from vertical.
    transform_parts(PARTS[start:], rotate=(20,0,0))
    for x in (-.19,.19):
        # The board's lower back edge (y=-.0745) seats into the shoes; struts prop its upper back.
        soft_slab("Rounded wooden lectern shoe", (x,-.0745,.040), (.050,.011,.170), "VWoodLight", .011,.002)
        timber("Carved lectern support", (x,-.064,.112),(x,.1453,.0975),.011,"VWood",10,.008)
    return "Village Lab rounded wood classroom lectern with warm paper face, honey key ledge, berry bookmark and carved rear shoes. The board stands 20 degrees from vertical; all live element tiles/labels remain runtime-owned."


def cradle():
    loft("Mint ceramic pebble foot", [(0,.047,.047,0,0),(.003,.060,.055,0,0),
         (.009,.060,.055,0,0),(.015,.047,.044,0,0)], "VMint",12,15)
    timber("Warm wood cradle stem",(0,.011,0),(-.001,.067,0),.011,"VWood",10,.008)
    for side in (-1,1):
        timber("Butter ceramic wishbone",(-.001,.061,0),(side*.027,.085,0),.008,"VButter",10,.007)
        loft("Cream soft fork tip",[(.081,.008,.009,side*.027,0),(.087,.010,.010,side*.027,0),
             (.090,.006,.007,side*.027,0)],"VCream",10,18)
    return "Village Lab mint pebble foot, carved wood stem and butter ceramic wishbone tips. The original docking point at (0,.1,0) remains open; no molecule or interaction geometry is baked into the art."


def matter_maker():
    for x in (-.046,.046):
        soft_slab("Maker honey foot",(x,.0015,.017),(.035,.003,.073),"VWoodLight",.010,.0006)
    loft("Apricot pottery maker body",[(.002,.064,.062,0,0),(.004,.079,.075,0,0),
         (.008,.075,.071,0,0)],"VPeach",12,15)
    loft("Cream ceramic landing platter",[(.007,.071,.071,0,0),(.009,.074,.074,0,0),
         (.010,.069,.069,0,0)],"VCream",16,11.25)
    annulus("Mint rolled landing rim",(0,0,0),[(.010,.066),(.012,.065),(.012,.062),(.010,.061)],"VMint",16)
    soft_panel("Blank maker paper tag",(0,.005,-.074),(.043,.006,.003),"VPaper",.002,.0005)
    return "Village Lab squat apricot pottery pad with a cream landing platter, rolled mint lip and honey feet. Landing surface remains y=.01, PadTop y=.06 stays clear, and sample/chemistry content remains live."


def thermal_chamber():
    soft_slab("Cream ceramic warmer base",(0,.006,0),(.148,.012,.142),"VCream",.022,.002)
    annulus("Mint heater shoulder",(0,0,0),[(.011,.065),(.016,.066),(.019,.063),
             (.019,.0605),(.011,.0605)],"VMint",16)
    # Wood uprights remain wholly outside the r=.06 live glass cylinder.
    for side in (-1,1):
        timber("Wood vessel handle upright",(side*.059,.014,.034),(side*.059,.194,.034),
               .0045,"VWood",10)
    annulus("Cream vessel upper lip",(0,0,0),[(.187,.063),(.194,.066),(.196,.064),
             (.196,.0605),(.187,.0605)],"VCream",16)
    loft("Apricot pottery lid",[(.192,.065,.065,0,0),(.198,.069,.066,0,0),
         (.207,.059,.056,0,0),(.211,.026,.025,0,0)],"VPeach",16,11.25)
    loft("Wood acorn lid knob",[(.209,.006,.006,0,0),(.215,.010,.009,0,0),
         (.221,.008,.007,0,0),(.224,.003,.003,0,0)],"VWood",10,18)
    soft_panel("Apricot dial housing",(0,.07,-.103),(.108,.104,.017),"VPeach",.022,.002)
    soft_panel("Cream dial housing shoulder",(0,.07,-.113),(.098,.094,.006),"VCream",.020,.001)
    timber("Wood front dial support",(0,.008,-.071),(0,.064,-.099),.014,"VWoodLight",10,.011)
    return "Village Lab ceramic warmer with a cream base, mint heater ring, slender wood handles and apricot acorn-topped lid. Glass r=.06/y=.012-.192, liquid, molecule field, readout and dial mount remain runtime-owned and clear."


def lens_dock():
    for side in (-1,1):
        soft_slab("Carved honey dock shoe",(side*.033,.006,0),(.036,.012,.063),"VWoodLight",.011,.002)
        rect_loft("Mint receiving saddle",[(.009,.021,.033,side*.027,.006),
                  (.028,.020,.028,side*.024,.006),(.041,.015,.021,side*.022,.006)],"VMint",.25)
    soft_slab("Wood rear dock bridge",(0,.007,.024),(.086,.014,.018),"VWood",.006,.002)
    soft_panel("Blank dock paper tag",(-.033,.008,-.032),(.025,.009,.003),"VPaper",.003,.0005)
    return "Village Lab carved wooden lens dock with mint receiving shoulders and a genuine open-front handle slot. The docked disc center and hanging handle clearance are preserved."


def why_lens():
    annulus("Mint ceramic magnifying rim",(0,0,0),[(.005,.062),(.007,.067),(.001,.071),
             (-.005,.069),(-.008,.063),(-.008,.0595),(.005,.0595)],"VMint",16,"z",11.25)
    annulus("Cream aperture lip",(0,0,0),[(-.0085,.063),(-.0095,.061),(-.0095,.0595),(-.007,.0595)],
            "VCream",16,"z",11.25)
    soft_panel("Carved honey lens handle",(.003,-.0995,0),(.027,.080,.025),"VWoodLight",.010,.002)
    soft_panel("Wood handle lower grain",(.003,-.127,-.013),(.020,.002,.001),"VWood",.0005,.0002)
    soft_panel("Wood handle upper grain",(.003,-.085,-.013),(.020,.002,.001),"VWood",.0005,.0002)
    annulus("Berry hanging pin",(.003,-.116,-.014),[(-.001,.0045),(.001,.0045),(.001,.002),(-.001,.002)],
            "VBerry",10,"z",18)
    return "Village Lab mint ceramic magnifier with cream aperture lip, carved honey handle and berry hanging pin. The live r=.0595 aperture remains open, and the handle remains within the original y=-.14..-.06 span."


def comparison_stand():
    for x in (-.11,.11):soft_slab("Comparison wood shoe",(x,.002,0),(.044,.004,.082),"VWoodLight",.009,.001)
    soft_slab("Mint specimen tray",(0,.0065,0),(.308,.007,.100),"VMint",.018,.0015)
    for x in (-.075,.075):
        annulus("Cream specimen socket",(x,0,.015),[(.0098,.038),(.014,.037),(.015,.033),
                 (.015,.0305),(.0098,.0305)],"VCream",12,"y",15)
    soft_panel("Blank comparison paper label",(0,.006,-.050),(.125,.007,.003),"VPaper",.003,.0005)
    return "Village Lab mint twin-specimen tray with cream sockets and honey shoes. Live vials remain at x=+/-.075,y=.01,z=.015; their samples and comparison models are not baked into this static skin."


def reference_vial():
    loft("Cream specimen foot",[(0,.026,.027,0,0),(.002,.033,.032,0,0),(.005,.030,.030,0,0)],"VCream",12,15)
    annulus("Cream vial neck collar",(0,0,0),[(.074,.030),(.078,.033),(.081,.032),
             (.081,.0287),(.074,.0287)],"VCream",12,"y",15)
    loft("Honey cork stopper",[(.079,.026,.026,0,0),(.081,.032,.032,0,0),
         (.0855,.029,.029,0,0)],"VWoodLight",12,15)
    return "Village Lab specimen-vial cream foot and collar with a shallow honey cork. The transparent r=.03 live vessel and its contents remain visible, with the label anchor at y=.1 clear."


def reaction_station():
    soft_slab("Apricot reaction tray base",(0,.004,-.03),(.478,.008,.239),"VPeach",.025,.0015)
    soft_slab("Cream reaction work surface",(0,.009,-.03),(.447,.004,.207),"VCream",.018,.001)
    for x in (-.232,.232):soft_slab("Apricot tray side",(x,.010,-.03),(.014,.014,.215),"VPeach",.006,.002)
    soft_panel("Rounded honey recipe board",(0,.26,.108),(.448,.242,.024),"VWoodLight",.020,.002)
    # Live equations/ledger/buttons lie in front at z=.094, not in this art.
    soft_panel("Warm paper recipe face",(0,.26,.0975),(.422,.220,.005),"VPaper",.011,.0008)
    timber("Carved recipe board post",(0,.005,.104),(.002,.151,.107),.017,"VWood",10,.012)
    soft_panel("Berry recipe bookmark",(.217,.352,.099),(.012,.039,.010),"VBerry",.004,.001)
    return "Village Lab rounded honey recipe board and apricot work tray with a warm paper ledger face. All equations, atom/charge ledger, actions and working molecules remain live; the original work-area and display anchors stay clear."


def discovery_cabinet():
    soft_panel("Warm wooden cabinet back",(0,.126,.021),(.200,.252,.026),"VWood",.010,.002)
    soft_panel("Paper cabinet interior",(0,.119,.0095),(.179,.226,.006),"VPaper",.006,.0008)
    for side in (-1,1):
        soft_panel("Mint cabinet upright",(side*.096,.125,.001),(.016,.249,.030),"VMint",.006,.002)
    for row in range(3):
        y=.18-row*.055-.0255
        soft_slab("Cream specimen shelf",(0,y,.005),(.177,.006,.030),"VCream",.005,.001)
    soft_slab("Cream cabinet crown",(0,.249,.007),(.208,.014,.042),"VCream",.009,.002)
    soft_slab("Honey cabinet shoe",(0,.005,.006),(.205,.010,.046),"VWoodLight",.009,.002)
    return "Village Lab six-slot toy cabinet with a warm wood back, mint sides and thick cream shelves. It preserves the actual two-column/three-row card openings and live controls, without baking cards, records or progress."


def recovery_tray():
    soft_slab("Honey return basket base",(0,.004,0),(.190,.008,.131),"VWoodLight",.017,.0015)
    soft_slab("Cream basket lining",(0,.009,0),(.165,.004,.106),"VCream",.010,.0008)
    for x in (-.088,.088):soft_slab("Apricot basket side",(x,.015,0),(.014,.020,.119),"VPeach",.006,.002)
    for z in (-.059,.059):soft_slab("Apricot basket lip",(0,.015,z),(.175,.020,.013),"VPeach",.006,.002)
    soft_panel("Blank basket paper label",(0,.015,-.066),(.071,.011,.003),"VPaper",.004,.0005)
    return "Village Lab shallow apricot recovery basket with honey base and cream lining. The center remains an open basin, below the three runtime recovery positions at y=.05."


def temperature_dial():
    start = len(PARTS)
    loft("Cream ceramic dial casing",[(-.015,.038,.038,0,0),(-.010,.045,.045,0,0),
         (.010,.045,.045,0,0),(.015,.037,.037,0,0)],"VCream",16,11.25)
    loft("Leaf green rotary face",[(.014,.034,.034,0,0),(.018,.032,.032,0,0)],"VLeaf",12,15)
    transform_parts(PARTS[start:], rotate=(-90,0,0))
    soft_panel("Butter direction ridge",(0,.015,-.019),(.008,.034,.005),"VButter",.003,.0008)
    return "Village Lab cream ceramic knob with a leaf-green rotary face and tactile butter pointer. The existing dial owns the 270-degree rotation; no invented numerical scale, value or chemistry state is baked."


def grip():
    rect_loft("Normalized folded grip", [(-.5,.94,.78,0,0),(-.28,1,1,0,0),
              (.28,1,1,0,0),(.5,.94,.78,0,0)],"Teal",.1)
    # Unit-size model is flattened independently per axis by the original grip transform.
    panel("Cream end fold", (-.39,0,-.466),(.115,.66,.018),"Cream",.18)
    panel("Mustard end fold", (.39,0,-.466),(.115,.66,.018),"Mustard",.18)
    return "Normalized unit-size folded teal grip with broad cream and mustard end wraps; scale to (gripWidth,.012,.014) meters without changing its center or collider."


def village_grip():
    for x in (-.415,.415):
        soft_panel("Leaf handle socket",(x,0,0),(.17,1,1),"VLeaf",.075,.04)
    timber("Honey wooden handle",(-.415,0,0),(.415,0,0),.30,"VWoodLight",12)
    for x in (-.22,0,.22):
        timber("Subtle carved handle band",(x-.013,0,0),(x+.013,0,0),.307,"VWood",12)
    return "Village Lab honey wooden grip with leaf-green sockets and three restrained carved bands. Normalized bounds match the original unit-size grip; the runtime applies (gripWidth,.012,.014) scaling. The original Grip remains reserved for Dr. Mole and the workbench."


def workbench():
    rect_loft("Teal folded bench underside", [(-.032,.861,.461,0,0),(-.024,.908,.508,0,0),
              (-.009,.9,.5,0,0)],"Teal",.045)
    rect_loft("Cream work surface", [(-.012,.9,.5,0,0),(-.004,.908,.508,0,0),
              (0,.896,.496,0,0)],"Cream",.04)
    panel("Front paper binding", (.002,-.015,-.253),(.883,.021,.009),"Paper",.025)
    # Broad corner patches stop below the top, so the resting surface remains exactly Y=0.
    plate("Coral folded bench corner", [(-.454,-.025),(-.416,-.025),(-.416,-.007),(-.444,-.003),(-.454,-.011)],
          -.258,-.245,"Coral")
    panel("Mustard opposite binding tab", (.428,-.016,-.255),(.031,.017,.008),"Mustard",.16)
    return "Full-size cream workbench top with a deep folded teal underside, paper front binding and restrained corner patches; surface stays exactly y=0 and adjustable legs remain runtime-owned."


BUILDERS = {
    "Guide": guide, "PeriodicTable": periodic_table, "Cradle": cradle, "MatterMaker": matter_maker,
    "ThermalChamber": thermal_chamber, "LensDock": lens_dock, "WhyLens": why_lens,
    "ComparisonStand": comparison_stand, "ReferenceVial": reference_vial, "ReactionStation": reaction_station,
    "DiscoveryCabinet": discovery_cabinet, "RecoveryTray": recovery_tray,
    "TemperatureDial": temperature_dial, "Grip": grip, "Workbench": workbench,
    "VillageGrip": village_grip,
}


def prepare(name):
    global ROOT, PARTS
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for collection in (bpy.data.meshes, bpy.data.materials):
        for data in list(collection):
            if data.users == 0:
                collection.remove(data)
    PARTS = []
    MATERIALS.clear()
    for key, rgba in PALETTE.items():
        material = bpy.data.materials.new("Tool_"+key)
        material.diffuse_color = rgba
        material.use_nodes = True
        shader = material.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = rgba
        shader.inputs["Roughness"].default_value = .88
        shader.inputs["Metallic"].default_value = 0
        MATERIALS[key] = material
    for key, srgb in VILLAGE_SRGB.items():
        linear = tuple(c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in srgb[:3])+(1,)
        material = bpy.data.materials.new("VillageTool_"+key)
        material.diffuse_color = linear
        material.use_nodes = True
        shader = material.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = linear
        shader.inputs["Roughness"].default_value = .82
        shader.inputs["Metallic"].default_value = 0
        MATERIALS["V"+key] = material
    ROOT = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(ROOT)
    for probe, coordinate in (("Origin",(0,0,0)),("AxisRight",(.1,0,0)),
                              ("AxisUp",(0,.1,0)),("AxisForward",(0,0,.1))):
        marker = bpy.data.objects.new(probe,None)
        bpy.context.collection.objects.link(marker)
        marker.parent = ROOT
        marker.location = unity(coordinate)
        marker.empty_display_size = .012
        marker.empty_display_type = "PLAIN_AXES"
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1


def author(name, builder):
    prepare(name)
    description = builder()
    bpy.context.view_layer.update()
    bounds = [from_blender(obj.matrix_world @ vertex.co) for obj in PARTS for vertex in obj.data.vertices]
    minimum = [round(min(v[i] for v in bounds),7) for i in range(3)]
    maximum = [round(max(v[i] for v in bounds),7) for i in range(3)]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in PARTS: obj.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.join()
    sculpture = bpy.context.object
    sculpture.name = name+"_Sculpture"
    sculpture.data.name = sculpture.name+"_Mesh"
    # All geometry stays in mesh vertices at an identity transform for predictable importer bounds.
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    sculpture.data.calc_loop_triangles()
    triangles = len(sculpture.data.loop_triangles)
    if triangles > 3000:
        raise ValueError(f"{name} exceeds mobile mesh budget: {triangles}")
    # Joining several parts can retain repeated material slots; merge by actual material identity.
    material_order = []
    remap = {}
    for index,material in enumerate(sculpture.data.materials):
        if material not in material_order: material_order.append(material)
        remap[index] = material_order.index(material)
    indices = [remap[polygon.material_index] for polygon in sculpture.data.polygons]
    sculpture.data.materials.clear()
    for material in material_order: sculpture.data.materials.append(material)
    for polygon,index in zip(sculpture.data.polygons,indices): polygon.material_index = index
    ROOT["description"] = description
    ROOT["units"] = "normalized" if name in ("Grip","VillageGrip") else "meters"
    ROOT["unity_bounds_min"] = minimum
    ROOT["unity_bounds_max"] = maximum
    ROOT["triangle_count"] = triangles
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                area.spaces.active.shading.type = "MATERIAL"
                area.spaces.active.region_3d.view_distance = max(maximum[i]-minimum[i] for i in range(3))*2.8
                area.spaces.active.region_3d.view_location = unity(tuple((minimum[i]+maximum[i])/2 for i in range(3)))
    blend = SOURCE/(name+".blend")
    fbx = EXPORT/(name+".fbx")
    bpy.ops.wm.save_as_mainfile(filepath=str(blend),check_existing=False)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = ROOT
    bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={"EMPTY","MESH"},
        axis_forward="-Z",axis_up="Y",global_scale=1,apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",use_mesh_modifiers=True,mesh_smooth_type="FACE",
        use_triangles=True,add_leaf_bones=False,bake_anim=False,path_mode="AUTO",embed_textures=False)
    return {"name":name,"description":description,"modelPath":str(fbx.relative_to(REPO)),
            "sourcePath":str(blend.relative_to(REPO)),"triangles":triangles,"meshCount":1,
            "boundsMin":minimum,"boundsMax":maximum,"units":"normalized" if name in ("Grip","VillageGrip") else "meters"}


def main():
    SOURCE.mkdir(parents=True,exist_ok=True)
    EXPORT.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only",nargs="+",choices=list(BUILDERS))
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    selected = set(args.only) if args.only else set(BUILDERS)-PROTECTED
    if selected & PROTECTED:
        parser.error("Protected legacy assets cannot be regenerated: "+", ".join(sorted(selected & PROTECTED)))
    path = SOURCE/"manifest.json"
    old = {record["name"]:record for record in json.loads(path.read_text())["models"]} if path.exists() else {}
    if not PROTECTED <= old.keys():
        parser.error("Existing protected Guide, Grip and Workbench manifest entries are required")
    protected_files = [REPO/old[name][key] for name in sorted(PROTECTED) for key in ("modelPath","sourcePath")]
    protected_hashes = {str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in protected_files}
    records = []
    for name,builder in BUILDERS.items():
        if name in selected: records.append(author(name,builder))
        elif name in old: records.append(old[name])
    manifest = {"schemaVersion":1,"generator":"tools/art/chemistry_tools.py",
        "style":"Village Lab; Guide, Grip and Workbench are preserved legacy assets",
        "protectedModels":sorted(PROTECTED),
        "units":"meters; Grip and VillageGrip are normalized to unit dimensions for per-axis runtime scaling",
        "coordinateSystem":"Unity-local (x,y,z) mapped to Blender (x,z,y); FBX -Z forward/Y up; Unity presentation wrapper Y180; exported axis probes validate exact placement",
        "materials":[{"name":"Tool_"+key,"color":list(value)} for key,value in PALETTE.items()]+
                    [{"name":"VillageTool_"+key,"color":list(value)} for key,value in VILLAGE_SRGB.items()],
        "axisProbes":[{"name":name,"position":list(position)} for name,position in
            (("Origin",(0,0,0)),("AxisRight",(.1,0,0)),("AxisUp",(0,.1,0)),("AxisForward",(0,0,.1)))],
        "models":records}
    if protected_hashes != {str(p):hashlib.sha256(p.read_bytes()).hexdigest() for p in protected_files}:
        raise RuntimeError("Protected asset bytes changed during generation")
    if any(old[name] != next(r for r in records if r["name"]==name) for name in PROTECTED):
        raise RuntimeError("Protected manifest entry changed during generation")
    path.write_text(json.dumps(manifest,indent=2)+"\n")
    print("CHEMISTRY_TOOLS_COMPLETE "+json.dumps({"models":len(records),"regenerated":sorted(selected),
        "triangles":sum(r["triangles"] for r in records),"maximumTriangles":max(r["triangles"] for r in records)}))


if __name__ == "__main__":
    main()
