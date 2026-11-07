"""Author static, metric chemistry-tool skins in Blender.

Blender --background --python tools/art/chemistry_tools.py [-- --only Guide Grip]

Geometry is authored in Unity-local coordinates, then mapped to Blender (x,z,y).
Unity presentation uses a 180-degree Y wrapper, validated by the exported axis probes.
No fit-to-bounds step is applied. Grip alone is a normalized unit-size asset.
Chemistry state, glass, masks, labels, controls and interaction stay runtime-owned.
"""

import argparse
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
    panel("Lectern folded housing", (0,.095,.016), (.503,.326,.018), "Teal", .045)
    panel("Ink tile backing", (0,.096,.0065), (.478,.309,.007), "Ink", .035)
    panel("Lower key ledge", (0,-.061,-.001), (.494,.009,.022), "Paper", .1)
    panel("Right paper shoulder", (.247,.104,.003), (.011,.298,.021), "Paper", .09)
    plate("Folded mustard page corner", [(-.251,.219),(-.235,.236),(-.235,.253),(-.251,.253)], -.004,.017,"Mustard")
    # Nothing crosses the 118 live tiles, group labels, period labels, or family-key controls.
    transform_parts(PARTS[start:], rotate=(55,0,0))
    # A pair of substantial tapered rear feet makes the lectern silhouette intentional.
    for x in (-.19,.19):
        rect_loft("Folded lectern foot", [(-.059,.043,.079,x,.086),(-.048,.048,.073,x,.086),
                  (.047,.024,.03,x,.102)], "Teal", .18)
    return "Sloped ink-backed periodic-table lectern with folded teal housing, paper edge and asymmetric page tab; all 118 tiles, labels and family buttons remain runtime data."


def cradle():
    loft("Broad teal octagonal foot", [(0,.049,.05,0,0),(.004,.061,.057,0,0),
         (.01,.057,.052,.001,0),(.014,.039,.034,.001,0)], "Teal", 8,22.5)
    loft("Cream tapered stem", [(.01,.012,.011,.001,0),(.024,.014,.011,.001,0),
         (.069,.007,.007,-.002,0),(.084,.01,.008,-.002,0)], "Cream",8,22.5)
    for side in (-1,1):
        plate("Mustard fork shoulder", [(side*.006,.066),(side*.028,.071),(side*.034,.086),
             (side*.023,.09),(side*.019,.079),(side*.006,.077)], -.008,.008,"Mustard")
    slab("Coral foot fold", (.026,.012,-.026), (.021,.006,.018), "Coral",.001)
    return "Octagonal teal foot and leaning cream stem with broad mustard fork shoulders; the molecule docking anchor at (0,.1,0) remains open."


def matter_maker():
    loft("Coral bellied maker base", [(0,.062,.063,0,0),(.003,.079,.074,-.001,0),
         (.008,.075,.071,.001,0)], "Coral",10,18)
    loft("Paper landing pad", [(.007,.07,.07,0,0),(.01,.069,.069,0,0)], "Paper",12,15)
    annulus("Mint inset pad fold", (0,0,0),[(.0101,.064),(.0107,.063),(.0107,.06),(.0101,.059)],"Mint",12)
    for x in (-.079,.079):
        rect_loft("Folded side grip", [(.003,.016,.034,x,.018),(.012,.017,.031,x,.018),
                   (.018,.012,.022,x,.02)], "Cream", .2)
    slab("Mustard folded seam", (-.021,.009,-.071), (.032,.006,.012),"Mustard",.001)
    return "Low coral bellied conversion pad with a clear cream landing surface, mint inset and substantial folded side grips; no decorative readouts or molecule props."


def thermal_chamber():
    loft("Teal vessel plinth", [(0,.061,.063,0,0),(.004,.074,.071,0,0),
         (.01,.072,.069,.001,0),(.012,.062,.062,0,0)], "Teal",12,15)
    annulus("Cream lower vessel shoulder", (0,0,0),[(.009,.064),(.016,.066),(.019,.062),
             (.019,.0605),(.012,.0605),(.009,.061)],"Cream",12)
    # Thin rear supports sit outside the .06m radius transparent vessel. The front stays open.
    for side in (-1,1):
        rect_loft("Folded rear vessel strut", [(.013,.012,.014,side*.055,.044),
                  (.055,.014,.012,side*.059,.045),(.188,.01,.012,side*.055,.044)],"Cream",.16)
    annulus("Teal upper collar", (0,0,0),[(.185,.063),(.192,.066),(.195,.065),
             (.195,.0605),(.185,.0605)],"Teal",12)
    loft("Cream sculpted lid", [(.192,.066,.066,0,0),(.199,.068,.064,0,0),
         (.206,.049,.047,.002,.002),(.208,.024,.023,.003,.004)],"Cream",12)
    panel("Folded lid handle", (.003,.215,.012), (.036,.018,.013),"Teal",.22)
    panel("Dial housing back", (0,.07,-.103), (.108,.104,.017),"Coral",.16)
    panel("Dial housing paper shoulder", (0,.07,-.113), (.098,.094,.006),"Cream",.17)
    rect_loft("Folded dial support", [(.006,.039,.032,0,-.071),(.033,.028,.025,0,-.085),
              (.062,.026,.018,0,-.099)],"Teal",.18)
    return "Open thermal vessel exoskeleton: teal plinth, cream shoulders and domed lid, two narrow rear supports and coral dial housing. Transparent glass, liquid, molecule field and readout stay unobscured and runtime-owned."


