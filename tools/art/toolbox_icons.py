"""Author dedicated toy-relief Toolbox inventory icons, separate from functional tools.

Blender --background --threads 4 --python-exit-code 1 --python tools/art/toolbox_icons.py
Optional arguments after --: --only WhyLens --no-render
All writes stay in ArtSource/ToolboxIcons and Art/ToolboxIcons/Models.
Unity-local (x,y,z) maps to Blender (x,z,y); FBX -Z/Y and Unity wrapper Y180.
"""
import argparse
import importlib.util
import json
import math
import sys
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

REPO = Path(__file__).resolve().parents[2]
OUT = REPO / "ArtSource/ToolboxIcons"
EXPORT = REPO / "Assets/DrMole/Art/ToolboxIcons/Models"
spec = importlib.util.spec_from_file_location("tool_geometry", REPO / "tools/art/chemistry_tools.py")
g = importlib.util.module_from_spec(spec)
spec.loader.exec_module(g)  # Geometry helpers only; never call its author/main/prepare.

HEX = {"Outline":"594535", "Cream":"fff1cd", "Glint":"fffdf0", "Wood":"c78a52",
       "Honey":"efbc6b", "Mint":"a6d493", "Teal":"46ac95", "Aqua":"77cbd7",
       "Blue":"6d9ed6", "Coral":"ee8b76", "Red":"d95d59", "Butter":"f2d174",
       "Lilac":"b9a1d4", "Paper":"f7edd8"}
SRGB = {k:tuple(int(h[i:i+2],16)/255 for i in (0,2,4))+(1,) for k,h in HEX.items()}
PROBES = (("Origin",(0,0,0)),("AxisRight",(.1,0,0)),("AxisUp",(0,.1,0)),("AxisForward",(0,0,.1)))


def material_setup():
    g.MATERIALS.clear()
    for key,rgba in SRGB.items():
        color = tuple(c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in rgba[:3])+(1,)
        mat = bpy.data.materials.get("ToolboxIcon_"+key) or bpy.data.materials.new("ToolboxIcon_"+key)
        mat.diffuse_color = color
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        bsdf.inputs["Base Color"].default_value = color
        bsdf.inputs["Roughness"].default_value = .72
        bsdf.inputs["Specular IOR Level"].default_value = .22
        g.MATERIALS[key] = mat


def panel(name, x, y, w, h, color, z=-.04, depth=.06, radius=.05):
    return g.soft_panel(name,(x,y,z),(w,h,depth),color,radius,min(depth*.22,.015))


def patch(name, points, color, z=-.12, depth=.035):
    # Broad hand-shaped silhouette with a restrained fold around the face.
    cx=sum(p[0] for p in points)/len(points);cy=sum(p[1] for p in points)/len(points)
    loops=[]
    for along,scale in ((-depth/2,.97),(-depth/2+depth*.22,1),(depth/2-depth*.22,1),(depth/2,.97)):
        loops.append([(cx+(x-cx)*scale,cy+(y-cy)*scale,z+along) for x,y in points])
    return g.ring_mesh(name,loops,color)


def ellipse(name, x, y, rx, ry, color, z=-.06, depth=.08, sides=16):
    return patch(name,[(x+rx*math.cos(math.tau*i/sides),y+ry*math.sin(math.tau*i/sides))
                      for i in range(sides)],color,z,depth)


def puff(name, center, radii, color):
    # Closed, low-poly ellipsoid; slight bulge adds readable toy volume at small sizes.
    x,y,z=center;rx,ry,rz=radii;segments=12;rings=6
    verts=[(x,y,z-rz)]
    for j in range(1,rings):
        theta=math.pi*j/rings
        for i in range(segments):
            a=math.tau*i/segments
            verts.append((x+rx*math.sin(theta)*math.cos(a),y+ry*math.sin(theta)*math.sin(a),z-rz*math.cos(theta)))
    back=len(verts);verts.append((x,y,z+rz));faces=[]
    for i in range(segments):faces.append((0,1+(i+1)%segments,1+i))
    for j in range(rings-2):
        for i in range(segments):
            a=1+j*segments+i;b=1+j*segments+(i+1)%segments
            faces.append((a,b,b+segments,a+segments))
    for i in range(segments):faces.append((back,1+(rings-2)*segments+i,1+(rings-2)*segments+(i+1)%segments))
    return g.mesh(name,verts,faces,color)


