"""Build approved A01-A10/E01-E02 as metric Blender assets, GLBs and actual renders.

Blender --background --threads 4 --python build_architecture.py -- [--asset A07] [--replace]
All geometry is authored X-width, Y-depth, Z-height; glTF exports Y-up meters.
The only zero-depth asset is A08: a single opaque backdrop quad, within its D0.10 envelope.
No scene floor, cameras or lights are included in exported models.
"""

import argparse
import csv
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import sys

import bpy
import bmesh
from mathutils import Vector

ROOT = Path(__file__).resolve().parent
LAB = ROOT.parents[1]
IDS = [f"A{i:02d}" for i in range(1, 11)] + ["E01", "E02"]
COLORS = ["E7E8E6", "9DAFBC", "66899F", "344D5A", "A9B6C2", "70A8A5", "C5D4DC", "7F949F", "D3D6D8", "E4E7E8", "8499A5", "B8C8D0", "C08A38", "526D7C", "F2F1EC", "A3B5BF"]
PARTS = []
MATERIAL = None
ATLAS = None


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def linear(hex_value):
    color = [int(hex_value[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in color) + (1.,)


def palette():
    global MATERIAL, ATLAS
    size, cell = 128, 32
    pixels = []
    for y in range(size):
        for x in range(size):
            index, px, py = (y // cell) * 4 + x // cell, x % cell, y % cell
            color = linear(COLORS[index])
            if index == 8 and (px in (15, 16) or py in (15, 16)):
                color = linear("BEC4C8")
            if index == 9 and (px in (10, 21) or py in (15, 16)):
                color = linear("CAD1D5")
            if index == 10 and (px in (2, 29) or py in (2, 29)):
                color = linear("738B97")
            pixels.extend(color)
    image = bpy.data.images.new("LaboratorySharedPalette128", width=size, height=size, alpha=False)
    image.colorspace_settings.name = "sRGB"
    image.pixels.foreach_set(pixels)
    image.file_format = "PNG"
    path = ROOT / "textures/blender/LaboratorySharedPalette128.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    image.filepath_raw = str(path)
    image.save()
    # Load the saved byte image to keep the packed source/export payload identical.
    ATLAS = bpy.data.images.load(str(path), check_existing=False)
    ATLAS.pack()
    bpy.data.images.remove(image)
    MATERIAL = bpy.data.materials.new("Laboratory_ENV_SHARED_Palette")
    MATERIAL.use_nodes = True
    shader = MATERIAL.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = .82
    shader.inputs["Metallic"].default_value = 0
    texture = MATERIAL.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = ATLAS
    texture.interpolation = "Linear"
    MATERIAL.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])


def paint(obj, color, pattern=None):
    obj.data.materials.clear()
    obj.data.materials.append(MATERIAL)
    uv = obj.data.uv_layers.new(name="UVMap") if not obj.data.uv_layers else obj.data.uv_layers[0]
    for polygon in obj.data.polygons:
        for loop_id in polygon.loop_indices:
            uv.data[loop_id].uv = ((color % 4 + .5) / 4, (color // 4 + .5) / 4)
    if pattern:
        index, plane, width, height, maximum = pattern
        for polygon in obj.data.polygons:
            normal = polygon.normal
            front = normal.z > .99 if plane == "XY" else normal.y < -.99
            if not front:
                continue
            for loop_id in polygon.loop_indices:
                position = obj.data.vertices[obj.data.loops[loop_id].vertex_index].co
                u = position.x / width + .5
                v = position.y / height + .5 if plane == "XY" else position.z / height
                uv.data[loop_id].uv = ((index % 4 * 32 + .5 + min(1, max(0, u)) * 31) / 128,
                                      (index // 4 * 32 + .5 + min(1, max(0, v)) * 31) / 128)


def mesh(name, vertices, faces, color=0):
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    data.update()
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    PARTS.append(obj)
    paint(obj, color)
    return obj


def box(name, dimensions, center, color=0, bevel=.001):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    obj = bpy.context.object
    obj.name = name
    obj.dimensions = dimensions
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if bevel:
        modifier = obj.modifiers.new("Small authored edge bevel", "BEVEL")
        modifier.width = min(bevel, min(dimensions) * .22)
        modifier.segments = 1
        modifier.affect = "EDGES"
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    for polygon in obj.data.polygons:
        polygon.use_smooth = False
    PARTS.append(obj)
    paint(obj, color)
    return obj


def outline(width, height, cut):
    x, y = width / 2, height / 2
    return [(-x + cut, -y), (x - cut, -y), (x, -y + cut), (x, y - cut),
            (x - cut, y), (-x + cut, y), (-x, y - cut), (-x, -y + cut)]


def ring(name, width, height, depth, border, color=0, cut=.004):
    outer, inner = outline(width, height, cut), outline(width - border * 2, height - border * 2, cut / 2)
    vertices = [(x, y, z + height / 2) for y in (-depth / 2, depth / 2) for points in (outer, inner) for x, z in points]
    faces = []
    for i in range(8):
        j = (i + 1) % 8
        faces += [(i, j, 8+j, 8+i), (16+i, 24+i, 24+j, 16+j),
                  (i, 16+i, 16+j, j), (8+i, 8+j, 24+j, 24+i)]
    return mesh(name, vertices, faces, color)


def quad(name, width, height, depth=0, bottom=0, color=0):
    return mesh(name, [(-width/2, depth, bottom), (width/2, depth, bottom),
                       (width/2, depth, bottom+height), (-width/2, depth, bottom+height)], [(0, 1, 2, 3)], color)


def gridded_slab(name, xs, vs, depth, plane, color, grout):
    """Crisp painted seams on one closed slab; no texture blur or raised strips."""
    nx, nv = len(xs), len(vs)
    def point(x, v, back=False):
        return (x, v, 0 if back else depth) if plane == "XY" else (x, depth/2 if back else -depth/2, v)
    vertices = [point(x, v) for v in vs for x in xs]
    vertices += [point(xs[x], vs[v], True) for x, v in ((0, 0), (-1, 0), (-1, -1), (0, -1))]
    base = nx*nv
    faces, face_colors = [], []
    for j in range(nv-1):
        for i in range(nx-1):
            faces.append((j*nx+i, j*nx+i+1, (j+1)*nx+i+1, (j+1)*nx+i))
            face_colors.append(grout if i % 2 or j % 2 else color)
    faces += [tuple(range(nx))+(base+1, base),
              tuple(j*nx+nx-1 for j in range(nv))+(base+2, base+1),
              tuple((nv-1)*nx+i for i in range(nx-1, -1, -1))+(base+3, base+2),
              tuple(j*nx for j in range(nv-1, -1, -1))+(base, base+3),
              (base, base+1, base+2, base+3)]
    face_colors += [color]*5
    obj = mesh(name, vertices, faces, color)
    uv = obj.data.uv_layers[0]
    for polygon, index in zip(obj.data.polygons, face_colors):
        for loop in polygon.loop_indices:
            uv.data[loop].uv = ((index % 4+.5)/4, (index//4+.5)/4)
    return obj


def backdrop():
    source = next((LAB / "Inputs/v01/images").glob("A08-*.png"))
    original = bpy.data.images.load(str(source), check_existing=False)
    width, height = original.size
    rgba = list(original.pixels)
    # Remove neutral review-sheet margins, retaining only the approved colored artwork.
    xs, ys = [], []
    for y in range(height):
        for x in range(width):
            r, g, b = rgba[(y * width + x) * 4:(y * width + x) * 4 + 3]
            if max(r, g, b) - min(r, g, b) > .065:
                xs.append(x)
                ys.append(y)
    if not xs:
        raise ValueError("Could not identify approved backdrop artwork inside review margins")
    left, right, bottom, top = min(xs), max(xs)+1, min(ys), max(ys)+1
    crop_height = top-bottom
    crop_width = min(right-left, round(crop_height * 2.1/.55))
    left += ((right-left)-crop_width)//2
    right = left+crop_width
    crop = bpy.data.images.new("ApprovedWindowBackdropCrop", width=crop_width, height=crop_height, alpha=False)
    crop.colorspace_settings.name = "sRGB"
    pixels = []
    for y in range(bottom, top):
        pixels.extend(rgba[(y*width+left)*4:(y*width+right)*4])
    crop.pixels.foreach_set(pixels)
    crop.scale(512, 134)
    path = ROOT / "textures/blender/A08-window-backdrop-512.png"
    crop.filepath_raw = str(path)
    crop.file_format = "PNG"
    crop.save()
    image = bpy.data.images.load(str(path), check_existing=False)
    image.pack()
    bpy.data.images.remove(crop)
    bpy.data.images.remove(original)
    obj = quad("Opaque flat approved view", 2.1, .55)
    material = bpy.data.materials.new("Laboratory_Window_Backdrop_Opaque")
    material.use_nodes = True
    shader = material.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Roughness"].default_value = 1
    texture = material.node_tree.nodes.new("ShaderNodeTexImage")
    texture.image = image
    material.node_tree.links.new(texture.outputs["Color"], shader.inputs["Base Color"])
    material.use_backface_culling = True
    obj.data.materials.clear()
    obj.data.materials.append(material)
    for polygon in obj.data.polygons:
        for loop in polygon.loop_indices:
            p = obj.data.vertices[obj.data.loops[loop].vertex_index].co
            obj.data.uv_layers[0].data[loop].uv = (p.x/2.1+.5, p.z/.55)
    return {"approved_input": str(source), "crop_xy_pixels": [left, bottom, right, top],
            "texture": str(path.relative_to(ROOT)), "texture_size": [512, 134],
            "depth_note": "Single zero-depth quad by instruction; fits within the CSV D0.10 installation envelope."}


def build(asset_id):
    note = {}
    if asset_id == "A01":
        box("Plain full-height wall panel", (1.28, .06, 3), (0, 0, 1.5), 0, .002)
    elif asset_id == "A02":
        section = [(-.06, -.06), (.035, -.06), (.06, -.035), (.06, .06), (-.06, .06)]
        vertices = [(x, y, z) for z in (0, 3) for x, y in section]
        mesh("Corner trim with clipped longitudinal face", vertices,
             [tuple(range(4, -1, -1)), tuple(range(5, 10))] + [(i, (i+1)%5, (i+1)%5+5, i+5) for i in range(5)])
    elif asset_id == "A03":
        box("Pale ice-blue enamel panel", (.8, .025, .9), (0, 0, .45), 6, .002)
    elif asset_id == "A04":
        # One broad angled top edge, constant profile, square modular ends.
        yz = [(-.0175, 0), (.0175, 0), (.0175, .08), (-.0115, .08), (-.0175, .073)]
        vertices = [(x, y, z) for x in (-.5, .5) for y, z in yz]
        mesh("Simple skirting profile", vertices, [tuple(range(4, -1, -1)), tuple(range(5, 10))] + [(i, (i+1)%5, (i+1)%5+5, i+5) for i in range(5)], 1)
    elif asset_id == "A05":
        gridded_slab("Single slab with flat four-tile color fields", [-.8, -.006, .006, .8],
                     [-.8, -.006, .006, .8], .02, "XY", 0, 8)
    elif asset_id == "A06":
        box("Plain ceiling slab with downward room face", (3.2, 3.2, .03), (0, 0, .015), 0, .001)
    elif asset_id == "A07":
        for x in (-1.08, 1.08): box("White side casing", (.04, .14, .65), (x, 0, .325), 0, .002)
        for z in (.02, .63): box("White horizontal casing", (2.12, .14, .04), (0, 0, z), 0, .002)
        for x in (-1.045, 1.045): box("Blue vertical sash", (.03, .07, .57), (x, -.015, .325), 1, .001)
        for z in (.055, .595): box("Blue sash rail", (2.06, .07, .03), (0, -.015, z), 1, .001)
        for x in (-.3467, .3467): box("Blue mullion", (.03, .07, .51), (x, -.015, .325), 1, .001)
    elif asset_id == "A08":
        note = backdrop()
    elif asset_id == "A09":
        for x in (-.5175, .5175): box("White door jamb", (.065, .12, 2.25), (x, .02, 1.125), 0, .002)
        box("White door header", (.97, .12, .065), (0, .02, 2.2175), 0, .002)
        box("Closed powder-blue door leaf", (.97, .075, 2.185), (0, .0275, 1.0925), 1, .002)
        panel = quad("Shallow lower panel field", .66, .48, -.0108, .32, 1)
        for x in (-.336, .336): box("Lower panel vertical inset edge", (.012, .003, .504), (x, -.012, .56), 11, 0)
        for z in (.314, .806): box("Lower panel horizontal inset edge", (.66, .003, .012), (0, -.012, z), 11, 0)
        box("Lever backplate", (.04, .013, .15), (.395, -.025, 1.0), 3, .003)
        box("Lever spindle", (.028, .04, .025), (.395, -.049, 1.005), 3, .001)
        box("Slim lever handle", (.16, .028, .025), (.335, -.066, 1.005), 3, .002)
    elif asset_id == "A10":
        gridded_slab("Single slab with flat three-by-two ceramic color fields",
                     [-.4, -.1358, -.1308, .1308, .1358, .4], [0, .2725, .2775, .55],
                     .025, "XZ", 0, 6)
    elif asset_id == "E01":
        ring("Ventilation grille clipped frame", .42, .2, .04, .021, 1, .012)
        quad("Dark recessed grille backing", .378, .158, .018, .021, 3)
        for i in range(6):
            z = .033 + i * .026
            yz = [(-.015, z+.003), (.014, z+.011), (.014, z+.014), (-.015, z+.006)]
            vertices = [(x, y, h) for x in (-.183, .183) for y, h in yz]
            mesh("Broad louver", vertices, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], 4)
    elif asset_id == "E02":
        loops = [(0, 1.7, 1.2), (.001, 1.7, 1.2), (.006, 1.69, 1.19)]
        vertices = [(x, y, z) for z, w, d in loops for x, y in outline(w, d, .025)]
        vertices += [(x, y, .006) for x, y in outline(1.60, 1.10, .025)]
        faces = [tuple(range(7, -1, -1)), tuple(range(24, 32))]
        faces += [(16+i, 16+(i+1)%8, 24+(i+1)%8, 24+i) for i in range(8)]
        for j in range(2):
            faces += [(j*8+i, j*8+(i+1)%8, (j+1)*8+(i+1)%8, (j+1)*8+i) for i in range(8)]
        obj = mesh("Low-profile mat with shallow beveled rim", vertices, faces, 7)
        # Inner top color is flat; its narrow border is a planar color region.
        uv = obj.data.uv_layers[0]
        for loop in obj.data.polygons[1].loop_indices:
            uv.data[loop].uv = ((10 % 4+.5)/4, (10//4+.5)/4)
    return note


def preview(objects, asset_id, samples):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 4
    scene.view_settings.view_transform = "Standard"
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.film_transparent = False
    scene.world = bpy.data.worlds.new("Neutral preview world")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (.65, .67, .68, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = .65
    points = [obj.matrix_world @ v.co for obj in objects for v in obj.data.vertices]
    low = Vector(tuple(min(p[i] for p in points) for i in range(3)))
    high = Vector(tuple(max(p[i] for p in points) for i in range(3)))
    target, extent = (low+high)/2, max(high-low)
    flat = asset_id in ("A05", "A06", "E02")
    direction = Vector((.75, -1.2, 1.1) if flat else (.35, -1.6, .35))
    if asset_id == "A08": direction = Vector((0, -1, 0))
    bpy.ops.object.camera_add(location=target+direction.normalized()*extent*4)
    camera = bpy.context.object
    camera.name = "PREVIEW_ONLY_Camera"
    camera.rotation_euler = (target-camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    scene.camera = camera
    inverse = camera.rotation_euler.to_quaternion().inverted()
    projected = [inverse @ (p-target) for p in points]
    spanx = max(p.x for p in projected)-min(p.x for p in projected)
    spany = max(p.y for p in projected)-min(p.y for p in projected)
    if spanx/spany > 2.5: resolution = (1024, 512)
    elif spany/spanx > 1.7: resolution = (768, 1024)
    else: resolution = (896, 768)
    scene.render.resolution_x, scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100
    aspect = resolution[0]/resolution[1]
    # AUTO sensor fit uses the longer image axis for orthographic scale.
    camera.data.ortho_scale = max(spanx, spany*aspect)*1.2/min(1, aspect)
    for name, position, power, size in [("Key", (-2.5, -3.5, 4), 400, 3), ("Fill", (3, -1.5, 2), 180, 3), ("Rim", (.5, 2.5, 3), 220, 2)]:
        bpy.ops.object.light_add(type="AREA", location=target+Vector(position)*extent)
        light = bpy.context.object
        light.name = "PREVIEW_ONLY_"+name
        light.data.energy = power*extent*extent
        light.data.size = size*extent
        light.rotation_euler = (target-light.location).to_track_quat("-Z", "Y").to_euler()
    return {"engine": "CYCLES", "device": "CPU", "samples": samples, "resolution": list(resolution),
            "background": "World only; no preview floor or hidden mesh", "cameras_lights_exported": False}


def process(asset_id, row, args, audit_module):
    global PARTS
    paths = {"model": ROOT/f"models/blender/{asset_id}.glb", "blend": ROOT/f"scenes/blender/{asset_id}.blend",
             "preview": ROOT/f"previews/{asset_id}.png", "report": ROOT/f"processing/{asset_id}.json"}
    for path in paths.values():
        path.parent.mkdir(parents=True, exist_ok=True)
        if path.exists() and not args.replace:
            raise FileExistsError(f"Refusing to replace {path}; pass --replace deliberately")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1
    PARTS = []
    palette()
    note = build(asset_id)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in PARTS: obj.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = asset_id+"_"+row["name"].replace(" ", "_")
    obj.data.name = obj.name+"_Mesh"
    bpy.context.scene.cursor.location = (0, 0, 0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    # Joining repeats the same material slot; merge by identity into one slot.
    material = obj.data.materials[0]
    obj.data.materials.clear()
    obj.data.materials.append(material)
    for polygon in obj.data.polygons: polygon.material_index = 0
    obj.data.calc_loop_triangles()
    triangles = len(obj.data.loop_triangles)
    cap = int(row["tri_cap_per_instance"])
    if triangles > cap: raise ValueError(f"{asset_id} exceeds cap {triangles}>{cap}")
    settings = preview([obj], asset_id, args.samples)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(filepath=str(paths["model"]), export_format="GLB", use_selection=True,
                             export_materials="EXPORT", export_texcoords=True, export_normals=True,
                             export_animations=False, export_cameras=False, export_lights=False,
                             export_yup=True, export_draco_mesh_compression_enable=False)
    report = audit_module.audit(paths["model"])
    expected = [float(item[1:]) for item in row["dimensions_m"].split()]
    actual = report["base_geometry_scene_bounds_m"]["dimensions"]
    measured_expected = [expected[0], expected[1], 0 if asset_id == "A08" else expected[2]]
    if any(abs(a-b) > 1e-5 for a,b in zip(actual, measured_expected)):
        raise ValueError(f"{asset_id} dimension mismatch actual {actual} expected {measured_expected}")
    if report["unique_mesh_triangles"] > cap or report["materials_defined"] != 1:
        raise ValueError("Export topology/material check failed")
    exported = audit_module.Document(paths["model"]).data
    if exported.get("cameras") or "KHR_lights_punctual" in exported.get("extensions", {}):
        raise ValueError("Preview setup leaked into GLB")
    referenced = {node.image for mat in bpy.data.materials if mat.use_nodes for node in mat.node_tree.nodes if node.type == "TEX_IMAGE" and node.image and mat.users}
    for image in list(bpy.data.images):
        if image not in referenced and image.type != "RENDER_RESULT": bpy.data.images.remove(image)
    bpy.context.scene.render.filepath = str(paths["preview"])
    bpy.ops.wm.save_as_mainfile(filepath=str(paths["blend"]))
    bpy.ops.render.render(write_still=True)
    record = {"schema_version": 1, "image_id": asset_id, "source_id": asset_id, "name": row["name"],
              "route": "BACKDROP_REFERENCE" if asset_id == "A08" else "BLENDER_REFERENCE",
              "status": "BUILT_REQUIRES_RENDER_REVIEW", "blender_version": bpy.app.version_string,
              "paths": {k: str(v.relative_to(ROOT)) for k,v in paths.items()}, "model_sha256": sha(paths["model"]),
              "triangle_target": int(row["tri_target_per_instance"]), "triangle_cap": cap,
              "budget_source": "../../asset-manifest.csv",
              "actual_triangles": report["unique_mesh_triangles"], "actual_dimensions_xyz_m": actual,
              "actual_bounds_xyz_m": report["base_geometry_scene_bounds_m"],
              "source_dimensions_whd_m": expected, "material_count": report["materials_defined"],
              "mesh_count": report["mesh_count"], "primitive_count": report["primitive_count"],
              "texture_count": report["texture_count"], "image_encoded_bytes": report["image_encoded_bytes"],
              "texture_rgba8_base_bytes_estimate": report["all_images_rgba8_base_bytes_estimate"],
              "texture_rgba8_full_mip_bytes_estimate": report["all_images_rgba8_full_mip_bytes_estimate"],
              "preview_settings": settings, "notes": note, "glb_audit": report,
              "checks": {"finite_dimensions": all(math.isfinite(v) for v in actual), "dimensions_match": True,
                         "triangle_cap_passed": True, "one_material": True, "no_preview_geometry_exported": True},
              "not_run": ["Unity import", "PICO device test", "Quest device test"]}
    paths["report"].write_text(json.dumps(record, indent=2)+"\n")
    print("ARCHITECTURE_BUILT", asset_id, report["unique_mesh_triangles"], "triangles", actual, flush=True)
    return record


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--asset", action="append", choices=IDS)
    parser.add_argument("--replace", action="store_true")
    parser.add_argument("--samples", type=int, default=24)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:] if "--" in sys.argv else [])
    spec = importlib.util.spec_from_file_location("glb_audit", ROOT/"audit_glb.py")
    audit_module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(audit_module)
    rows = {row["id"]: row for row in csv.DictReader((LAB/"asset-manifest.csv").open())}
    results = [process(asset_id, rows[asset_id], args, audit_module) for asset_id in (args.asset or IDS)]
    folder = ROOT/"audits"
    folder.mkdir(exist_ok=True)
    summary = folder/"architecture-blender.json"
    previous = json.loads(summary.read_text()).get("assets", []) if summary.exists() else []
    merged = {row["image_id"]: row for row in previous}
    merged.update({row["image_id"]: row for row in results})
    summary.write_text(json.dumps({"schema_version": 1, "assets": [merged[key] for key in sorted(merged)]}, indent=2)+"\n")


if __name__ == "__main__":
    main()