def lens_dock():
    # Open front/center receives the existing hanging lens handle without burying it in a solid block.
    for side in (-1,1):
        rect_loft("Cream folded dock foot", [(0,.026,.06,side*.035,0),(.005,.03,.063,side*.035,0),
                  (.012,.026,.057,side*.035,.001)],"Cream",.18)
        rect_loft("Teal receiving shoulder", [(.008,.018,.034,side*.028,.005),
                  (.029,.02,.025,side*.023,.005),(.042,.012,.018,side*.018,.004)],"Teal",.2)
    slab("Rear joining fold", (0,.007,.023), (.078,.012,.017),"Teal",.002)
    slab("Mustard dock tag", (-.037,.014,-.019), (.024,.004,.012),"Mustard",.001)
    return "Open-front twin-foot lens cradle with inward folded teal shoulders and a mustard registration tab; the central handle slot is genuinely open."


def why_lens():
    annulus("Mustard faceted lens rim", (0,0,0),[(.005,.062),(.006,.067),(.001,.071),
             (-.005,.069),(-.008,.063),(-.008,.0595),(.005,.0595)],"Mustard",12,"z",15)
    annulus("Cream inner folded rim", (0,0,0),[(-.0085,.063),(-.0095,.061),(-.0095,.0595),(-.007,.0595)],
            "Paper",12,"z",15)
    loft("Teal bellied lens handle", [(-.14,.009,.009,-.002,0),(-.133,.014,.012,-.003,0),
         (-.103,.016,.012,-.002,0),(-.067,.01,.01,0,0),(-.055,.013,.009,0,0)],"Teal",8,22.5)
    loft("Cream handle shoulder", [(-.068,.013,.011,0,0),(-.06,.018,.012,0,0),
         (-.054,.016,.011,0,0)],"Cream",8,22.5)
    panel("Coral handle fold", (-.003,-.115,-.012), (.013,.018,.003),"Coral",.18)
    return "Thick mustard twelve-sided magnifying rim around the live lens mask, with a tapered bellied teal handle and cream shoulder; aperture stays completely open."


def comparison_stand():
    rect_loft("Teal shared comparison plinth", [(0,.276,.081,0,0),(.004,.309,.101,0,0),
              (.008,.306,.098,.001,0)],"Teal",.12)
    slab("Cream twin-well deck", (0,.0088,0), (.298,.002,.091),"Paper",.0005,.12)
    for x,color in ((-.075,"Coral"),(.075,"Teal")):
        annulus("Faceted vial socket", (x,0,.015),[(.0098,.038),(.014,.036),(.015,.033),
                 (.015,.0305),(.0098,.0305)],color,10,"y",18)
    panel("Mustard front binding", (0,.006,-.048), (.251,.009,.006),"Mustard",.08)
    return "Cream twin-well comparison deck over a folded teal plinth, coral and teal socket accents and a common mustard binding; live vials and workspace models remain independent."


def reference_vial():
    loft("Cream vial foot", [(0,.026,.027,0,0),(.002,.034,.032,0,0),(.005,.031,.03,0,0)],"Cream",10,18)
    annulus("Mustard folded vial collar", (0,0,0),[(.074,.03),(.078,.033),(.083,.031),
             (.083,.0287),(.074,.0287)],"Mustard",10,"y",18)
    panel("Teal rear paper seal", (.009,.077,.031), (.012,.017,.003),"Teal",.2)
    return "A small faceted cream foot and hollow mustard collar around the existing transparent reference vial; no opaque vessel body, invented content or data labels."


def reaction_station():
    bowl("Broad cream reaction tray", (0,0,-.03),(.478,.239),"Cream","Paper",.014)
    # The live ledger stays in front of this dark paper inset at Z=.094.
    panel("Teal folded ledger frame", (.001,.26,.106),(.448,.242,.022),"Teal",.045)
    panel("Dark teal ledger inset", (0,.26,.097),(.422,.22,.005),"Teal",.025)
    panel("Cream ledger top fold", (.001,.379,.099),(.445,.011,.027),"Cream",.12)
    panel("Cream ledger side fold", (-.218,.26,.096),(.014,.228,.018),"Cream",.14)
    plate("Coral folded ledger tab", [(.217,.342),(.235,.354),(.235,.375),(.217,.375)],.09,.113,"Coral")
    rect_loft("Broad leaning ledger post", [(0,.034,.03,0,.104),(.046,.041,.024,.003,.107),
              (.151,.021,.021,.003,.107)],"Teal",.18)
    for side in (-1,1):
        slab("Coral tray side fold", (side*.233,.008,-.045),(.015,.013,.067),"Coral",.002)
    return "Broad lined reaction tray with substantial coral side folds and a teal rear ledger framed in cream; no fake gauges, arrows or contents compete with the live equations and controls."