def ball(name,x,y,r,color,z=-.10):
    puff(name+" dark silhouette",(x,y,z+.018),(r,r,r*.65),"Outline")
    puff(name+" candy face",(x-.008,y+.009,z-.024),(r*.86,r*.86,r*.54),color)
    ellipse(name+" cream glint",x-r*.27,y+r*.32,r*.14,r*.10,"Glint",z-r*.54-.036,.008,8)


def beam(name,a,b,width,color,z=-.04):
    direction=Vector((b[0]-a[0],b[1]-a[1]));normal=Vector((-direction.y,direction.x)).normalized()*width*.5
    return patch(name,[tuple(Vector(a)+normal),tuple(Vector(b)+normal),
                       tuple(Vector(b)-normal),tuple(Vector(a)-normal)],color,z,.065)


def star(name,x,y,r,color,z=-.14):
    return patch(name,[(x+math.cos(math.pi/2+math.pi*i/5)*r*(1 if i%2==0 else .48),
                       y+math.sin(math.pi/2+math.pi*i/5)*r*(1 if i%2==0 else .48)) for i in range(10)],color,z,.035)


def transform_since(start, scale=1, rotate=0, offset=(0,0,0)):
    for obj in g.PARTS[start:]:
        for vertex in obj.data.vertices:vertex.co*=scale
    g.transform_parts(g.PARTS[start:],rotate=(0,0,rotate),offset=offset)


def flask(name,fill="Aqua",scale=1,at=(0,0,0),lean=0):
    start=len(g.PARTS)
    shape=[(-.29,-.30),(-.34,-.24),(-.33,-.13),(-.13,.15),(-.13,.35),(.13,.35),
           (.13,.15),(.33,-.13),(.34,-.24),(.29,-.30)]
    patch(name+" brown flask edge",shape,"Outline",.015,.18)
    patch(name+" ivory flask",[(x*.88,y*.90) for x,y in shape],"Cream",-.075,.075)
    patch(name+" symbolic colored enamel",[(-.245,-.25),(-.275,-.20),(-.260,-.12),
           (-.17,.005),(.17,.005),(.260,-.12),(.275,-.20),(.245,-.25)],fill,-.125,.040)
    panel(name+" rim edge",0,.31,.31,.105,"Outline",-.06,.13,.03)
    panel(name+" thick rolled lip",0,.325,.27,.069,"Mint",-.13,.06,.026)
    panel(name+" broad soft reflection",-.18,-.10,.034,.17,"Glint",-.154,.012,.016)
    transform_since(start,scale,lean,at)


def tray(name, color="Mint", y=-.34, width=.90):
    panel(name+" brown edge",0,y,width,.20,"Outline",.035,.18,.095)
    panel(name+" rounded front",0,y+.016,width-.05,.15,color,-.065,.09,.075)
    panel(name+" inner lip",0,y+.068,width-.15,.043,"Cream",-.125,.018,.018)


def periodic_table():
    panel("Dark rounded board edge",0,0,.94,.69,"Outline",.04,.16,.09)
    panel("Honey board frame",0,.008,.89,.64,"Honey",-.065,.07,.075)
    panel("Dark grid recess",0,.012,.78,.54,"Outline",-.109,.025,.025)
    colors=["Coral","Butter","Mint","Aqua","Blue","Lilac"]
    cells=[(0,0),(5,0)]+[(c,1) for c in range(6)]+[(c,2) for c in range(6)]+[(c,3) for c in range(1,5)]
    for c,r in cells:
        panel("Symbolic pastel tile",(c-2.5)*.12,.205-r*.125,.099,.102,colors[c],-.140,.035,.014)
    panel("Cream corner shine",-.391,.227,.025,.13,"Glint",-.106,.012,.01)
    panel("Chunky lower ledge",.015,-.35,.93,.075,"Outline",-.01,.22,.026)
    panel("Honey lower ledge",.015,-.343,.88,.048,"Wood",-.13,.04,.02)
    g.transform_parts(g.PARTS,rotate=(0,0,-6))
    return "A chunky honey-framed board with eighteen oversized pastel tiles and an inset dark grid. It symbolizes the periodic table without supplying element labels or scientific data."


