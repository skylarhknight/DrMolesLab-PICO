"""Create conservative lightweight derivatives of approved Meshy GLBs.

Run with the installed Blender, for example:
  Blender --background --threads 4 --python prepare_blender.py -- --asset C01

Raw models are immutable. This script retains geometry below the component cap
except for explicitly documented local repairs, reduces base-color texture
resolution, and removes optional PBR inputs. Approved primary dimensions use
uniform scale only; secondary bounds remain measured, not forced. Modular fits,
final shared atlases and rigging remain separate.
Preview cameras/lights are saved in the editable scene but excluded from GLB.
"""

from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import struct
import sys

import bpy
import bmesh
from mathutils import Vector


ROOT = Path(__file__).resolve().parent
LARGE_TEXTURE_PROPS = {"F01", "F04", "F05", "F11-a", "P08"}
NORMAL_REPAIR_ASSETS = {"F01", "F04", "P01", "P07", "P08", "P09", "P11"}


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def triangle_count(objects):
    total = 0
    for obj in objects:
        if obj.type == "MESH":
            obj.data.calc_loop_triangles()
            total += len(obj.data.loop_triangles)
    return total


def geometry_digest(objects):
    """Exact local vertex/polygon hash before origin translation; excludes shading."""
    digest = hashlib.sha256()
    for obj in sorted((o for o in objects if o.type == "MESH"), key=lambda o: o.name):
        digest.update(obj.name.encode("utf-8") + b"\0")
        digest.update(struct.pack("<II", len(obj.data.vertices), len(obj.data.polygons)))
        for vertex in obj.data.vertices:
            digest.update(struct.pack("<fff", *vertex.co))
        for polygon in obj.data.polygons:
            digest.update(struct.pack("<I", len(polygon.vertices)))
            digest.update(struct.pack("<" + "I" * len(polygon.vertices), *polygon.vertices))
    return digest.hexdigest()


def world_bounds(objects):
    points = [obj.matrix_world @ vertex.co for obj in objects if obj.type == "MESH"
              for vertex in obj.data.vertices]
    if not points:
        raise ValueError("Imported model has no mesh vertices.")
    low = Vector(tuple(min(point[i] for point in points) for i in range(3)))
    high = Vector(tuple(max(point[i] for point in points) for i in range(3)))
    return low, high


def bound_report(objects):
    low, high = world_bounds(objects)
    return {"min": list(low), "max": list(high), "dimensions": list(high - low),
            "axes": "Blender X-right, Y-depth, Z-up; authoring scale unvalidated"}


def select_only(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0] if objects else None


def enforce_cap(objects, cap):
    before = triangle_count(objects)
    operations = []
    if before <= cap:
        return {"before": before, "after": before, "cap": cap,
                "status": "UNCHANGED_UNDER_CAP", "operations": operations}
    if any(obj.type == "ARMATURE" for obj in objects):
        raise ValueError("Automatic decimation of a rigged model is not supported.")
    meshes = [obj for obj in objects if obj.type == "MESH"]
    for iteration in range(3):
        total = triangle_count(meshes)
        if total <= cap:
            break
        # The cap, not the lower generation target, is the conservative goal.
        ratio = max(0.001, min(1.0, (cap - len(meshes)) / total))
        for obj in meshes:
            if obj.data.shape_keys:
                raise ValueError("Automatic decimation of shape-key geometry is not supported.")
            count_before = triangle_count([obj])
            if count_before <= 4:
                continue
            select_only([obj])
            modifier = obj.modifiers.new("Component cap reduction", "DECIMATE")
            modifier.decimate_type = "COLLAPSE"
            modifier.ratio = ratio
            modifier.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=modifier.name)
            operations.append({"object": obj.name, "iteration": iteration + 1,
                               "ratio": ratio, "before": count_before,
                               "after": triangle_count([obj])})
    after = triangle_count(meshes)
    if after > cap:
        raise ValueError(f"Component remains above cap: {after} > {cap}.")
    return {"before": before, "after": after, "cap": cap,
            "status": "DECIMATED_TO_CAP_REQUIRES_VISUAL_REVIEW", "operations": operations}