def discovery_cabinet():
    panel("Teal archive case", (.001,.1265,.021),(.201,.253,.026),"Teal",.055)
    panel("Ink archive interior", (0,.119,.0095),(.179,.226,.006),"Ink",.045)
    for side in (-1,1):
        panel("Folded archive upright", (side*.096,.125,.001),(.014,.249,.024),"Teal",.15)
    for row in range(3):
        y = .18-row*.055-.0255
        slab("Cream shelf lip", (0,y,.004),(.172,.006,.022),"Paper",.001,.07)
    panel("Mustard archive cap", (.002,.249,.007),(.208,.014,.039),"Mustard",.08)
    plate("Coral folded side tab", [(.098,.184),(.109,.19),(.109,.225),(.098,.222)],-.007,.012,"Coral")
    slab("Teal case base", (0,.005,.006),(.205,.01,.046),"Teal",.002,.14)
    return "Tall teal paper archive with cream open shelves, a folded mustard cap and one coral side tab; six specimen cards and all controls remain live and visible."


def recovery_tray():
    bowl("Teal folded recovery dish", (0,0,0),(.19,.131),"Teal","Paper",.018)
    # One large color patch, not repeated tiny ornament, gives the catcher a clear front.
    plate("Mustard corner fold", [(-.083,.012),(-.06,.012),(-.064,.021),(-.087,.021)],-.062,-.052,"Mustard")
    slab("Mint folded rear shoulder", (.02,.015,.059),(.091,.009,.014),"Mint",.002,.12)
    return "A shallow lined teal recovery dish with broad folded walls, one mustard corner and a mint rear shoulder; the three recovery positions at y=.05 remain clear."


def temperature_dial():
    start = len(PARTS)
    # Build on Y, then rotate the physical knob axis to front-facing -Z.
    loft("Teal twelve-sided dial", [(-.015,.037,.037,0,0),(-.008,.045,.045,0,0),
         (.011,.045,.045,0,0),(.015,.036,.036,0,0)],"Teal",12,15)
    loft("Cream folded dial face", [(.015,.036,.036,0,0),(.016,.034,.034,0,0)],"Cream",12,15)
    transform_parts(PARTS[start:], rotate=(-90,0,0))
    plate("Mustard directional ridge", [(-.005,.004),(.005,.004),(.004,.029),(0,.036),(-.004,.029)],
          -.0195,-.0155,"Mustard")
    return "Chunky twelve-sided teal control knob with a cream face and one raised mustard direction ridge. The runtime dial rotates this whole static mesh; no fake scale or numerical state is baked."


def grip():
    rect_loft("Normalized folded grip", [(-.5,.94,.78,0,0),(-.28,1,1,0,0),
              (.28,1,1,0,0),(.5,.94,.78,0,0)],"Teal",.1)
    # Unit-size model is flattened independently per axis by the original grip transform.
    panel("Cream end fold", (-.39,0,-.466),(.115,.66,.018),"Cream",.18)
    panel("Mustard end fold", (.39,0,-.466),(.115,.66,.018),"Mustard",.18)
    return "Normalized unit-size folded teal grip with broad cream and mustard end wraps; scale to (gripWidth,.012,.014) meters without changing its center or collider."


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
    ROOT["units"] = "normalized" if name == "Grip" else "meters"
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
            "boundsMin":minimum,"boundsMax":maximum,"units":"normalized" if name=="Grip" else "meters"}


def main():
    SOURCE.mkdir(parents=True,exist_ok=True)
    EXPORT.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only",nargs="+",choices=list(BUILDERS))
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    selected = set(args.only) if args.only else set(BUILDERS)
    path = SOURCE/"manifest.json"
    old = {record["name"]:record for record in json.loads(path.read_text())["models"]} if path.exists() else {}
    records = []
    for name,builder in BUILDERS.items():
        if name in selected: records.append(author(name,builder))
        elif name in old: records.append(old[name])
    manifest = {"schemaVersion":1,"generator":"tools/art/chemistry_tools.py",
        "units":"meters; Grip is normalized to unit dimensions for per-axis runtime scaling",
        "coordinateSystem":"Unity-local (x,y,z) mapped to Blender (x,z,y); FBX -Z forward/Y up; Unity presentation wrapper Y180; exported axis probes validate exact placement",
        "materials":[{"name":"Tool_"+key,"color":list(value)} for key,value in PALETTE.items()],
        "axisProbes":[{"name":name,"position":list(position)} for name,position in
            (("Origin",(0,0,0)),("AxisRight",(.1,0,0)),("AxisUp",(0,.1,0)),("AxisForward",(0,0,.1)))],
        "models":records}
    path.write_text(json.dumps(manifest,indent=2)+"\n")
    print("CHEMISTRY_TOOLS_COMPLETE "+json.dumps({"models":len(records),"regenerated":list(selected),
        "triangles":sum(r["triangles"] for r in records),"maximumTriangles":max(r["triangles"] for r in records)}))


if __name__ == "__main__":
    main()