def cradle():
    ellipse("Dark wooden foot",0,-.34,.35,.11,"Outline",.03,.19)
    ellipse("Mint ceramic foot",0,-.322,.31,.078,"Mint",-.075,.075)
    beam("Thick branch outline",(0,-.32),(0,.03),.16,"Outline",.02)
    beam("Honey stem",(0,-.30),(0,.035),.105,"Honey",-.07)
    for side in (-1,1):
        beam("Fork edge",(0,-.07),(side*.28,.18),.14,"Outline",.015)
        beam("Wood fork",(0,-.065),(side*.28,.18),.092,"Wood",-.075)
    ellipse("Rounded wooden fork joint",0,-.035,.068,.062,"Wood",-.135,.035,12)
    for a,b in (((-.23,.23),(.015,.32)),((.015,.32),(.27,.20))):
        beam("Molecule link edge",a,b,.077,"Outline",-.09)
        beam("Cream molecule link",a,b,.045,"Cream",-.13)
    ball("Left atom",-.23,.23,.124,"Aqua",-.16)
    ball("Central atom",.015,.32,.155,"Coral",-.17)
    ball("Right atom",.27,.20,.126,"Butter",-.15)
    return "A stout wooden wishbone on a mint foot holds a playful three-ball model. This is a decorative inventory symbol, not editable molecular geometry."


def matter_maker():
    tray("Mint making pad","Teal",-.34,.94)
    flask("Plump making flask","Aqua",.86,(0,.045,-.02),-6)
    star("Dark sparkle",.32,.32,.11,"Outline",-.05)
    star("Butter sparkle",.32,.32,.080,"Butter",-.09)
    return "An oversized aqua enamel flask on a mint-and-cream making pad, with a butter sparkle. Its thick lip and broad reflection read at inventory size; the color is symbolic, not sample state."


def thermal_chamber():
    shape=[(-.30,-.27),(-.30,.12),(-.26,.27),(-.16,.36),(0,.39),(.16,.36),(.26,.27),(.30,.12),(.30,-.27)]
    patch("Bell jar dark silhouette",shape,"Outline",.025,.20)
    patch("Aqua bell jar",[(x*.88,y*.91) for x,y in shape],"Aqua",-.10,.08)
    patch("Mint lower jar tint",[(-.258,-.23),(.258,-.23),(.258,-.10),(-.258,-.10)],"Mint",-.146,.014)
    panel("Tall glass glint",-.19,.075,.042,.27,"Glint",-.153,.015,.02)
    ellipse("Jar button outline",0,.40,.079,.063,"Outline",.015,.10)
    ellipse("Honey jar button",0,.408,.055,.038,"Honey",-.05,.04)
    tray("Thick chamber base","Honey",-.31,.79)
    start=len(g.PARTS)
    panel("Thermometer dark tube",.25,.025,.14,.51,"Outline",-.17,.13,.065)
    panel("Ivory thermometer tube",.25,.037,.099,.45,"Cream",-.25,.055,.048)
    panel("Red temperature column",.25,.008,.041,.33,"Red",-.284,.025,.019)
    ball("Oversized red bulb",.25,-.21,.119,"Red",-.22)
    transform_since(start,1,-9)
    return "A rounded aqua bell jar with a honey base and an oversized red thermometer. The thermometer has no value, ticks or measurement state; this is a standalone symbolic inventory illustration."


