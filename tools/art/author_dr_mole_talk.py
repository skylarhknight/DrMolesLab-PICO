"""Add the Talk performance to the repaired Dr Mole source. Run with Blender 5.

Blender --background --python tools/art/author_dr_mole_talk.py -- --source repaired.blend --output talking.blend
The original vertices/UVs stay in place. The cut line is closed in every old
pose; a Head-child Jaw only opens during Talk. Existing Actions are untouched.
"""

import argparse
import hashlib
import json
import math
import sys
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

BASE_SHA = "b09548e6f7b820436d52f5b7b215ffafbbb7622ff4493998bfab59839696f88f"
START, END = 1463, 1559
HINGE = (0.028, -0.320, 0.245)
TALK = dict(
    name="Talk",
    start=1,
    end=97,
    loop=True,
    reel_start=START,
    reel_end=END,
    description="Three short conversational phrases with articulated jaw, breath pauses, a listening blink, and one small paw gesture.",
)


def smooth(value):
    t = max(0.0, min(1.0, value))
    return t * t * (3.0 - 2.0 * t)


def cut_plane(point):
    # The long nose overhangs the face. Keep the commissures higher and further
    # back than the middle of the lip, like a small relaxed mammalian mouth.
    return point.z - (0.2285 + 0.17 * (point.y + 0.455))


def gape_falloff(point):
    return smooth((-0.320 - point.y) / 0.097)


def material(name, color):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, 1)
    mat.use_nodes = True
    bs = mat.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = (*color, 1)
    bs.inputs["Roughness"].default_value = 0.8
    bs.inputs["Specular IOR Level"].default_value = 0.18
    return mat


