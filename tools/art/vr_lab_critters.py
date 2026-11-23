"""Author small working rigs from the approved VR laboratory critter derivatives.

Blender --background --threads 4 --python tools/art/vr_lab_critters.py -- [C01 C02 C03]
Only UnityExport/Critters is written. Original source meshes/textures stay intact.
The mirrored export coordinates follow the existing FBX + Unity 180Y contract.
"""
import hashlib
import json
import math
import shutil
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Quaternion, Vector

REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "ArtSource/VRLaboratory/Production/v01"
OUT = REPO / "ArtSource/VRLaboratory/UnityExport/Critters"
sys.path.insert(0, str(Path(__file__).resolve().parent))
from vr_lab_critter_motion import animate, measure_motion
CONFIG = {
    "C01": dict(height=.85, y=.19, shoulder=.16, elbow=.25, wrist=.325,
                shoulder_z=.52, elbow_z=.43, wrist_z=.35, neck=.565, tail=True),
    "C02": dict(height=1., y=.07, shoulder=.13, elbow=.205, wrist=.255,
                shoulder_z=.505, elbow_z=.425, wrist_z=.35, neck=.525, tail=True),
    "C03": dict(height=.68, y=.09, shoulder=.17, elbow=.255, wrist=.325,
                shoulder_z=.52, elbow_z=.43, wrist_z=.35, neck=.57, tail=False),
}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def smooth(a, b, x):
    t = max(0., min(1., (x-a)/(b-a)))
    return t*t*(3-2*t)


def point_segment(p, a, b):
    t = max(0., min(1., (p-a).dot(b-a)/(b-a).length_squared))
    return (p-(a+(b-a)*t)).length


def unity(v):
    return [float(v.x), float(v.z), float(v.y)]


def bounds(mesh):
    dg = bpy.context.evaluated_depsgraph_get()
    evaluated = mesh.evaluated_get(dg)
    data = evaluated.to_mesh()
    points = [unity(evaluated.matrix_world @ v.co) for v in data.vertices]
    lo = [min(v[i] for v in points) for i in range(3)]
    hi = [max(v[i] for v in points) for i in range(3)]
    evaluated.to_mesh_clear()
    return dict(min=lo, max=hi, size=[hi[i]-lo[i] for i in range(3)])


def mirrored_copy(source, image_id):
    """Reflect export handedness while retaining authored corner normals and UVs."""
    transform=Matrix.Diagonal((1,-1,1,1)) @ source.matrix_world
    normal_matrix=transform.to_3x3().inverted().transposed()
    positions=[tuple(transform @ v.co) for v in source.data.vertices]
    faces, normals, uvs, smooth_flags=[],[],[],[]
    uv=source.data.uv_layers.active
    for polygon in source.data.polygons:
        corners=list(reversed(polygon.loop_indices))
        faces.append(tuple(source.data.loops[i].vertex_index for i in corners))
        smooth_flags.append(polygon.use_smooth)
        for i in corners:
            normals.append(tuple((normal_matrix @ source.data.corner_normals[i].vector).normalized()))
            uvs.append(tuple(uv.data[i].uv))
    data=bpy.data.meshes.new(image_id+"_WorkingMesh")
    data.from_pydata(positions,[],faces)
    data.update()
    tex=data.uv_layers.new(name="UVMap")
    for i,coord in enumerate(uvs):
        tex.data[i].uv=coord
    for polygon,flag in zip(data.polygons,smooth_flags):
        polygon.use_smooth=flag
    data.normals_split_custom_set(normals)
    obj=bpy.data.objects.new(image_id+"_ResearcherSkin",data)
    bpy.context.collection.objects.link(obj)
    data.materials.append(source.data.materials[0])
    bpy.data.objects.remove(source,do_unlink=True)
    return obj


def direction(rig, name, desired):
    bone = rig.pose.bones[name]
    rest = bone.bone.matrix_local
    neutral = (bone.parent.matrix @ bone.parent.bone.matrix_local.inverted() @ rest
               if bone.parent else rest.copy())
    q = (neutral.to_quaternion() @ Vector((0, 1, 0))).rotation_difference(Vector(desired).normalized())
    bone.matrix = Matrix.LocRotScale(neutral.translation, q @ neutral.to_quaternion(), Vector((1,1,1)))
    bpy.context.view_layer.update()