def why_lens():
    beam("Dark magnifier handle",(.11,-.09),(.34,-.39),.19,"Outline",.015)
    beam("Honey magnifier handle",(.12,-.08),(.34,-.37),.127,"Wood",-.075)
    ellipse("Rounded handle end",.34,-.37,.065,.068,"Wood",-.07,.055)
    g.annulus("Bold round magnifier edge",(-.055,.105,0),[(-.08,.328),(.055,.328),(.055,.235),(-.08,.235)],"Outline",20,axis="z",phase=9)
    g.annulus("Mint magnifier rim",(-.055,.105,0),[(-.13,.299),(-.075,.299),(-.075,.241),(-.13,.241)],"Mint",20,axis="z",phase=9)
    ellipse("Aqua toy lens",-.055,.105,.239,.239,"Aqua",-.082,.035,20)
    patch("Broad lens reflection",[(-.231,.13),(-.20,.245),(-.135,.305),(-.102,.31),(-.146,.243),(-.19,.118)],"Glint",-.113,.012)
    ellipse("Small lens shine",.055,.006,.036,.020,"Cream",-.115,.012,10)
    return "A large mint-rimmed magnifier with an opaque aqua toy lens, broad cream reflection and chunky wooden handle. Its icon lens is decorative and does not copy or render the live inspection mask."


def vial(name,x,y,color,lean=0):
    start=len(g.PARTS)
    panel(name+" dark bottle",0,0,.34,.55,"Outline",.02,.18,.12)
    panel(name+" cream glass",0,.015,.29,.49,"Cream",-.08,.08,.105)
    panel(name+" colored enamel",0,-.065,.257,.28,color,-.134,.045,.085)
    panel(name+" cork edge",0,.295,.31,.105,"Outline",-.005,.19,.03)
    panel(name+" honey cork",0,.31,.261,.071,"Honey",-.11,.06,.024)
    panel(name+" soft vertical shine",-.083,-.025,.031,.19,"Glint",-.168,.012,.014)
    transform_since(start,1,lean,(x,y,0))


def comparison_stand():
    tray("Double sample tray","Honey",-.34,.94)
    vial("Coral vial",-.225,.032,"Coral",8)
    vial("Aqua vial",.225,.032,"Aqua",-8)
    return "Two fat, slightly leaning coral and aqua specimen bottles sit together on a honey tray. Equal size and matching corks emphasize comparison without baking names, contents or results."


def discovery_cabinet():
    panel("Rounded cabinet dark case",0,-.04,.73,.70,"Outline",.035,.22,.085)
    panel("Honey cabinet body",0,-.035,.665,.64,"Honey",-.10,.09,.065)
    for y,color in ((.095,"Mint"),(-.17,"Teal")):
        panel("Drawer dark seam",0,y,.58,.236,"Outline",-.156,.07,.038)
        panel("Chunky drawer front",0,y+.007,.536,.187,color,-.202,.06,.030)
        panel("Dark drawer pull",0,y+.008,.16,.055,"Outline",-.253,.055,.024)
        panel("Cream drawer pull",0,y+.016,.112,.026,"Cream",-.288,.022,.010)
    for x in (-.24,.24):panel("Cabinet little foot",x,-.404,.14,.11,"Outline",.01,.18,.04)
    panel("Specimen jar edge",-.115,.39,.25,.22,"Outline",.015,.16,.07)
    panel("Small specimen jar",-.115,.391,.201,.175,"Aqua",-.075,.06,.05)
    panel("Corked jar lid",-.115,.511,.26,.065,"Outline",-.015,.17,.022)
    panel("Honey jar lid",-.115,.522,.216,.035,"Honey",-.115,.035,.015)
    star("Dark discovery star",.27,.39,.14,"Outline",-.05)
    star("Butter discovery star",.27,.39,.105,"Butter",-.10)
    return "A squat honey specimen cabinet has two mint drawers, oversized cream pulls, little feet, and a tiny jar with a discovery star. No saved records, cards or progress are baked into the icon."