def basecolor_materials(objects, asset_id, texture_limit):
    materials = list(dict.fromkeys(slot.material for obj in objects if obj.type == "MESH"
                                   for slot in obj.material_slots if slot.material))
    report = []
    resized = {}
    texture_dir = ROOT / "textures" / "vr"
    texture_dir.mkdir(parents=True, exist_ok=True)
    for material in materials:
        if not material.use_nodes:
            raise ValueError(f"Material {material.name} has no supported node graph.")
        nodes, links = material.node_tree.nodes, material.node_tree.links
        principled = [node for node in nodes if node.type == "BSDF_PRINCIPLED"]
        if len(principled) != 1:
            raise ValueError(f"Material {material.name} needs manual shader simplification.")
        shader = principled[0]
        original_nodes = [node.type for node in nodes]
        keep = {shader}
        outputs = [node for node in nodes if node.type == "OUTPUT_MATERIAL"]
        keep.update(outputs)

        def ancestors(node):
            if node in keep:
                return
            keep.add(node)
            for socket in node.inputs:
                for link in socket.links:
                    ancestors(link.from_node)

        for link in shader.inputs["Base Color"].links:
            ancestors(link.from_node)
        for socket in shader.inputs:
            if socket.name != "Base Color":
                for link in list(socket.links):
                    links.remove(link)
        for node in list(nodes):
            if node not in keep:
                nodes.remove(node)
        for output in outputs:
            for socket in output.inputs:
                for link in list(socket.links):
                    links.remove(link)
            links.new(shader.outputs["BSDF"], output.inputs["Surface"])
        values = {"Metallic": 0.0, "Roughness": 0.82, "Alpha": 1.0,
                  "Transmission Weight": 0.0, "Coat Weight": 0.0,
                  "Emission Strength": 0.0, "Subsurface Weight": 0.0,
                  "Specular IOR Level": 0.5}
        for name, value in values.items():
            if name in shader.inputs:
                shader.inputs[name].default_value = value
        material.diffuse_color = (*material.diffuse_color[:3], 1.0)
        used_textures = []
        for node in nodes:
            if node.type != "TEX_IMAGE" or node.image is None:
                continue
            original = node.image
            key = original.as_pointer()
            if key not in resized:
                size = tuple(original.size)
                if not size[0] or not size[1]:
                    raise ValueError(f"Image {original.name} has no pixels.")
                image = original.copy()
                image.name = f"{asset_id}_BaseColor_{len(resized) + 1:02d}"
                factor = min(1.0, texture_limit / max(size))
                new_size = (max(1, round(size[0] * factor)), max(1, round(size[1] * factor)))
                if new_size != size:
                    image.scale(*new_size)
                image.file_format = "PNG"
                path = texture_dir / (image.name + ".png")
                image.filepath_raw = str(path)
                image.save()
                # An imported packed image copy may still carry its original
                # encoded payload even after scale/save. Reload the new PNG as
                # a fresh datablock so both packing and glTF export use it.
                reduced = bpy.data.images.load(str(path), check_existing=False)
                reduced.name = image.name + "_Packed"
                reduced.colorspace_settings.name = original.colorspace_settings.name
                reduced.pack()
                bpy.data.images.remove(image)
                resized[key] = (reduced, {"source_name": original.name,
                                       "original_size": list(size), "reduced_size": list(new_size),
                                       "file": path.relative_to(ROOT).as_posix(), "sha256": sha256(path),
                                       "packed_in_blend": bool(reduced.packed_file)})
            node.image = resized[key][0]
            used_textures.append(resized[key][1])
        report.append({"material": material.name, "original_node_types": original_nodes,
                       "derived_node_types": [node.type for node in nodes],
                       "basecolor_textures": used_textures, "fixed_shader_values": values,
                       "final_shared_atlas": "NOT_AUTHORED"})
    if not materials:
        raise ValueError("Imported model has no assigned material.")
    return report


def repair_imported_normals(objects, asset_id):
    """Repair verified invalid split normals; never alter raw files or silhouette."""
    if asset_id not in NORMAL_REPAIR_ASSETS:
        return {"status": "NOT_REQUIRED_BY_CURRENT_REVIEW", "operations": []}
    operations = []
    before_hash = geometry_digest(objects)
    for obj in (obj for obj in objects if obj.type == "MESH"):
        mesh = obj.data
        select_only([obj])
        before_points = {tuple(vertex.co) for vertex in mesh.vertices}
        vertices_before = len(mesh.vertices)
        triangles_before = triangle_count([obj])
        had_custom_normals = mesh.has_custom_normals
        # Clearing the actual custom-normal layer is necessary. Assigning zero
        # vectors retained invalid shading in these imported models.
        if had_custom_normals:
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-6)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        for polygon in mesh.polygons:
            polygon.use_smooth = True
        mesh.set_sharp_from_angle(angle=math.radians(35))
        mesh.update()
        after_points = {tuple(vertex.co) for vertex in mesh.vertices}
        triangles_after = triangle_count([obj])
        if before_points != after_points or triangles_before != triangles_after:
            raise ValueError("Verified normal repair unexpectedly changed surface positions or triangle count.")
        operations.append({
            "object": obj.name, "removed_imported_custom_normals": had_custom_normals,
            "weld_distance": 1e-6, "vertices_before": vertices_before,
            "vertices_after": len(mesh.vertices), "triangles_before": triangles_before,
            "triangles_after": triangles_after, "unique_vertex_position_sets_identical": True,
            "consistent_face_winding_recalculated": True, "sharp_angle_degrees": 35,
            "weighted_normal_modifier": False, "uv_loop_coordinates_retained": True,
        })
    return {"status": "INVALID_IMPORTED_SPLIT_NORMALS_REPAIRED",
            "geometry_sha256_before": before_hash, "geometry_sha256_after": geometry_digest(objects),
            "scope": "Coincident-vertex welding and face winding only; surface positions and triangle counts preserved.",
            "operations": operations,
            "remaining": "Baked triangular UV seams and source surface irregularities still require art cleanup."}