def form_mouth():
    original = bpy.data.objects["Mole_Skin"]
    old = original.data
    users = [o for o in bpy.data.objects if o.type == "MESH" and o.data == old]
    layout = [g.name for g in original.vertex_groups]
    points = [v.co.copy() for v in old.vertices]
    weights = [
        {layout[g.group]: g.weight for g in v.groups if g.weight > 0}
        for v in old.vertices
    ]
    # UV and normal seams duplicate vertices. Walk from the nose across
    # coincident vertices to isolate the muzzle from nearby paws and chest.
    welded = [tuple(round(t, 6) for t in p) for p in points]
    graph = {key: set() for key in welded}
    for e in old.edges:
        a, b = (welded[i] for i in e.vertices)
        graph[a].add(b)
        graph[b].add(a)
    start = min(graph, key=lambda k: k[1])
    core = {start}
    queue = [start]
    while queue:
        for b in graph[queue.pop()]:
            if b not in core and b[1] < -0.23:
                core.add(b)
                queue.append(b)

    def lower_weights(original_weights, point):
        # Jaw is a child of Head. Moving only the Head share preserves the
        # original Nose contribution and the old pose when Jaw is at rest.
        weights = dict(original_weights)
        amount = weights.get("Head", 0) * gape_falloff(point)
        if amount > 0:
            weights["Head"] -= amount
            weights["Jaw"] = amount
        return weights

    source_weights = [dict(w) for w in weights]
    for i, p in enumerate(points):
        if welded[i] in core and cut_plane(p) < 0:
            weights[i] = lower_weights(weights[i], p)
    uv_layers = list(old.uv_layers)
    faces = []
    corner_normals = []
    corner_uv = [[] for _ in uv_layers]
    settings = []
    edges = {}
    inside_pts = []
    inside_w = []
    inside_faces = []
    inside_slots = []

    def face(corners, poly):
        if len(corners) < 3:
            return
        for k in range(1, len(corners) - 1):
            tri = (corners[0], corners[k], corners[k + 1])
            faces.append(tuple(item[0] for item in tri))
            corner_normals.extend(item[1] for item in tri)
            for layer in range(len(uv_layers)):
                corner_uv[layer].extend(item[2][layer] for item in tri)
            settings.append((poly.use_smooth, poly.material_index))

    def split(a, b, lower):
        ai, bi = a[0], b[0]
        pa, pb = points[ai], points[bi]
        d1, d2 = cut_plane(pa), cut_plane(pb)
        t = d1 / (d1 - d2)
        key = (min(ai, bi), max(ai, bi), lower)
        if key not in edges:
            point = pa.lerp(pb, t)
            wa, wb = source_weights[ai], source_weights[bi]
            w = {
                g: wa.get(g, 0.0) * (1 - t) + wb.get(g, 0.0) * t
                for g in set(wa) | set(wb)
            }
            index = len(points)
            points.append(point)
            weights.append(lower_weights(w, point) if lower else w)
            edges[key] = index
        return (
            edges[key],
            a[1].lerp(b[1], t).normalized(),
            [aa.lerp(bb, t) for aa, bb in zip(a[2], b[2])],
        )

    def clipped(corners, lower):
        out = []
        for a, b in zip(corners, corners[1:] + corners[:1]):
            a_in = (cut_plane(points[a[0]]) < 0) == lower
            b_in = (cut_plane(points[b[0]]) < 0) == lower
            if a_in:
                out.append(a)
            if a_in != b_in:
                out.append(split(a, b, lower))
        return out

    def quad(indexes, slot, desired):
        n = (inside_pts[indexes[1]] - inside_pts[indexes[0]]).cross(
            inside_pts[indexes[2]] - inside_pts[indexes[0]]
        )
        ids = indexes if n.dot(desired) > 0 else tuple(reversed(indexes))
        inside_faces.append(ids)
        inside_slots.append(slot)

    def cavity(segment):
        # A recessed velvet throat plus an inner lower lip. The geometry has
        # real depth even in the bind pose; no coplanar painted-on black oval.
        ids = []
        for upper, lower in segment:
            p = points[upper]
            wup, wlo = weights[upper], weights[lower]
            fall = gape_falloff(p)
            inward = Vector(
                (
                    (0.029 - p.x) * 0.48,
                    0.025 * fall + 0.003,
                    0.17 * (0.025 * fall + 0.003),
                )
            )
            row = []
            for delta, blend in [
                (Vector((0, 0, 0)), 0),
                (inward + Vector((0, 0, 0.0037)) * fall, 0.06),
                (inward - Vector((0, 0, 0.0048)) * fall, 0.87),
                (inward * 0.36, 0.97),
                (Vector((0, 0, 0)), 1),
            ]:
                row.append(len(inside_pts))
                inside_pts.append(p + delta)
                inside_w.append(
                    {
                        g: wup.get(g, 0) * (1 - blend) + wlo.get(g, 0) * blend
                        for g in set(wup) | set(wlo)
                    }
                )
            ids.append(row)
        a, b = ids
        center = (points[segment[0][0]] + points[segment[1][0]]) * 0.5
        for k, (slot, direction) in enumerate(
            [
                (0, Vector((0, 0, -1))),
                (0, Vector((center.x - 0.029, -0.12, 0))),
                (1, Vector((0, 0, 1))),
                (0, Vector((0, 0, 1))),
            ]
        ):
            quad((a[k], b[k], b[k + 1], a[k + 1]), slot, direction)

    split_count = 0
    for poly in old.polygons:
        corners = []
        for vid, li in zip(poly.vertices, poly.loop_indices):
            corners.append(
                (
                    vid,
                    old.corner_normals[li].vector.copy(),
                    [uv.data[li].uv.copy() for uv in uv_layers],
                )
            )
        signs = [cut_plane(points[q[0]]) for q in corners]
        if not (
            all(welded[q[0]] in core for q in corners)
            and min(points[q[0]].y for q in corners) < -0.31
            and min(signs) < 0 < max(signs)
        ):
            face(corners, poly)
            continue
        split_count += 1
        face(clipped(corners, False), poly)
        face(clipped(corners, True), poly)
        segment = []
        for a, b in zip(corners, corners[1:] + corners[:1]):
            if cut_plane(points[a[0]]) * cut_plane(points[b[0]]) < 0:
                segment.append((split(a, b, False)[0], split(a, b, True)[0]))
        if len(segment) == 2 and any(gape_falloff(points[i]) > 0 for i, _ in segment):
            cavity(segment)
    mesh = bpy.data.meshes.new("Mole_Skin • articulated lip seam")
    mesh.from_pydata(points, [], faces)
    mesh.update()
    for mat in old.materials:
        mesh.materials.append(mat)
    for poly, (smooth_shading, slot) in zip(mesh.polygons, settings):
        poly.use_smooth = smooth_shading
        poly.material_index = slot
    for i, uv in enumerate(uv_layers):
        new = mesh.uv_layers.new(name=uv.name)
        for li, coord in enumerate(corner_uv[i]):
            new.data[li].uv = coord
    mesh.normals_split_custom_set(corner_normals)
    for skin in users:
        skin.data = mesh

    def bind(ob, verts):
        for name in layout + ["Jaw"]:
            if ob.vertex_groups.get(name) is None:
                ob.vertex_groups.new(name=name)
        for i, mapping in enumerate(verts):
            for name, w in mapping.items():
                if w > 1e-8:
                    ob.vertex_groups[name].add([i], w, "REPLACE")

    bind(original, weights)
    for skin in users:
        for name in layout + ["Jaw"]:
            if skin.vertex_groups.get(name) is None:
                skin.vertex_groups.new(name=name)
    inside = bpy.data.meshes.new("Mouth • recessed palate and lower lip")
    inside.from_pydata(inside_pts, [], inside_faces)
    inside.update()
    inside.materials.append(
        material("Mouth • warm inner shadow", (0.079, 0.020, 0.022))
    )
    inside.materials.append(material("Mouth • rose inner lip", (0.32, 0.095, 0.092)))
    for poly, slot in zip(inside.polygons, inside_slots):
        poly.material_index = slot
        poly.use_smooth = False
    made = []
    for skin in sorted(users, key=lambda q: q != original):
        ob = bpy.data.objects.new(
            "Mouth_Interior"
            + ("" if skin == original else skin.name.removeprefix("Mole_Skin")),
            inside,
        )
        skin.users_collection[0].objects.link(ob)
        ob.parent = skin.parent
        for name in layout + ["Jaw"]:
            if ob.vertex_groups.get(name) is None:
                ob.vertex_groups.new(name=name)
        if not made:
            bind(ob, inside_w)
        mod = ob.modifiers.new("Mouth • follows head and jaw", "ARMATURE")
        mod.object = skin.parent
        made.append(ob)
    print(
        "MOUTH_SURFACE",
        len(old.vertices),
        "original vertices retained;",
        split_count,
        "cut triangles;",
        len(inside.polygons),
        "interior quads.",
    )