def recovery_tray():
    outline=[(-.43,-.31),(.43,-.31),(.47,-.21),(.39,.06),(.30,.12),(-.31,.12),(-.40,.05),(-.47,-.21)]
    patch("Return tray dark silhouette",outline,"Outline",.04,.18)
    patch("Mint return basket",[(x*.91,y*.89) for x,y in outline],"Mint",-.065,.08)
    patch("Cream open basin",[(-.31,-.10),(.31,-.10),(.30,.04),(-.30,.04)],"Cream",-.12,.03)
    panel("Teal basket front",0,-.245,.72,.12,"Teal",-.14,.05,.05)
    # One continuous left-turn arrow: a broad stem, elbow and unmistakable head.
    arrow=[(.20,.11),(.20,.30),(.13,.37),(-.06,.37),(-.06,.48),(-.28,.30),(-.06,.12),
           (-.06,.23),(.055,.23),(.065,.22),(.065,.11)]
    patch("Dark return arrow",arrow,"Outline",-.07,.10)
    cx=-.025;cy=.285
    patch("Honey return arrow",[(cx+(x-cx)*.82,cy+(y-cy)*.82) for x,y in arrow],"Butter",-.135,.045)
    ball("Returned little atom",.31,.235,.125,"Coral",-.085)
    return "A mint lost-and-found basket with an open cream basin, chunky left-return arrow and coral toy atom. Its arrow communicates return to storage, not deletion or a chemistry change."


def reaction_station():
    tray("Mixing tray","Honey",-.35,.98)
    flask("Coral mixing flask","Coral",.64,(-.21,-.015,0),10)
    flask("Aqua mixing flask","Aqua",.64,(.21,-.015,-.045),-9)
    ball("Large rising bubble",.085,.36,.085,"Mint",-.04)
    ball("Small rising bubble",-.10,.48,.052,"Butter",-.025)
    ellipse("Cream fizz glint",.24,.42,.025,.025,"Glint",-.045,.015,10)
    return "A playful pair of coral and aqua mixing flasks lean inward on a chunky tray, with two rising pastel bubbles. This decorative symbol has no equation, experimental instruction or reaction result."


BUILDERS={"PeriodicTable":periodic_table,"Cradle":cradle,"MatterMaker":matter_maker,
          "ThermalChamber":thermal_chamber,"WhyLens":why_lens,"ComparisonStand":comparison_stand,
          "DiscoveryCabinet":discovery_cabinet,"RecoveryTray":recovery_tray,"ReactionStation":reaction_station}
TITLES={"PeriodicTable":"PERIODIC TABLE","Cradle":"CONSTRUCTION CRADLE","MatterMaker":"MATTER MAKER",
        "ThermalChamber":"THERMAL CHAMBER","WhyLens":"WHY LENS","ComparisonStand":"COMPARISON STAND",
        "DiscoveryCabinet":"DISCOVERY CABINET","RecoveryTray":"RECOVERY TRAY","ReactionStation":"REACTION STATION"}


def clear():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for data in list(bpy.data.meshes):
        if data.users==0:bpy.data.meshes.remove(data)
    g.PARTS=[]