def refresh_sleeve_normals(mesh):
    """Rest deformation changes the sleeve surface gradient, so refresh its normals.

    Average coincident UV-split corners without welding or editing source topology.
    Keep the authored facial, ear, coat-front and quill normals outside arm influence.
    """
    data=mesh.data
    data.update()
    keys=[tuple(round(float(c),6) for c in vertex.co) for vertex in data.vertices]
    sums={}
    for polygon in data.polygons:
        weighted=polygon.normal*polygon.area
        for vi in polygon.vertices:
            key=keys[vi]
            sums[key]=sums.get(key,Vector())+weighted
    normal_values=[]
    group_names={group.index:group.name for group in mesh.vertex_groups}
    for loop in data.loops:
        vertex=data.vertices[loop.vertex_index]
        arm_weight=sum(group.weight for group in vertex.groups if group_names[group.group].startswith(("UpperArm.","Forearm.","Hand.")))
        original=data.corner_normals[loop.index].vector.copy()
        calculated=sums[keys[vertex.index]].normalized()
        weight=smooth(.02,.15,arm_weight)
        normal_values.append(tuple(original.lerp(calculated,weight).normalized()))
    data.normals_split_custom_set(normal_values)


def rig_mesh(mesh, c):
    h, y = c["height"], c["y"]
    armature = bpy.data.armatures.new("ResearcherSkeleton")
    rig = bpy.data.objects.new("ResearcherRig", armature)
    bpy.context.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    segments = {}

    def bone(name, head, tail, parent=None):
        b = armature.edit_bones.new(name)
        b.head, b.tail = Vector(head)*h, Vector(tail)*h
        if parent:
            b.parent = armature.edit_bones[parent]
        segments[name] = (Vector(head), Vector(tail))

    bone("Root", (0,y,0), (0,y,.20))
    bone("Spine", (0,y,.24), (0,y,c["neck"]), "Root")
    bone("Head", (0,y,c["neck"]), (0,y,.80), "Spine")
    if c["height"] == 1:
        for side,sign in (("L",1),("R",-1)):
            bone("Ear."+side,(sign*.07,.02,.767),(sign*.148,.015,.969),"Head")
    for side, sign in (("L",1), ("R",-1)):
        shoulder=(sign*c["shoulder"],y,c["shoulder_z"])
        elbow=(sign*c["elbow"],y,c["elbow_z"])
        wrist=(sign*c["wrist"],y,c["wrist_z"])
        tip=(sign*(c["wrist"]+.025),y,.31)
        bone("UpperArm."+side,shoulder,elbow,"Spine")
        bone("Forearm."+side,elbow,wrist,"UpperArm."+side)
        bone("Hand."+side,wrist,tip,"Forearm."+side)
    if c["tail"]:
        bone("Tail", (0,y-.09,.23), (0,-.28,.34), "Root")
    bpy.ops.object.mode_set(mode="OBJECT")
    for name in segments:
        mesh.vertex_groups.new(name=name)
    for vertex in mesh.data.vertices:
        p = vertex.co/h
        head = smooth(c["neck"]-.015,c["neck"]+.045,p.z)
        spine = smooth(.18,.32,p.z)*(1-head)
        weights = {"Root":1-head-spine,"Spine":spine,"Head":head}
        # Broad rear quills stay on the torso below the neck; tail is separate.
        rear_mask = 1-smooth(y-.17,y-.08,p.y)
        tail = (rear_mask*(1-smooth(.55,.62,p.z))*(1-smooth(.12,.18,abs(p.x)))) if c["tail"] else 0
        if c["height"] == 1.:
            tail *= 1-smooth(.29,.35,p.z)
        # Follow the diagonal sleeve, keeping coat pockets/hem on the torso.
        inner_sleeve=c["shoulder"]-.015+.20*max(0,c["shoulder_z"]-p.z)
        arm = smooth(inner_sleeve,inner_sleeve+.045,abs(p.x))
        arm *= smooth(.24,.30,p.z)*(1-smooth(c["neck"]+.01,c["neck"]+.04,p.z))
        if not c["tail"]:
            arm *= smooth(y-.10,y-.04,p.y)
        if arm > 0:
            side = "L" if p.x >= 0 else "R"
            names = ["UpperArm."+side,"Forearm."+side,"Hand."+side]
            proximity = {n:1/(point_segment(p,*segments[n])+.012)**4 for n in names}
            total = sum(proximity.values())
            weights = {n:w*(1-arm) for n,w in weights.items()}
            weights.update({n:arm*w/total for n,w in proximity.items()})
        if c["height"] == 1.:
            ear=smooth(.774,.815,p.z)
            if ear:
                weights={n:w*(1-ear) for n,w in weights.items()}
                weights["Ear."+("L" if p.x>=0 else "R")]=ear
        if tail:
            weights = {n:w*(1-tail) for n,w in weights.items()}
            weights["Tail"] = tail
        weights = sorted(((n,w) for n,w in weights.items() if w > .00001), key=lambda a:-a[1])[:4]
        total = sum(w for _,w in weights)
        for n,w in weights:
            mesh.vertex_groups[n].add([vertex.index],w/total,"REPLACE")
    modifier = mesh.modifiers.new("ResearcherSkin", "ARMATURE")
    modifier.object = rig
    mesh.parent = rig
    for b in rig.pose.bones:
        b.rotation_mode = "QUATERNION"
    # Pose the source arms into an inspecting stance before establishing bind pose.
    direction(rig,"Head",(0,.10,1))
    for side,sign in (("L",1),("R",-1)):
        direction(rig,"UpperArm."+side,(sign*.25,.9,-.42))
        direction(rig,"Forearm."+side,(sign*.05,1,-.25))
    # Baking the rest deformation preserves vertex count, triangles, UV and colors.
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    bpy.context.view_layer.objects.active=mesh
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    refresh_sleeve_normals(mesh)
    mesh.select_set(False)
    rig.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode="POSE")
    bpy.ops.pose.armature_apply(selected=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    modifier=mesh.modifiers.new("ResearcherSkin","ARMATURE")
    modifier.object=rig
    return rig


def setup_preview(h):
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.samples=24
    scene.cycles.use_denoising=True
    scene.render.resolution_x=768
    scene.render.resolution_y=768
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format="PNG"
    scene.world.color=(.32,.32,.32)
    scene.view_settings.view_transform="Standard"
    camera_data=bpy.data.cameras.new("PreviewCamera")
    camera=bpy.data.objects.new("PreviewCamera",camera_data)
    scene.collection.objects.link(camera)
    camera.location=Vector((h*1.65,h*3.2,h*1.45))
    camera.rotation_euler=(Vector((0,0,h*.48))-camera.location).to_track_quat("-Z","Y").to_euler()
    camera_data.type="ORTHO"
    camera_data.ortho_scale=h*1.25
    scene.camera=camera
    for name,loc,energy,size in (("Key",(-h*2,h*3,h*4),300*h*h,4*h),("Fill",(h*3,h,h*2),130*h*h,3*h)):
        data=bpy.data.lights.new(name,"AREA")
        data.energy=energy
        data.shape="DISK"
        data.size=size
        obj=bpy.data.objects.new(name,data)
        scene.collection.objects.link(obj)
        obj.location=loc
        obj.rotation_euler=(Vector((0,0,h*.45))-obj.location).to_track_quat("-Z","Y").to_euler()


def build(image_id):
    c=CONFIG[image_id]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.unit_settings.system="METRIC"
    scene.unit_settings.scale_length=1
    scene.world=bpy.data.worlds.new("NeutralPreview")
    source=SOURCE/"models/vr"/(image_id+".glb")
    source_sha=sha(source)
    bpy.ops.import_scene.gltf(filepath=str(source))
    meshes=[o for o in scene.objects if o.type=="MESH"]
    assert len(meshes)==1
    mesh=mirrored_copy(meshes[0],image_id)
    mesh.data.calc_loop_triangles()
    triangles=len(mesh.data.loop_triangles)
    vertex_count=len(mesh.data.vertices)
    assert len(mesh.data.materials)==1
    material=mesh.data.materials[0]
    material.name=image_id+"_ResearcherBaseColor"
    texture_source=SOURCE/"textures/vr"/(image_id+"_BaseColor_01.png")
    texture=OUT/"Textures"/(image_id+"_BaseColor.png")
    shutil.copyfile(texture_source,texture)
    for node in material.node_tree.nodes:
        if node.type=="TEX_IMAGE":
            node.image=bpy.data.images.load(str(texture),check_existing=False)
            node.image.colorspace_settings.name="sRGB"
            node.image.pack()
    # Explicit white linear COLOR_0 makes the shared shader's multiply neutral.
    for attr in list(mesh.data.color_attributes):
        mesh.data.color_attributes.remove(attr)
    colors=mesh.data.color_attributes.new(name="Color",type="BYTE_COLOR",domain="CORNER")
    for datum in colors.data:
        datum.color=(1,1,1,1)
    rig=rig_mesh(mesh,c)
    clips=animate(rig,image_id)
    root=bpy.data.objects.new(image_id+"_WorkingResearcher",None)
    scene.collection.objects.link(root)
    rig.parent=root
    export_objects=[root,rig,mesh]
    probes={"AxisOrigin":(0,0,0),"AxisRight":(.1,0,0),"AxisUp":(0,0,.1),"AxisForward":(0,.1,0)}
    for name,position in probes.items():
        probe=bpy.data.objects.new(name,None)
        scene.collection.objects.link(probe)
        probe.parent=root
        probe.location=position
        export_objects.append(probe)
    scene.frame_set(1)
    bpy.context.view_layer.update()
    rest_bounds=bounds(mesh)
    hand_anchors={side:dict(wrist=unity(rig.matrix_world @ rig.pose.bones["Hand."+side].head),
                           tip=unity(rig.matrix_world @ rig.pose.bones["Hand."+side].tail)) for side in ("L","R")}
    animated_bounds,tracks=measure_motion(mesh,rig,image_id,clips,hand_anchors)
    track_path=OUT/"Reports"/(image_id+"-motion-samples.json")
    track_path.write_text(json.dumps(tracks,separators=(",",":"))+"\n")
    samples=[]
    for frame in [1]+[clip["heroFrame"] for clip in clips[1:]]:
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        samples.append(dict(frame=frame,bounds=bounds(mesh)))
    scene.frame_set(1)
    mesh.data.calc_loop_triangles()
    assert len(mesh.data.loop_triangles)==triangles and len(mesh.data.vertices)==vertex_count
    assert len(rig.data.bones)<=24
    max_weights=max(len(v.groups) for v in mesh.data.vertices)
    weight_error=max(abs(sum(g.weight for g in v.groups)-1) for v in mesh.data.vertices)
    assert max_weights<=4 and weight_error<.000001
    assert all(rig.pose.bones["Root"].location[i]==0 for i in range(3))
    bpy.ops.object.select_all(action="DESELECT")
    for obj in export_objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=root
    model=OUT/"Models"/(image_id+".fbx")
    bpy.ops.export_scene.fbx(filepath=str(model),use_selection=True,
        object_types={"EMPTY","ARMATURE","MESH"},axis_forward="-Z",axis_up="Y",
        global_scale=1,apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
        use_mesh_modifiers=True,mesh_smooth_type="FACE",use_triangles=True,
        add_leaf_bones=False,use_armature_deform_only=False,colors_type="LINEAR",
        bake_anim=True,bake_anim_use_nla_strips=False,bake_anim_use_all_actions=False,
        bake_anim_use_all_bones=True,bake_anim_force_startend_keying=True,
        bake_anim_step=1.,bake_anim_simplify_factor=.12,path_mode="RELATIVE",embed_textures=False)
    setup_preview(c["height"])
    blend=OUT/"Blender"/(image_id+".blend")
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    previews=[]
    # Renders use the same mesh, rig and keys as the FBX. Keep one representative
    # pose per action for inspecting sleeves, faces and silhouette at game scale.
    scene.render.resolution_percentage=67
    scene.cycles.samples=8
    for clip in clips:
        label,frame=clip["name"],clip.get("heroFrame",1)
        scene.frame_set(frame)
        path=OUT/"Previews"/(image_id+"_"+label+".png")
        scene.render.filepath=str(path)
        bpy.ops.render.render(write_still=True)
        previews.append(path.relative_to(REPO).as_posix())
    assert sha(source)==source_sha and sha(texture_source)==sha(texture)
    item=dict(imageId=image_id,sourceId=image_id,sourcePath=source.relative_to(REPO).as_posix(),sourceSha256=source_sha,
        modelPath=model.relative_to(REPO).as_posix(),modelSha256=sha(model),
        texturePath=texture.relative_to(REPO).as_posix(),textureSha256=sha(texture),textureSrgb=True,
        materialName=material.name,triangles=triangles,vertices=vertex_count,meshCount=1,
        boneCount=len(rig.data.bones),maxWeightsPerVertex=max_weights,maxWeightSumError=weight_error,
        bounds=rest_bounds,heightMeters=rest_bounds["size"][1],approvedSourceHeightMeters=c["height"],
        workingHandAnchors=hand_anchors,sampledBounds=samples,animatedBounds=animated_bounds,
        motionSamples=track_path.relative_to(REPO).as_posix(),clips=clips,
        defaultPoseClip="WorkingRest",worldRootTranslation=False,localHopClip=("RaccoonCatch" if image_id=="C01" else None),previews=previews,
        geometryChanges="Export-coordinate Y reflection, working bind-pose skin deformation and sleeve corner-normal refresh; original triangles, UVs and texture pixels preserved.",
        validationStatus="EXPORTED_AWAITING_VISUAL_AND_FBX_ROUNDTRIP_REVIEW")
    (OUT/"Reports"/(image_id+".json")).write_text(json.dumps(item,indent=2)+"\n")
    print("CRITTER_EXPORTED",image_id,triangles,max_weights,flush=True)
    return item


def verify(image_id):
    """Read back the actual FBX skin and animation, not just authoring metadata."""
    report_path=OUT/"Reports"/(image_id+".json")
    item=json.loads(report_path.read_text())
    bpy.ops.wm.open_mainfile(filepath=str(OUT/"Blender"/(image_id+".blend")))
    mesh=next(o for o in bpy.context.scene.objects if o.type=="MESH")
    rig=next(o for o in bpy.context.scene.objects if o.type=="ARMATURE")
    clips=item["clips"]
    frames=sorted({frame for clip in clips for frame in
        [clip["firstFrame"],clip["lastFrame"],clip.get("heroFrame",1)] +
        [clip["firstFrame"]+round((clip["lastFrame"]-clip["firstFrame"])*phase)
         for phase in (.2,.36,.47,.56,.65,.78)]})

    def snapshots(mesh, rig):
        values={}
        for frame in frames:
            bpy.context.scene.frame_set(frame)
            bpy.context.view_layer.update()
            values[frame]=dict(bounds=bounds(mesh),bones={b.name:list(rig.matrix_world @ b.head) for b in rig.pose.bones})
        return values

    # Re-evaluate the actual saved .blend, including every posed vertex and each
    # held prop's calibrated station reference, before importing the exported FBX.
    animated, tracks=measure_motion(mesh,rig,image_id,clips,item['workingHandAnchors'])
    assert max(abs(animated[k][i]-item['animatedBounds'][k][i]) for k in ('min','max') for i in range(3))<.00001
    if image_id=="C03":
        assert all(t['minimumFlaskRadialVertexClearanceM']>0 for t in tracks.values()), {
            n:t['minimumFlaskRadialVertexClearanceM'] for n,t in tracks.items()}
    (REPO/item["motionSamples"]).write_text(json.dumps(tracks,separators=(",",":"))+"\n")
    expected=snapshots(mesh,rig)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps=24
    bpy.ops.import_scene.fbx(filepath=str(REPO/item["modelPath"]),anim_offset=0.,
        use_custom_normals=True,colors_type="LINEAR",use_image_search=False)
    meshes=[o for o in bpy.context.scene.objects if o.type=="MESH"]
    rigs=[o for o in bpy.context.scene.objects if o.type=="ARMATURE"]
    assert len(meshes)==1 and len(rigs)==1
    mesh,rig=meshes[0],rigs[0]
    assert rig.animation_data and rig.animation_data.action
    mesh.data.calc_loop_triangles()
    assert len(mesh.data.loop_triangles)==item["triangles"]
    assert len(mesh.data.materials)==1
    assert len(rig.data.bones)==item["boneCount"]
    assert max(len(v.groups) for v in mesh.data.vertices)<=4
    actual=snapshots(mesh,rig)
    bound_error=max(abs(actual[f]["bounds"][key][i]-expected[f]["bounds"][key][i]) for f in frames for key in ("min","max") for i in range(3))
    bone_error=max(abs(actual[f]["bones"][name][i]-expected[f]["bones"][name][i]) for f in frames for name in expected[f]["bones"] for i in range(3))
    assert bound_error<.00015,(image_id,"animated bounds",bound_error)
    assert bone_error<.00015,(image_id,"animated bone positions",bone_error)
    loop_error=max(abs(actual[c["firstFrame"]]["bones"][name][i]-actual[c["lastFrame"]]["bones"][name][i])
                   for c in clips for name in actual[1]["bones"] for i in range(3))
    rest_error=max(abs(actual[1]["bones"][name][i]-actual[2]["bones"][name][i]) for name in actual[1]["bones"] for i in range(3))
    root_error=max(abs(actual[f]["bones"]["Root"][i]-actual[1]["bones"]["Root"][i])
                   for f in frames for i in (0,1))
    ordinary_frames=[f for c in clips if c["name"]!="RaccoonCatch" for f in frames if c["firstFrame"]<=f<=c["lastFrame"]]
    ordinary_root_error=max(abs(actual[f]["bones"]["Root"][2]-actual[1]["bones"]["Root"][2])
                            for f in ordinary_frames)
    motion=max((Vector(actual[f]["bones"]["Hand.L"])-Vector(actual[1]["bones"]["Hand.L"])).length for f in frames)
    assert loop_error<.00015 and rest_error<.00001 and root_error<.00001 and ordinary_root_error<.00001
    assert .015<motion<.45
    for name,point in (("AxisOrigin",(0,0,0)),("AxisRight",(.1,0,0)),("AxisUp",(0,0,.1)),("AxisForward",(0,.1,0))):
        obj=bpy.data.objects[name]
        assert (obj.matrix_world.translation-Vector(point)).length<.00001
    assert sha(REPO/item["sourcePath"])==item["sourceSha256"]
    assert sha(REPO/item["modelPath"])==item["modelSha256"]
    result=dict(status="PASS",fbxTriangles=item["triangles"],meshCount=1,materialCount=1,
        boneCount=len(rig.data.bones),maxWeightsPerVertex=max(len(v.groups) for v in mesh.data.vertices),
        sampledFrames=list(frames),animatedBoundsMaxErrorMeters=bound_error,
        bonePositionMaxErrorMeters=bone_error,loopSeamMaxErrorMeters=loop_error,
        staticRestMaxErrorMeters=rest_error,horizontalRootDriftMeters=root_error,ordinaryVerticalRootDriftMeters=ordinary_root_error,
        leftPawSampledMotionMeters=motion,axisProbes="PASS",sourcePreservation="PASS",
        scope="Blender FBX roundtrip. Unity import, scene assembly and headset performance remain separate validation gates.")
    tracks=json.loads((REPO/item["motionSamples"]).read_text())
    minimum_clearance=min(sample["minimumPawClearanceM"] for sample in tracks.values())
    assert minimum_clearance>=.002,(image_id,"paw reaches into tabletop",minimum_clearance)
    if image_id=="C01":
        assert .035<tracks["RaccoonCatch"]["maximumSoleLiftM"]<.052
    item["roundtripValidation"]=result
    item["validationStatus"]="PASSED_BLENDER_SKIN_CLEARANCE_AND_FBX_ROUNDTRIP"
    item["minimumPawClearanceM"]=minimum_clearance
    report_path.write_text(json.dumps(item,indent=2)+"\n")
    print("CRITTER_VERIFIED",image_id,json.dumps(result))


def main():
    for folder in ("Models","Textures","Blender","Previews","Reports"):
        (OUT/folder).mkdir(parents=True,exist_ok=True)
    requested=sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else list(CONFIG)
    verify_only="verify" in requested
    if verify_only:
        requested.remove("verify")
        requested=requested or list(CONFIG)
    for image_id in requested:
        verify(image_id) if verify_only else build(image_id)
    items=[json.loads(path.read_text()) for path in (OUT/"Reports"/(image_id+".json") for image_id in CONFIG)]
    manifest=dict(version=1,fps=24,unityWrapperYDegrees=180,
        axisProbes={"AxisOrigin":[0,0,0],"AxisRight":[.1,0,0],"AxisUp":[0,.1,0],"AxisForward":[0,0,.1]},
        coordinateContract="Source GLB is imported Z-up, Blender Y reflected, FBX -Z forward/Y up with FBX_SCALE_UNITS, then Unity wrapper Y180. Bounds are Unity coordinates after wrapper.",
        critters=items)
    (OUT/"manifest.json").write_text(json.dumps(manifest,indent=2)+"\n")


if __name__=="__main__":
    main()