def add_bones():
    seen = set()
    for sc in bpy.data.scenes:
        rig = next(q for q in sc.objects if q.type == "ARMATURE")
        if rig.data in seen:
            continue
        seen.add(rig.data)
        bpy.context.window.scene = sc
        bpy.context.view_layer.objects.active = rig
        rig.select_set(True)
        bpy.ops.object.mode_set(mode="EDIT")
        jaw = rig.data.edit_bones.new("Jaw")
        jaw.head = HINGE
        jaw.tail = Vector(HINGE) + Vector((0, 0.045, 0))
        jaw.parent = rig.data.edit_bones["Head"]
        bpy.ops.object.mode_set(mode="OBJECT")
        pb = rig.pose.bones["Jaw"]
        pb.rotation_mode = "XYZ"
        pb.custom_shape = rig.pose.bones["Head"].custom_shape
        pb.use_custom_shape_bone_size = False
        pb.custom_shape_scale_xyz = (0.030,) * 3


def talk_scene(main):
    sc = main.copy()
    sc.name = "11 • Talk"
    sc.use_fake_user = True
    for child in list(sc.collection.children):
        sc.collection.children.unlink(child)
    for ob in list(sc.collection.objects):
        sc.collection.objects.unlink(ob)
    live = [ob for ob in main.objects if not ob.name.startswith("CHEM_")]
    mapping = {}
    for ob in live:
        cp = ob.copy()
        cp.name = ob.name + " • Talk"
        if ob.type in ("ARMATURE", "CAMERA", "LIGHT"):
            cp.data = ob.data.copy()
        cp.animation_data_clear()
        sc.collection.objects.link(cp)
        mapping[ob] = cp
    for ob, cp in mapping.items():
        if ob.parent in mapping:
            cp.parent = mapping[ob.parent]
            cp.matrix_parent_inverse = ob.matrix_parent_inverse.copy()
        for mod in cp.modifiers:
            if mod.type == "ARMATURE" and mod.object in mapping:
                mod.object = mapping[mod.object]
        if cp.type == "ARMATURE":
            for pb in cp.pose.bones:
                if pb.custom_shape in mapping:
                    pb.custom_shape = mapping[pb.custom_shape]
    sc.camera = mapping[main.camera]
    sc.frame_start = 1
    sc.frame_end = 96
    sc.frame_preview_start = 1
    sc.frame_preview_end = 97
    sc.use_preview_range = False
    for marker in list(sc.timeline_markers):
        sc.timeline_markers.remove(marker)
    sc.timeline_markers.new("Talk", frame=1)
    sc["clip_name"] = "Talk"
    sc["clip_manifest"] = json.dumps([TALK])
    sc["source_reel_scene"] = main.name
    sc["Animation Guide"] = (
        "Editable Talk action. Jaw drives the actual lower lip. Three phrases with closed-mouth rests; loops at 24 fps."
    )
    bpy.context.window.scene = sc
    sc.frame_set(1)
    rig = mapping[bpy.data.objects["Mole_Rig"]]
    act = bpy.data.actions.new("Talk")
    act.use_fake_user = True
    act.use_frame_range = True
    act.frame_start = 1
    act.frame_end = 97
    rig.animation_data_create()
    rig.animation_data.action = act
    for pb in rig.pose.bones:
        pb.matrix_basis = Matrix.Identity(4)
        pb.rotation_mode = "XYZ"
        for prop in ("location", "rotation_euler", "scale"):
            for frame in [1, 97]:
                pb.keyframe_insert(prop, frame=frame, group=pb.name)

    def rot(name, keys):
        pb = rig.pose.bones[name]
        for frame, angles in keys:
            pb.rotation_euler = tuple(math.radians(t) for t in angles)
            pb.keyframe_insert("rotation_euler", frame=frame, group=name)

    # Vowel shapes alternate with the little closures between syllables. The
    # two longer pauses give the loop a phrase rhythm rather than jaw chatter.
    vowels = [
        (1, 0),
        (4, 1.5),
        (8, 17),
        (11, 4),
        (15, 11),
        (18, 1),
        (22, 14),
        (26, 0),
        (29, 0),
        (32, 6),
        (35, 14),
        (38, 4),
        (41, 0),
        (45, 20),
        (49, 5),
        (53, 12),
        (57, 2),
        (60, 0),
        (63, 0),
        (66, 11),
        (69, 3),
        (72, 17),
        (76, 1),
        (80, 10),
        (83, 3),
        (87, 13),
        (91, 0),
        (97, 0),
    ]
    rot("Jaw", [(f, (a, 0, 0)) for f, a in vowels])
    rot(
        "Head",
        [
            (1, (0, 0, 0)),
            (7, (-3, -1, 2)),
            (18, (1, -1, 4)),
            (26, (2, 0, 2)),
            (31, (-1, 0, 0)),
            (43, (-3, 2, -4)),
            (51, (1, 2, -5)),
            (60, (1, 1, -2)),
            (71, (-3, -1, 1)),
            (85, (1, -1, 3)),
            (92, (0.5, 0, 0.5)),
            (97, (0, 0, 0)),
        ],
    )
    rot(
        "Body",
        [
            (1, (0, 0, 0)),
            (8, (-0.7, 0, 0.5)),
            (27, (0.5, 0, 0)),
            (44, (-0.8, 0.6, -1)),
            (60, (0.5, 0.3, -0.3)),
            (73, (-0.7, -0.4, 0.5)),
            (97, (0, 0, 0)),
        ],
    )
    rot(
        "Arm.L",
        [
            (1, (0, 0, 0)),
            (27, (1, 0, 0)),
            (35, (-3, 1, 0)),
            (44, (-14, 3, 4)),
            (51, (-10, 2, 3)),
            (62, (0, 0, 0)),
            (97, (0, 0, 0)),
        ],
    )
    rot(
        "Paw.L",
        [
            (1, (0, 0, 0)),
            (34, (0, 0, 0)),
            (44, (5, 0, 3)),
            (52, (3, 0, 1)),
            (61, (0, 0, 0)),
            (97, (0, 0, 0)),
        ],
    )
    for name in ("Eye.L", "Eye.R"):
        pb = rig.pose.bones[name]
        for frame, value in [(23, 1), (26, 0.1), (29, 1)]:
            pb.scale = (1, 1, value)
            pb.keyframe_insert("scale", frame=frame, group=name)
    for layer in act.layers:
        for strip in layer.strips:
            for bag in strip.channelbags:
                for curve in bag.fcurves:
                    for point in curve.keyframe_points:
                        point.interpolation = "BEZIER"
                        point.handle_left_type = point.handle_right_type = (
                            "AUTO_CLAMPED"
                        )
    act.asset_mark()
    act.asset_data.description = TALK["description"]
    act.asset_data.tags.new("Dialogue")
    rig["Preview Clip"] = "Talk"
    sc.frame_set(1)
    return act, sc