def author(name):
    clear();material_setup()
    g.ROOT=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(g.ROOT)
    description=BUILDERS[name]()
    bpy.context.view_layer.update()
    points=[g.from_blender(obj.matrix_world@v.co) for obj in g.PARTS for v in obj.data.vertices]
    # Center the illustration itself; the source coordinate probes remain exact and unscaled.
    middle=[(min(p[i] for p in points)+max(p[i] for p in points))*.5 for i in range(3)]
    for obj in g.PARTS:
        for v in obj.data.vertices:v.co-=Vector(g.unity(middle))
    bpy.ops.object.select_all(action="DESELECT")
    for obj in g.PARTS:obj.select_set(True)
    bpy.context.view_layer.objects.active=g.PARTS[0]
    bpy.ops.object.join()
    obj=bpy.context.object;obj.name=name+"_Sculpture";obj.data.name=obj.name+"_Mesh"
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    materials=[];remap={}
    for i,mat in enumerate(obj.data.materials):
        if mat not in materials:materials.append(mat)
        remap[i]=materials.index(mat)
    slots=[remap[p.material_index] for p in obj.data.polygons]
    obj.data.materials.clear()
    for mat in materials:obj.data.materials.append(mat)
    for poly,slot in zip(obj.data.polygons,slots):poly.material_index=slot
    obj.data.calc_loop_triangles();triangles=len(obj.data.loop_triangles)
    if triangles>4000:raise ValueError(f"{name}: {triangles} triangles exceeds 4000")
    bm=bmesh.new();bm.from_mesh(obj.data)
    assert all(e.is_manifold for e in bm.edges),(name,"nonmanifold mesh")
    assert all(f.calc_area()>1e-10 for f in bm.faces),(name,"zero-area face")
    assert bm.calc_volume(signed=True)>0,(name,"normal winding")
    bm.free()
    points=[g.from_blender(v.co) for v in obj.data.vertices]
    low=[round(min(v[i] for v in points),7) for i in range(3)]
    high=[round(max(v[i] for v in points),7) for i in range(3)]
    for name_probe,coordinate in PROBES:
        marker=bpy.data.objects.new(name_probe,None);bpy.context.collection.objects.link(marker)
        marker.parent=g.ROOT;marker.location=g.unity(coordinate);marker.empty_display_size=.025
    g.ROOT["description"]=description;g.ROOT["units"]="normalized icon units"
    g.ROOT["inventory_only"]=True;g.ROOT["triangle_count"]=triangles
    scene=bpy.context.scene;scene.unit_settings.system="METRIC";scene.unit_settings.scale_length=1
    source=OUT/(name+".blend");fbx=EXPORT/(name+".fbx")
    bpy.ops.wm.save_as_mainfile(filepath=str(source),check_existing=False)
    bpy.ops.object.select_all(action="SELECT");bpy.context.view_layer.objects.active=g.ROOT
    bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={"EMPTY","MESH"},
        axis_forward="-Z",axis_up="Y",global_scale=1,apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",mesh_smooth_type="FACE",use_triangles=True,
        add_leaf_bones=False,bake_anim=False,path_mode="AUTO",embed_textures=False)
    return {"name":name,"description":description,"modelPath":str(fbx.relative_to(REPO)),
            "sourcePath":str(source.relative_to(REPO)),"units":"normalized icon units","triangles":triangles,
            "meshCount":1,"boundsMin":low,"boundsMax":high}


def text(name,body,x,y,size,mat):
    font=bpy.data.curves.new(name,"FONT");font.body=body;font.align_x="CENTER";font.size=size
    font.space_character=1.1;font.extrude=0;font.materials.append(g.MATERIALS[mat])
    font_path="/System/Library/Fonts/Supplemental/Arial Rounded Bold.ttf"
    if Path(font_path).exists():font.font=bpy.data.fonts.get("ArialRoundedMTBold") or bpy.data.fonts.load(font_path)
    obj=bpy.data.objects.new(name,font);bpy.context.collection.objects.link(obj)
    obj.location=(x,-.03,y);obj.rotation_euler=(math.pi/2,0,0)
    return obj