def repair_cabinet_panels(objects, asset_id):
    """Replace verified coincident infills, then use clean per-face palette UVs."""
    if asset_id not in {"F01", "F04"}:
        return {"status": "NOT_APPLICABLE"}, None
    meshes = [obj for obj in objects if obj.type == "MESH"]
    if len(meshes) != 1:
        raise ValueError("Cabinet repair expects its inspected single mesh.")
    obj, = meshes
    mesh = obj.data
    before_triangles = triangle_count(meshes)
    before_hash = geometry_digest(meshes)
    # Coordinates measured on the imported source after translation only.
    # Each region contains the two coincident and oppositely triangulated infills.
    specs = {
        "F01": [(-.423, -.108, .180, .512, -.268, -.261, -.266),
                (-.002, .420, .180, .623, -.268, -.260, -.2655)],
        "F04": [(-.434, -.038, .081, .829, -.214, -.207, -.211),
                (.028, .424, .082, .829, -.214, -.207, -.211)],
    }[asset_id]
    bm = bmesh.new()
    bm.from_mesh(mesh)
    removed, added = [], []
    for panel_index, (x0, x1, z0, z1, y0, y1, front_y) in enumerate(specs):
        candidates = [face for face in bm.faces if all(
            x0 <= vertex.co.x <= x1 and z0 <= vertex.co.z <= z1 and y0 <= vertex.co.y <= y1
            for vertex in face.verts)]
        expected_faces = [6, 10][panel_index] if asset_id == "F01" else 6
        if len(candidates) != expected_faces:
            raise ValueError(f"Unexpected {asset_id} infill selection: {len(candidates)} faces, expected {expected_faces}.")
        removed.append(len(candidates))
        bmesh.ops.delete(bm, geom=candidates, context="FACES")
        # Small closed slab stays hidden behind the unchanged inset trim.
        corners = [bm.verts.new(co) for co in [
            (x0, front_y, z0), (x1, front_y, z0), (x1, front_y, z1), (x0, front_y, z1),
            (x0, front_y + .002, z0), (x1, front_y + .002, z0),
            (x1, front_y + .002, z1), (x0, front_y + .002, z1),
        ]]
        for indices in [(0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]:
            bm.faces.new([corners[i] for i in indices])
        added.append(12)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    # Hard faces read as intentional broad planes; triangulation is hidden by
    # the uniform palette instead of baked high-frequency crease shading.
    for face in mesh.polygons:
        face.use_smooth = False
    mesh.update()
    # One compact procedural palette texture and one existing material.
    # These are per-asset swatches, not the future shared scene atlas.
    palette = [(0.59, .70, .75, 1), (.89, .91, .89, 1),
               (.20, .36, .43, 1), (.62, .79, .78, 1)]
    width, height = 32, 8
    image = bpy.data.images.new(f"{asset_id}_CleanPalette", width=width, height=height)
    image.colorspace_settings.name = "sRGB"
    image.pixels.foreach_set([v for y in range(height) for x in range(width) for v in palette[x // 8]])
    image.file_format = "PNG"
    path = ROOT / "textures" / "vr" / f"{asset_id}_CleanPalette.png"
    image.filepath_raw = str(path)
    image.save()
    image.pack()
    material = mesh.materials[0]
    texture_node = next(node for node in material.node_tree.nodes if node.type == "TEX_IMAGE")
    texture_node.image = image
    texture_node.interpolation = "Closest"
    uv = mesh.uv_layers.active or mesh.uv_layers.new(name="UVMap")
    counts = [0, 0, 0, 0]
    for face in mesh.polygons:
        center = face.center
        index = 0
        if asset_id == "F01":
            if center.z > .680: index = 1
            if center.y < -.245 and -.45 < center.x < .445 and .153 < center.z < .653: index = 1
            if center.y < -.282 and .20 < center.z < .66: index = 2
        else:
            if center.z > .882: index = 1
            if center.y < -.233: index = 2
            if -.215 <= center.y <= -.206 and .080 < center.z < .830 and (
                -.435 < center.x < -.038 or .028 < center.x < .425): index = 3
        for loop in face.loop_indices:
            uv.data[loop].uv = ((index + .5) / 4, .5)
        counts[index] += 1
    mesh.update()
    texture_report = {"material": material.name, "derived_node_types": [node.type for node in material.node_tree.nodes],
                      "basecolor_textures": [{"source_name": "procedural clean palette", "original_size": None,
                        "reduced_size": [width, height], "file": path.relative_to(ROOT).as_posix(),
                        "sha256": sha256(path), "packed_in_blend": True}],
                      "palette_rgba_srgb": palette, "polygon_counts_per_swatch": counts,
                      "final_shared_atlas": "NOT_AUTHORED"}
    report = {"status": "COINCIDENT_INFILL_REPLACED_AND_CLEAN_PALETTE_ASSIGNED",
              "triangles_before": before_triangles, "triangles_after": triangle_count(meshes),
              "removed_triangles_per_infill": removed, "new_closed_slab_triangles_per_infill": added,
              "geometry_sha256_before": before_hash, "geometry_sha256_after": geometry_digest(meshes),
              "preserved": "Cabinet frame, handles, inset trim, outer silhouette; raw model unchanged.",
              "changed": "Two overlapping door/pane infills replaced with flat closed slabs; per-face clean enamel/pane palette replaces baked crease texture; flat face normals.",
              "coordinate_space": "Translated source units, not metric-normalized"}
    return report, [texture_report]


def normalize_origin(objects):
    low, high = world_bounds(objects)
    offset = Vector(((low.x + high.x) * 0.5, (low.y + high.y) * 0.5, low.z))
    for obj in objects:
        if obj.parent not in objects:
            obj.matrix_world.translation -= offset
    bpy.context.view_layer.update()
    meshes = [obj for obj in objects if obj.type == "MESH"]
    bpy.context.scene.cursor.location = (0, 0, 0)
    select_only(meshes)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return {"translation_applied": list(-offset), "scale_applied": 1.0,
            "rotation_applied": [0, 0, 0], "exact_source_dimensions": "NOT_NORMALIZED"}


def clean_prop_materials(objects, asset_id):
    if asset_id not in {"P01", "P07", "P08", "P09", "P11"}:
        return {"status": "NOT_APPLICABLE"}, None
    obj, = [obj for obj in objects if obj.type == "MESH"]
    mesh = obj.data
    material = mesh.materials[0]
    texture_node = next(node for node in material.node_tree.nodes if node.type == "TEX_IMAGE")
    source_image = texture_node.image
    pixels = list(source_image.pixels)
    width, height = source_image.size
    source_uv = mesh.uv_layers.active.data
    colors = []
    for face in mesh.polygons:
        uv = sum((source_uv[loop].uv for loop in face.loop_indices), Vector((0, 0))) / len(face.loop_indices)
        pixel = (min(height - 1, max(0, int(uv.y * height))) * width + min(width - 1, max(0, int(uv.x * width)))) * 4
        colors.append(pixels[pixel:pixel + 3])
    before_hash, triangles_before = geometry_digest([obj]), triangle_count([obj])
    geometry_changes = []
    if asset_id == "P01":
        # The imported bottle has overlapping neck/shoulder surfaces in addition
        # to its broken label. Reconstruct the same simple source silhouette as
        # coherent rings instead of retaining hidden intersecting triangles.
        vertices,faces,swatches=[],[],[]
        def lathe(rings,sides,swatch):
            start=len(vertices)
            for z,radius in rings:
                vertices.extend((radius*math.cos(i*math.tau/sides),radius*math.sin(i*math.tau/sides),z) for i in range(sides))
            faces.append(tuple(start+i for i in reversed(range(sides))));swatches.append(swatch)
            for ring in range(len(rings)-1):
                for i in range(sides):
                    a=start+ring*sides+i;b=start+ring*sides+(i+1)%sides
                    faces.append((a,b,b+sides,a+sides));swatches.append(swatch)
            end=start+(len(rings)-1)*sides
            faces.append(tuple(end+i for i in range(sides)));swatches.append(swatch)
        lathe([(0,.235),(.050,.2855),(.580,.2855),(.720,.140),(.815,.140)],12,4)
        lathe([(.800,.200),(.998,.200)],8,2)
        columns=[(-.210,-.184),(-.143,-.250),(0,-.289),(.143,-.250),(.210,-.184)]
        for i in range(4):
            start=len(vertices)
            vertices.extend([(columns[i][0],columns[i][1],.220),(columns[i+1][0],columns[i+1][1],.220),
                             (columns[i+1][0],columns[i+1][1],.490),(columns[i][0],columns[i][1],.490)])
            faces.append(tuple(start+k for k in range(4)));swatches.append(1)
        mesh.clear_geometry();mesh.from_pydata(vertices,[],faces);mesh.update()
        for face,swatch in zip(mesh.polygons,swatches):face.material_index=swatch+1
        mesh.uv_layers.new(name="UVMap")
        geometry_changes.append({"operation":"reconstruct coherent faceted bottle body, shoulder, neck, stopper and four-segment label from inspected source silhouette",
                                 "source_triangles_replaced":triangles_before,"body_radial_segments":12,"cap_radial_segments":8})
    if asset_id == "P11":
        bm = bmesh.new(); bm.from_mesh(mesh)
        outline = [(-.136,.092),(.136,.092),(.320,.289),(.320,.712),(.136,.906),(-.136,.906),(-.320,.712),(-.320,.289)]
        def inside(x,z):
            return all((outline[(i+1)%8][0]-a)*(z-b)-(outline[(i+1)%8][1]-b)*(x-a) >= -.001
                       for i,(a,b) in enumerate(outline))
        candidates = [f for f in bm.faces if all(v.co.y < -.04 and inside(v.co.x,v.co.z) for v in f.verts)]
        removed = len(candidates)
        bmesh.ops.delete(bm,geom=candidates,context="FACES")
        def planar_face(points,y,swatch):
            f=bm.faces.new([bm.verts.new((x,y,z)) for x,z in points]);f.material_index=swatch+1
        planar_face(outline,-.130,1)
        for i in range(12):
            a=i*math.tau/12;rx=.287;rz=.373
            cx,cz=rx*math.sin(a),.499+rz*math.cos(a)
            dx,dz=math.sin(a)*.040,math.cos(a)*.040
            tx,tz=math.cos(a)*.006,-math.sin(a)*.006
            planar_face([(cx-dx-tx,cz-dz-tz),(cx-dx+tx,cz-dz+tz),(cx+tx,cz+tz),(cx-tx,cz-tz)],-.132,2)
        for angle,length,width in [(-50,.235,.025),(55,.290,.016)]:
            a=math.radians(angle);dx,dz=math.sin(a)*length,math.cos(a)*length
            tx,tz=math.cos(a)*width/2,-math.sin(a)*width/2
            planar_face([(-tx,.499-tz),(tx,.499+tz),(dx+tx,.499+dz+tz),(dx-tx,.499+dz-tz)],-.134,2)
        planar_face([(.043*math.cos(i*math.tau/8),.499+.043*math.sin(i*math.tau/8)) for i in range(8)],-.136,3)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
        geometry_changes.append({"operation":"replace malformed clock face marks/hands with clean planar octagonal face, twelve marks and two static hands",
                                 "source_faces_removed":removed,"new_visible_face_y_source_units":-.130})
    if asset_id == "P08":
        # Surface-projected trim restores small source outfit details without
        # bringing back the baked triangle crease texture.
        def surface(x,z):
            hit,position,normal,index=obj.ray_cast(Vector((x,-2,z)),Vector((0,1,0)))
            if not hit:raise ValueError("Coat trim projection missed its source surface.")
            return (x,position.y-.0015,z)
        bm=bmesh.new();bm.from_mesh(mesh)
        for side in [-1,1]:
            sleeve_faces=[f for f in bm.faces if all(v.co.x*side>.20 for v in f.verts)]
            sleeve_edges={edge for face in sleeve_faces for edge in face.edges}
            sleeve_verts={vertex for face in sleeve_faces for vertex in face.verts}
            bmesh.ops.bisect_plane(bm,geom=list(sleeve_verts)+list(sleeve_edges)+sleeve_faces,dist=1e-6,
                                  plane_co=(0,0,.290),plane_no=(0,0,1),clear_inner=False,clear_outer=False)
        added=0
        def trim(points,swatch):
            nonlocal added
            f=bm.faces.new([bm.verts.new(surface(x,z)) for x,z in points]);f.material_index=swatch+1
            added+=len(points)-2
        for x in [-.105,.105]:
            x0,x1=x-.052,x+.052;z0,z1=.315,.395
            front=min(surface(px,pz)[1] for px in [x0,x,x1] for pz in [z0,(z0+z1)/2,z1])-.003
            for points,swatch,offset in [([(x0,z0),(x1,z0),(x1,z1),(x0,z1)],1,0),
                                        ([(x0,z1-.010),(x1,z1-.010),(x1,z1),(x0,z1)],0,-.001)]:
                f=bm.faces.new([bm.verts.new((px,front+offset,pz)) for px,pz in points]);f.material_index=swatch+1
                added+=2
        for z in [.43,.53,.63]:
            trim([(.008*math.cos(i*math.tau/6),z+.008*math.sin(i*math.tau/6)) for i in range(6)],3)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(mesh);bm.free()
        geometry_changes.append({"operation":"split sleeve cuff boundary and add two clean pocket panels with blue top trims plus three mint buttons",
                                 "trim_triangles_added":added,"cuff_boundary_z_source_units":.290})
    palette = [(0.59,.70,.75,1),(.89,.91,.89,1),(.20,.36,.43,1),(.62,.79,.78,1),
               (.72,.47,.20,1),(.48,.65,.43,1)]
    image = bpy.data.images.new(f"{asset_id}_CleanPalette", width=48, height=8)
    image.colorspace_settings.name = "sRGB"
    image.pixels.foreach_set([v for y in range(8) for x in range(48) for v in palette[x // 8]])
    image.file_format = "PNG"
    path = ROOT / "textures" / "vr" / f"{asset_id}_CleanPalette.png"
    image.filepath_raw = str(path); image.save(); image.pack()
    texture_node.image = image; texture_node.interpolation = "Closest"
    uv = mesh.uv_layers.active.data
    counts = [0] * len(palette)
    for face in mesh.polygons:
        x,y,z = face.center
        if asset_id == "P01":
            index = face.material_index - 1
        elif face.material_index > 0:
            index = face.material_index - 1
        else:
            # Topology edits may reindex old polygons; new visible clock face
            # covers the untextured body, so its casing uses one calm blue.
            r,g,b = colors[face.index] if asset_id not in {"P11","P08"} else (.59,.70,.75)
            if asset_id == "P07":
                index = 2 if max(r,g,b) < .43 else 3 if g >= b-.025 and r > .4 else 0
            elif asset_id == "P08":
                index = 0 if z>.90 else 1
                if abs(x)>.23 and max(mesh.vertices[v].co.z for v in face.vertices)<.291:index=0
            elif asset_id == "P09":
                index = 5 if g > r+.035 and g > b+.035 else 1
            else:
                index = 1 if r > .65 and max(r,g,b)-min(r,g,b) < .10 else 2 if max(r,g,b) < .4 else 3 if g > b-.025 and g > r+.08 else 0
        face.material_index = 0
        face.use_smooth = asset_id == "P09" and z < .58
        for loop in face.loop_indices:
            uv[loop].uv = ((index + .5) / len(palette), .5)
        counts[index] += 1
    mesh.update()
    return {"status": "CLEAN_PALETTE_AND_LOCAL_GEOMETRY_REPAIR",
            "geometry_sha256_before": before_hash, "geometry_sha256_after": geometry_digest([obj]),
            "triangles_before": triangles_before, "triangles_after": triangle_count([obj]),
            "geometry_changes": geometry_changes, "material_change": "Per-face procedural palette replaces baked triangular crease shading; one opaque matte material.",
            "preserved": "Source silhouette and coherent modeled details; raw file unchanged."}, [{
                "material": material.name, "derived_node_types": [node.type for node in material.node_tree.nodes],
                "basecolor_textures": [{"source_name": "procedural clean palette", "original_size": None,
                    "reduced_size": [48,8], "file": path.relative_to(ROOT).as_posix(),
                    "sha256": sha256(path), "packed_in_blend": True}],
                "palette_rgba_srgb": palette, "polygon_counts_per_swatch": counts,
                "final_shared_atlas": "NOT_AUTHORED"}]


def normalize_known_dimensions(objects, asset_id):
    low, high = world_bounds(objects)
    before = high - low
    heights = {"C01": .85, "C02": 1.00, "C03": .68}
    # Explicitly authorized primary dimensions; secondary dimensions remain
    # measured. Uniform scaling preserves each approved generated silhouette.
    prop_primary = {"F01": (2,.86), "F04": (2,.95), "P01": (2,.22), "P08": (2,.65), "P09": (2,.24),
                    "P11": (2,.36), "P07": (0,.18)}
    if asset_id in heights:
        factor = heights[asset_id] / before.z
        factors = Vector((factor, factor, factor))
        policy = "UNIFORM_APPROVED_CHARACTER_HEIGHT_INCLUDING_EARS_OR_QUILLS"
    elif asset_id in prop_primary:
        axis, length = prop_primary[asset_id]
        factor = length / before[axis]
        factors = Vector((factor, factor, factor))
        policy = "UNIFORM_APPROVED_PROP_PRIMARY_DIMENSION"
    else:
        return {"status": "NOT_NORMALIZED_IN_THIS_PIPELINE"}
    triangles_before = triangle_count(objects)
    for obj in objects:
        if obj.parent not in objects:
            for axis in range(3):
                obj.scale[axis] *= factors[axis]
    bpy.context.view_layer.update()
    select_only(objects)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if triangle_count(objects) != triangles_before:
        raise ValueError("Scale normalization changed triangle count.")
    return {"status": policy, "basis": "ArtSource/VRLaboratory/asset-manifest.csv dimensions_m",
            "scale_xyz": list(factors), "dimensions_before_blender_xyz": list(before),
            "dimensions_after_blender_xyz": list(world_bounds(objects)[1] - world_bounds(objects)[0]),
            "shape_preserved_under_uniform_scale": True,
            "triangle_count_unchanged": True, "uv_coordinates_unchanged_by_scale": True,
            "character_apose_width_not_forced_to_body_footprint": asset_id in heights}


def make_preview(objects, resolution, samples, azimuth):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.render.threads_mode = "FIXED"
    scene.render.threads = 4
    scene.render.resolution_x = scene.render.resolution_y = resolution
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.exposure = 0
    scene.view_settings.gamma = 1
    world = bpy.data.worlds.new("Preview neutral studio")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.72, 0.75, 0.77, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.65
    studio = bpy.data.collections.new("PREVIEW_ONLY_not_exported")
    scene.collection.children.link(studio)

    def move_to_studio(obj):
        for collection in list(obj.users_collection):
            collection.objects.unlink(obj)
        studio.objects.link(obj)

    low, high = world_bounds(objects)
    target = (low + high) * 0.5
    extent = max(high - low)
    angle = math.radians(azimuth)
    direction = Vector((math.sin(angle), -math.cos(angle), 0.35)).normalized()
    bpy.ops.object.camera_add(location=target + direction * extent * 4)
    camera = bpy.context.object
    camera.name = "Preview camera"
    move_to_studio(camera)
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.lens = 50
    scene.camera = camera
    rotation = camera.rotation_euler.to_quaternion().inverted()
    points = [rotation @ (obj.matrix_world @ vertex.co - target)
              for obj in objects if obj.type == "MESH" for vertex in obj.data.vertices]
    span_x = max(p.x for p in points) - min(p.x for p in points)
    span_y = max(p.y for p in points) - min(p.y for p in points)
    projected_center = Vector(((max(p.x for p in points) + min(p.x for p in points)) * 0.5,
                               (max(p.y for p in points) + min(p.y for p in points)) * 0.5, 0))
    camera.location += camera.rotation_euler.to_quaternion() @ projected_center
    camera.data.ortho_scale = max(span_x, span_y) * 1.20
    for name, position, power, size in [
        ("Preview key", (-2.5, -3.5, 4.0), 450, 3.0),
        ("Preview fill", (3.0, -1.5, 2.0), 220, 3.0),
        ("Preview rim", (0.5, 2.5, 3.0), 300, 2.0),
    ]:
        bpy.ops.object.light_add(type="AREA", location=target + Vector(position) * extent)
        light = bpy.context.object
        light.name = name
        move_to_studio(light)
        light.data.energy = power * extent * extent
        light.data.shape = "DISK"
        light.data.size = size * extent
        light.rotation_euler = (target - light.location).to_track_quat("-Z", "Y").to_euler()
    return {"engine": "CYCLES", "device": "CPU", "samples": samples,
            "resolution": [resolution, resolution], "camera": "orthographic", "view_transform": "AgX",
            "azimuth_degrees_from_blender_negative_y": azimuth,
            "background": "neutral world, no floor geometry", "studio_exported": False}


def process(asset_id, args, audit_module):
    budgets = json.loads((ROOT / "budgets.json").read_text())["images"]
    if asset_id not in budgets:
        raise ValueError(f"No explicit component budget for {asset_id}.")
    budget = budgets[asset_id]
    raw = ROOT / "models" / "raw" / f"{asset_id}.glb"
    if not raw.is_file():
        raise FileNotFoundError(raw)
    output = ROOT / "models" / "vr" / f"{asset_id}.glb"
    blend = ROOT / "scenes" / "blender" / f"{asset_id}.blend"
    preview = ROOT / "previews" / f"{asset_id}.png"
    report_path = ROOT / "processing" / f"{asset_id}.json"
    for path in (output, blend, preview, report_path):
        path.parent.mkdir(parents=True, exist_ok=True)
        if path.exists() and not args.replace:
            raise FileExistsError(f"Derivative exists; use --replace deliberately: {path}")
    raw_hash = sha256(raw)
    raw_audit = audit_module.audit(raw)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.import_scene.gltf(filepath=str(raw))
    objects = list(bpy.context.scene.objects)
    before_bounds = bound_report(objects)
    before_geometry_hash = geometry_digest(objects)
    cap_result = enforce_cap(objects, int(budget["cap"]))
    after_geometry_hash = geometry_digest(objects)
    cap_result.update(imported_geometry_sha256_before=before_geometry_hash,
                      imported_geometry_sha256_after=after_geometry_hash,
                      hash_scope="Exact local vertex coordinates and polygon indices before origin translation; excludes shading.")
    if cap_result["status"] == "UNCHANGED_UNDER_CAP" and before_geometry_hash != after_geometry_hash:
        raise ValueError("Geometry changed despite being below the component cap.")
    normal_repair = repair_imported_normals(objects, asset_id)
    texture_limit = 512 if asset_id.startswith("C") else 256 if asset_id in LARGE_TEXTURE_PROPS else 128
    materials = basecolor_materials(objects, asset_id, texture_limit)
    transform = normalize_origin(objects)
    cabinet_repair, replacement_materials = repair_cabinet_panels(objects, asset_id)
    if replacement_materials:
        materials = replacement_materials
    prop_repair, replacement_materials = clean_prop_materials(objects, asset_id)
    if replacement_materials:
        materials = replacement_materials
    metric_normalization = normalize_known_dimensions(objects, asset_id)
    after_bounds = bound_report(objects)
    preview_settings = make_preview(objects, args.resolution, args.samples, args.azimuth)
    select_only(objects)
    bpy.ops.export_scene.gltf(
        filepath=str(output), export_format="GLB", export_image_format="AUTO",
        export_keep_originals=False, export_materials="EXPORT", export_yup=True,
        export_texcoords=True, export_normals=True, export_animations=False,
        export_cameras=False, export_lights=False, export_extras=False,
        export_draco_mesh_compression_enable=False, use_selection=True,
    )
    derived_audit = audit_module.audit(output)
    exported = audit_module.Document(output).data
    actual_triangles = derived_audit["scene"]["triangles_submitted"]
    if actual_triangles > budget["cap"]:
        raise ValueError(f"Exported GLB exceeds component cap: {actual_triangles} > {budget['cap']}.")
    if any(max(image["width"], image["height"]) > texture_limit for image in derived_audit["images"]):
        raise ValueError("Exported GLB did not preserve reduced texture dimensions.")
    if exported.get("cameras") or "KHR_lights_punctual" in exported.get("extensions", {}):
        raise ValueError("Preview camera or lights leaked into the GLB.")
    for material in exported.get("materials", []):
        if any(name in material for name in ("normalTexture", "occlusionTexture", "emissiveTexture")):
            raise ValueError("Optional PBR texture survived material simplification.")
        if "metallicRoughnessTexture" in material.get("pbrMetallicRoughness", {}):
            raise ValueError("Metallic/roughness texture survived material simplification.")
    if sha256(raw) != raw_hash:
        raise ValueError("Raw source changed during processing.")
    # Remove unused imported high-resolution images before saving an editable packed derivative.
    referenced = {node.image for material in bpy.data.materials if material.use_nodes
                  for node in material.node_tree.nodes if node.type == "TEX_IMAGE" and node.image}
    for image in list(bpy.data.images):
        if image not in referenced and image.type != "RENDER_RESULT":
            bpy.data.images.remove(image)
    bpy.context.scene.render.filepath = str(preview)
    bpy.ops.wm.save_as_mainfile(filepath=str(blend))
    bpy.ops.render.render(write_still=True)
    report = {
        "schema_version": 1, "image_id": asset_id, "source_id": budget["source_id"],
        "status": "DERIVATIVE_EXPORTED_REQUIRES_VISUAL_REVIEW", "blender_version": bpy.app.version_string,
        "raw_model": raw.relative_to(ROOT).as_posix(), "raw_sha256": raw_hash,
        "vr_model": output.relative_to(ROOT).as_posix(), "blend_scene": blend.relative_to(ROOT).as_posix(),
        "preview": preview.relative_to(ROOT).as_posix(), "component_budget": budget,
        "geometry_processing": cap_result, "normal_repair": normal_repair,
        "cabinet_panel_repair": cabinet_repair, "prop_cleanup": prop_repair,
        "metric_normalization": metric_normalization, "texture_max_dimension": texture_limit,
        "materials": materials, "origin_normalization": transform,
        "bounds_before_blender_axes": before_bounds, "bounds_after_blender_axes": after_bounds,
        "raw_audit": raw_audit, "derived_audit": derived_audit, "preview_settings": preview_settings,
        "checks": {"raw_unchanged": True, "exported_triangles_within_component_cap": True,
                   "exported_texture_dimensions_within_limit": True, "basecolor_only_material_graphs": True,
                   "no_preview_camera_or_lights_in_glb": True},
        "not_completed": ["exact source scale and component fits", "final shared atlases/materials",
                          "manual topology and hidden-surface inspection", "character rigging/animation",
                          "Unity import", "PICO/Quest device performance"],
    }
    report_path.write_text(json.dumps(report, indent=2) + "\n")
    print(f"VR_LAB_DERIVATIVE {asset_id}: {actual_triangles} triangles <= {budget['cap']}; "
          f"texture limit {texture_limit}; report {report_path}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--asset", action="append", required=True, help="Approved image ID; repeat for an explicit batch")
    parser.add_argument("--replace", action="store_true", help="Deliberately replace existing derived outputs only")
    parser.add_argument("--resolution", type=int, default=1024)
    parser.add_argument("--samples", type=int, default=32)
    parser.add_argument("--azimuth", type=float, default=25, help="Preview angle only, measured from Blender -Y")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    if not 128 <= args.resolution <= 2048 or not 1 <= args.samples <= 128:
        parser.error("Preview resolution/samples outside supported bounds.")
    spec = importlib.util.spec_from_file_location("vr_lab_glb_audit", ROOT / "audit_glb.py")
    audit_module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(audit_module)
    for asset_id in args.asset:
        process(asset_id, args, audit_module)


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        raise SystemExit(1)