def author(src, dest):
    if hashlib.sha256(src.read_bytes()).hexdigest() != BASE_SHA:
        raise ValueError(
            "Expected repaired, pre-Talk source (the Talk edit is one-time)."
        )
    bpy.ops.wm.open_mainfile(filepath=str(src))
    main = bpy.data.scenes["00 • Performance Reel"]
    bpy.context.window.scene = main
    main.frame_set(1)
    add_bones()
    bpy.context.window.scene = main
    form_mouth()
    act, sc = talk_scene(main)
    rig = bpy.data.objects["Mole_Rig"]
    track = rig.animation_data.nla_tracks[0]
    st = track.strips.new("Talk", START, act)
    st.action_slot = act.slots[0]
    st.blend_type = "REPLACE"
    st.extrapolation = "NOTHING"
    main.frame_end = END
    main.frame_preview_end = END
    main.timeline_markers.new("Talk", frame=START)
    entries = json.loads(main["clip_manifest"])
    entries.append(TALK)
    main["clip_manifest"] = json.dumps(entries)
    previews = json.loads(main.get("preview_scenes", "[]"))
    previews.append(dict(scene=sc.name, clip="Talk", frame_start=1, frame_end=96))
    main["preview_scenes"] = json.dumps(previews)
    bpy.context.window.scene = main
    main.frame_set(1)
    bpy.context.view_layer.update()
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(
        filepath=str(dest), relative_remap=False, check_existing=False
    )


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("--source", type=Path, required=True)
    p.add_argument("--output", type=Path, required=True)
    args = p.parse_args(sys.argv[sys.argv.index("--") + 1 :])
    author(args.source.resolve(), args.output.resolve())
