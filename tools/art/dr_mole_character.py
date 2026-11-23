"""Export the authored mole, its animation clips, and its chemistry vignette.

Run from the repository root:
/Applications/Blender.app/Contents/MacOS/Blender --background --python tools/art/dr_mole_character.py

The editable .blend is read-only input. The performance reel is baked as ONE
FBX take, so object-animation (flasks, liquid, stream, smoke, soot) and the
armature are sliced together by the Unity asset builder.
"""
import hashlib
import json
import re
from pathlib import Path

import bpy
from mathutils import Matrix, Vector


REPO = Path(__file__).resolve().parents[2]
SOURCE = REPO / "ArtSource/DrMoleCharacter"
EXPORT = REPO / "Assets/DrMole/Art/DrMoleCharacter"


def safe(value):
    return re.sub(r"[^A-Za-z0-9_]+", "_", value).strip("_")


def export():
    source = SOURCE / "DrMoleCharacter.blend"
    bpy.ops.wm.open_mainfile(filepath=str(source))
    scene = bpy.data.scenes["00 • Performance Reel"]
    bpy.context.window.scene = scene
    scene.frame_set(1)
    scene.render.fps = 24
    bpy.context.view_layer.update()
    (EXPORT / "Models").mkdir(parents=True, exist_ok=True)
    (EXPORT / "Textures").mkdir(parents=True, exist_ok=True)

    objects = [o for o in scene.objects
               if (o.type == "ARMATURE" or o.name.startswith("CHEM_")
                   or o.name in ("Mole_Skin", "Mouth_Interior", "Goggles", "Goggles_Lens",
                                 "Goggles_Buckle.L", "Goggles_Buckle.R", "Eye.L", "Eye.R",
                                 "Earth_Rim", "Burrow • dark interior"))]
    assert len([o for o in objects if o.type == "ARMATURE"]) == 1
    assert any(o.name == "Goggles_Lens" for o in objects)
    assert any(o.name == "Mouth_Interior" for o in objects)
    assert bpy.data.objects["Mole_Rig"].data.bones["Jaw"].parent.name == "Head"
    assert len([o for o in objects if o.name.startswith("CHEM_Explosion_Puff")]) == 8
    assert len([o for o in objects if o.name.startswith("CHEM_Soot_Blotch")]) == 3

    # FBX treats a directly bone-parented mesh as rigid skinning and drops its
    # animated object scale. Give soot the same animated-empty ownership used
    # by the flasks, so its reveal/shake-away animation survives export.
    for obj in list(objects):
        if not obj.name.startswith("CHEM_Soot_Blotch"):
            continue
        name = obj.name
        obj.name = name + "_Geometry"
        proxy = bpy.data.objects.new(name, None)
        scene.collection.objects.link(proxy)
        proxy.parent = obj.parent
        proxy.parent_type = obj.parent_type
        proxy.parent_bone = obj.parent_bone
        proxy.matrix_parent_inverse = obj.matrix_parent_inverse.copy()
        proxy.rotation_mode = obj.rotation_mode
        proxy.matrix_basis = obj.matrix_basis.copy()
        if obj.animation_data and obj.animation_data.action:
            action = obj.animation_data.action
            slot = obj.animation_data.action_slot
            proxy.animation_data_create()
            proxy.animation_data.action = action
            proxy.animation_data.action_slot = slot
            obj.animation_data_clear()
        obj.parent = proxy
        obj.parent_type = "OBJECT"
        obj.parent_bone = ""
        obj.matrix_parent_inverse = Matrix.Identity(4)
        obj.matrix_basis = Matrix.Identity(4)
        objects.append(proxy)
    scene.frame_set(1)
    bpy.context.view_layer.update()

    root = bpy.data.objects.new("DrMoleCharacter", None)
    scene.collection.objects.link(root)
    for obj in objects:
        if obj.parent is None:
            world = obj.matrix_world.copy()
            obj.parent = root
            obj.matrix_world = world
    objects.append(root)
    for name, point in (("AxisOrigin", (0, 0, 0)), ("AxisForward", (0, -.1, 0)),
                        ("AxisUp", (0, 0, .1))):
        marker = bpy.data.objects.new(name, None)
        scene.collection.objects.link(marker)
        marker.parent = root
        marker.location = point
        objects.append(marker)

    materials = sorted({slot.material for obj in objects if obj.type == "MESH"
                        for slot in obj.material_slots if slot.material}, key=lambda m: m.name)
    palette = []
    for material in materials:
        original_name = material.name
        material.name = safe(original_name)
        shader = material.node_tree.nodes.get("Principled BSDF")
        color = list(shader.inputs["Base Color"].default_value)
        alpha = shader.inputs["Alpha"].default_value
        texture_path = ""
        for node in material.node_tree.nodes:
            if node.type == "TEX_IMAGE" and node.image and node.image.size[0]:
                image = node.image
                dest = EXPORT / "Textures" / (safe(image.name) + ".png")
                image.filepath_raw = str(dest)
                image.file_format = "PNG"
                image.save()
                texture_path = dest.relative_to(REPO).as_posix()
                color = [1, 1, 1, 1]
                break
        lens = original_name == "Goggles • clear optical glass"
        if lens:
            # URP mobile glass: light transparent tint and a small specular
            # reflection. It intentionally needs no opaque texture/refraction.
            color = [.78, .91, .95, .12]
        else:
            color[3] = alpha
        emission = list(shader.inputs["Emission Color"].default_value)[:3]
        strength = shader.inputs["Emission Strength"].default_value
        palette.append({"name": material.name, "originalName": original_name,
                        "color": color, "texturePath": texture_path,
                        "smoothness": .85 if lens else 1 - shader.inputs["Roughness"].default_value,
                        "transparent": bool(lens or alpha < .99),
                        "emission": [x * strength for x in emission]})

    # Inspect the actual deformed neutral pose and preserve the imported normals.
    depsgraph = bpy.context.evaluated_depsgraph_get()
    triangles = 0
    visible_points = []
    for obj in objects:
        if obj.type != "MESH":
            continue
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        mesh.calc_loop_triangles()
        triangles += len(mesh.loop_triangles)
        if not obj.name.startswith("CHEM_"):
            visible_points.extend(evaluated.matrix_world @ v.co for v in mesh.vertices)
        evaluated.to_mesh_clear()

    for obj in scene.objects:
        obj.select_set(False)
    for obj in objects:
        obj.hide_set(False)
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    model = EXPORT / "Models/DrMoleCharacter.fbx"
    bpy.ops.export_scene.fbx(
        filepath=str(model), use_selection=True,
        object_types={"EMPTY", "ARMATURE", "MESH"},
        axis_forward="-Z", axis_up="Y", global_scale=1,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        use_mesh_modifiers=True, mesh_smooth_type="FACE", use_triangles=True,
        add_leaf_bones=False, use_armature_deform_only=False,
        bake_anim=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False, bake_anim_use_all_bones=True,
        bake_anim_force_startend_keying=True, bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0, path_mode="RELATIVE", embed_textures=False)

    clips = json.loads((SOURCE / "clip-source.json").read_text())
    output_clips = [{"name": clip["name"], "firstFrame": clip["reel_start"],
                     "lastFrame": clip["reel_end"], "loop": clip["loop"],
                     "duration": (clip["reel_end"] - clip["reel_start"]) / 24}
                    for clip in clips]
    manifest = {
        "sourcePath": source.relative_to(REPO).as_posix(),
        "sourceSha256": hashlib.sha256(source.read_bytes()).hexdigest(),
        "modelPath": model.relative_to(REPO).as_posix(), "fps": 24,
        "firstFrame": scene.frame_start, "lastFrame": scene.frame_end,
        "triangles": triangles, "meshCount": sum(o.type == "MESH" for o in objects),
        "heightMeters": max(v.z for v in visible_points) - min(v.z for v in visible_points),
        "headBone": "Head", "materials": palette, "clips": output_clips,
        "chemistry": {"flasks": 2, "puffs": 8, "sootBlotches": 3, "sootFlecks": 12,
                      "includesLiquidLevels": True, "includesPourStream": True,
                      "objectAnimationBakedWithRig": True},
    }
    (SOURCE / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print("DR_MOLE_EXPORT", json.dumps({"model": str(model), "clips": len(clips),
                                        "triangles": triangles, "objects": len(objects)}))


if __name__ == "__main__":
    export()