def render_sheet(records):
    clear();material_setup();g.ROOT=None
    # Leave the last individual source before appending its mesh into the review scene.
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"contact-sheet.blend"),check_existing=False)
    # Front-on, orthographic inspection preserves exactly the runtime facing direction.
    for index,record in enumerate(records):
        x=(index%3-1)*1.34;y=(1-index//3)*1.34-.10
        with bpy.data.libraries.load(str(REPO/record["sourcePath"]),link=False) as (available,loaded):
            loaded.meshes=[record["name"]+"_Sculpture_Mesh"]
        obj=bpy.data.objects.new(record["name"],loaded.meshes[0]);bpy.context.collection.objects.link(obj)
        extents=[record["boundsMax"][i]-record["boundsMin"][i] for i in range(3)]
        scale=min(.94/max(extents[0],.001),.94/max(extents[1],.001))
        obj.scale=(scale,scale,scale);obj.location=(x,-.14,y)
        text(record["name"]+" title",TITLES[record["name"]],x,y-.63,.064,"Outline")
        # Flat paper color, with very soft dimensional edge and generous negative space.
        panel("Paper sample card",x,y,1.23,1.25,"Paper",.12,.03,.11)
    text("Heading","THE LITTLE LAB TOOLBOX",0,2.02,.16,"Outline")
    text("Subheading","Nine original inventory illustrations  /  bold shapes, soft colors",0,1.84,.064,"Outline")
    text("Footer","UI SYMBOLS ONLY  /  WORLD TOOLS AND DR. MOLE ARE UNCHANGED",0,-2.24,.051,"Outline")
    panel("Cream studio background",0,0,4.25,4.80,"Cream",.20,.02,.04)
    scene=bpy.context.scene;scene.render.engine="CYCLES";scene.cycles.samples=40;scene.cycles.use_denoising=True
    scene.cycles.max_bounces=4;scene.render.threads_mode="FIXED";scene.render.threads=4
    scene.render.resolution_x=1800;scene.render.resolution_y=2100;scene.render.resolution_percentage=100
    scene.render.image_settings.file_format="PNG";scene.render.film_transparent=False
    scene.world=bpy.data.worlds.new("Soft paper studio");scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes.get("Background");bg.inputs[0].default_value=(.82,.86,.80,1);bg.inputs[1].default_value=.7
    scene.view_settings.view_transform="Standard";scene.view_settings.look="None";scene.view_settings.exposure=0
    camera_data=bpy.data.cameras.new("Front inspection camera");camera=bpy.data.objects.new("Front inspection camera",camera_data)
    bpy.context.collection.objects.link(camera);camera.location=(0,-9,0)
    camera.rotation_euler=(Vector((0,0,0))-camera.location).to_track_quat("-Z","Y").to_euler()
    camera_data.type="ORTHO";camera_data.ortho_scale=4.82;scene.camera=camera
    for name,at,power,size in (("Upper left softbox",(-3,-4,6),350,4),("Lower right fill",(4,-3,1),130,5)):
        data=bpy.data.lights.new(name,"AREA");data.energy=power;data.shape="DISK";data.size=size
        light=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(light);light.location=at
        light.rotation_euler=(-light.location).to_track_quat("-Z","Y").to_euler()
    scene.render.filepath=str(OUT/"contact-sheet.png")
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"contact-sheet.blend"),check_existing=False)
    bpy.ops.render.render(write_still=True)


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--only",nargs="+",choices=list(BUILDERS))
    parser.add_argument("--no-render",action="store_true")
    parser.add_argument("--render-only",action="store_true")
    args=parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    OUT.mkdir(parents=True,exist_ok=True);EXPORT.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version=0
    old_path=OUT/"manifest.json"
    old={r["name"]:r for r in json.loads(old_path.read_text())["models"]} if old_path.exists() else {}
    chosen=set() if args.render_only else set(args.only or BUILDERS);records=[]
    for name in BUILDERS:
        if name in chosen:records.append(author(name))
        elif name in old:records.append(old[name])
    manifest={"schemaVersion":1,"generator":"tools/art/toolbox_icons.py","units":"normalized icon units",
        "purpose":"Dedicated symbolic inventory art; no scientific data, world tools, Dr. Mole or workbench changes",
        "coordinateSystem":"Unity (x,y,z) to Blender (x,z,y); FBX -Z/Y; Unity wrapper Y180; front Unity -Z",
        "materials":[{"name":"ToolboxIcon_"+key,"color":list(value)} for key,value in SRGB.items()],
        "axisProbes":[{"name":name,"position":list(position)} for name,position in PROBES],"models":records}
    if not args.render_only:old_path.write_text(json.dumps(manifest,indent=2)+"\n")
    print("TOOLBOX_ICONS_EXPORTED "+json.dumps({"models":len(records),"triangles":sum(r["triangles"] for r in records),
                                              "maximumTriangles":max(r["triangles"] for r in records)}),flush=True)
    if not args.no_render:render_sheet(records)
    print("TOOLBOX_ICONS_COMPLETE",flush=True)


if __name__=="__main__":main()
