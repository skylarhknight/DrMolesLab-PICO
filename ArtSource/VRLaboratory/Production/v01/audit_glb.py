#!/usr/bin/env python3
"""Read-only glTF 2.0 geometry audit; no Blender, Unity or external dependencies.

python3 audit_glb.py [models/raw/IMAGE-ID.glb ...] [--image-id ID] [--output report.json]
With no paths, audits models/raw/*.glb and *.gltf. Counts submitted triangles,
including degenerate triangles, from decoded index/position accessors. Bounds
are base POSITION data with scene-node transforms, not animated/skinned bounds.
Specification: https://registry.khronos.org/glTF/specs/2.0/glTF-2.0.html
"""

from __future__ import annotations

import argparse
import base64
import hashlib
import json
import math
from pathlib import Path
import struct
import sys
from urllib.parse import unquote, unquote_to_bytes, urlsplit

ROOT = Path(__file__).resolve().parent
COMPONENTS = {5120: ("b", 1), 5121: ("B", 1), 5122: ("h", 2),
              5123: ("H", 2), 5125: ("I", 4), 5126: ("f", 4)}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}
MODES = {0: "POINTS", 1: "LINES", 2: "LINE_LOOP", 3: "LINE_STRIP",
         4: "TRIANGLES", 5: "TRIANGLE_STRIP", 6: "TRIANGLE_FAN"}
IDENTITY = [1., 0., 0., 0., 0., 1., 0., 0., 0., 0., 1., 0., 0., 0., 0., 1.]


class Unsupported(ValueError):
    """The audit cannot establish an actual count/bound for this encoding."""


def indexed(items, index, label):
    if not isinstance(index, int) or index < 0 or index >= len(items):
        raise ValueError(f"invalid {label} index: {index}")
    return items[index]


def finite(values):
    if not all(isinstance(v, (float, int)) and math.isfinite(v) for v in values):
        raise ValueError("non-finite or nonnumeric transform/position")
    return values


def multiply(a, b):
    """Column-major matrix multiplication."""
    return [sum(a[k * 4 + row] * b[col * 4 + k] for k in range(4))
            for col in range(4) for row in range(4)]


def transform(matrix, point):
    return tuple(sum(matrix[col * 4 + row] * point[col] for col in range(3)) + matrix[12 + row]
                 for row in range(3))


def node_matrix(node):
    if "matrix" in node:
        matrix = node["matrix"]
        if len(matrix) != 16 or any(key in node for key in ("translation", "rotation", "scale")):
            raise ValueError("invalid node matrix/TRS combination")
        finite(matrix)
        if any(abs(matrix[i] - expected) > 1e-6 for i, expected in ((3, 0), (7, 0), (11, 0), (15, 1))):
            raise ValueError("node matrix is not affine")
        return matrix
    t, q, s = node.get("translation", [0, 0, 0]), node.get("rotation", [0, 0, 0, 1]), node.get("scale", [1, 1, 1])
    if (len(t), len(q), len(s)) != (3, 4, 3):
        raise ValueError("invalid node TRS lengths")
    finite(t + q + s)
    if abs(sum(v * v for v in q) - 1) > 1e-3:
        raise ValueError("node quaternion is not unit length")
    x, y, z, w = q
    r = [1 - 2*y*y - 2*z*z, 2*x*y + 2*z*w, 2*x*z - 2*y*w, 0,
         2*x*y - 2*z*w, 1 - 2*x*x - 2*z*z, 2*y*z + 2*x*w, 0,
         2*x*z + 2*y*w, 2*y*z - 2*x*w, 1 - 2*x*x - 2*y*y, 0,
         t[0], t[1], t[2], 1]
    for col in range(3):
        for row in range(3):
            r[col * 4 + row] *= s[col]
    return r


def bounds(points):
    low, high, count = [math.inf] * 3, [-math.inf] * 3, 0
    for point in points:
        finite(point)
        count += 1
        for axis in range(3):
            low[axis] = min(low[axis], point[axis])
            high[axis] = max(high[axis], point[axis])
    return None if not count else {"min": low, "max": high, "dimensions": [high[i] - low[i] for i in range(3)]}


class Document:
    def __init__(self, path):
        self.path, self.raw = Path(path).resolve(), Path(path).read_bytes()
        binary = None
        if self.raw[:4] == b"glTF":
            if len(self.raw) < 20:
                raise ValueError("truncated GLB header")
            _, version, length = struct.unpack_from("<III", self.raw)
            if version != 2 or length != len(self.raw):
                raise ValueError("GLB version/declared length mismatch")
            chunks, offset = [], 12
            while offset < length:
                if offset + 8 > length:
                    raise ValueError("truncated GLB chunk header")
                size, kind = struct.unpack_from("<II", self.raw, offset)
                offset += 8
                if size % 4 or offset + size > length:
                    raise ValueError("invalid GLB chunk length/alignment")
                chunks.append((kind, self.raw[offset:offset + size]))
                offset += size
            if not chunks or chunks[0][0] != 0x4e4f534a:
                raise ValueError("GLB first chunk is not JSON")
            self.data = json.loads(chunks[0][1])
            bins = [payload for kind, payload in chunks if kind == 0x004e4942]
            if len(bins) > 1:
                raise ValueError("multiple GLB BIN chunks")
            binary = bins[0] if bins else None
        else:
            self.data = json.loads(self.raw.decode("utf-8-sig"))
        if self.data.get("asset", {}).get("version") != "2.0":
            raise Unsupported("only glTF 2.0 is supported")
        self.buffers, self.cache = [], {}
        for index, buffer in enumerate(self.data.get("buffers", [])):
            content = self.uri(buffer["uri"]) if "uri" in buffer else binary if index == 0 else None
            if content is None or len(content) < buffer["byteLength"]:
                raise ValueError(f"buffer {index} missing/truncated")
            self.buffers.append(content[:buffer["byteLength"]])

    def uri(self, value):
        if value.startswith("data:"):
            header, encoded = value.split(",", 1)
            return base64.b64decode(encoded, validate=True) if ";base64" in header else unquote_to_bytes(encoded)
        parsed = urlsplit(value)
        if parsed.scheme or parsed.netloc or parsed.query or parsed.fragment:
            raise Unsupported("remote/nonlocal resource URI is not fetched")
        return (self.path.parent / unquote(parsed.path)).read_bytes()

    def view(self, index):
        view = indexed(self.data.get("bufferViews", []), index, "bufferView")
        if "EXT_meshopt_compression" in view.get("extensions", {}):
            raise Unsupported("EXT_meshopt_compression requires a decoder")
        data = indexed(self.buffers, view["buffer"], "buffer")
        start, length = view.get("byteOffset", 0), view["byteLength"]
        if start < 0 or length < 0 or start + length > len(data):
            raise ValueError("bufferView outside buffer bounds")
        return memoryview(data)[start:start + length], view

    def read_values(self, view_id, offset, component, width, count, stride=None):
        data, view = self.view(view_id)
        fmt, size = COMPONENTS[component]
        element = width * size
        stride = stride if stride is not None else view.get("byteStride", element)
        if offset < 0 or count < 0 or stride < element or offset + max(0, count - 1) * stride + (element if count else 0) > len(data):
            raise ValueError("accessor exceeds bufferView bounds or has invalid stride")
        parser = struct.Struct("<" + fmt * width)
        return [parser.unpack_from(data, offset + i * stride) for i in range(count)]

    def accessor(self, index):
        if index in self.cache:
            return self.cache[index]
        accessor = indexed(self.data.get("accessors", []), index, "accessor")
        kind, component, count = accessor["type"], accessor["componentType"], accessor["count"]
        if kind not in WIDTHS or component not in COMPONENTS:
            raise Unsupported(f"cannot decode accessor {kind}/{component}")
        width = WIDTHS[kind]
        values = (self.read_values(accessor["bufferView"], accessor.get("byteOffset", 0), component, width, count)
                  if "bufferView" in accessor else [(0,) * width for _ in range(count)])
        if "sparse" in accessor:
            sparse = accessor["sparse"]
            indices, replacements = sparse["indices"], sparse["values"]
            if indices["componentType"] not in (5121, 5123, 5125) or not 0 < sparse["count"] <= count:
                raise ValueError("invalid sparse accessor")
            changes = self.read_values(indices["bufferView"], indices.get("byteOffset", 0), indices["componentType"], 1, sparse["count"], COMPONENTS[indices["componentType"]][1])
            replacement_values = self.read_values(replacements["bufferView"], replacements.get("byteOffset", 0), component, width, sparse["count"], width * COMPONENTS[component][1])
            previous = -1
            for (target,), value in zip(changes, replacement_values):
                if target <= previous or target >= count:
                    raise ValueError("sparse indices not increasing/in range")
                values[target], previous = value, target
        if accessor.get("normalized"):
            denominators = {5120: 127, 5121: 255, 5122: 32767, 5123: 65535, 5125: 4294967295}
            if component not in denominators:
                raise ValueError("FLOAT accessor cannot be normalized")
            values = [tuple(max(v / denominators[component], -1) for v in row) for row in values]
        self.cache[index] = values
        return values


def triangle_indices(indices, mode):
    if mode == 4:
        if len(indices) % 3:
            raise ValueError("TRIANGLES index/vertex count is not divisible by three")
        return [tuple(indices[i:i + 3]) for i in range(0, len(indices), 3)]
    if mode == 5:
        return [tuple(indices[i:i + 3]) for i in range(max(0, len(indices) - 2))]
    if mode == 6:
        return [(indices[0], indices[i], indices[i + 1]) for i in range(1, len(indices) - 1)]
    if mode not in MODES:
        raise ValueError(f"invalid primitive mode {mode}")
    return []


def image_dimensions(data):
    if data[:8] == b"\x89PNG\r\n\x1a\n" and len(data) >= 24:
        width, height = struct.unpack_from(">II", data, 16)
        return {"format": "PNG", "width": width, "height": height}
    if data[:2] == b"\xff\xd8":
        offset = 2
        while offset + 4 <= len(data):
            if data[offset] != 255:
                break
            while offset < len(data) and data[offset] == 255:
                offset += 1
            if offset >= len(data):
                break
            marker, offset = data[offset], offset + 1
            if marker in (0xd9, 0xda):
                break
            if marker in (0x01, *range(0xd0, 0xd9)):
                continue
            length = struct.unpack_from(">H", data, offset)[0]
            if length < 2 or offset + length > len(data):
                break
            if marker in (0xc0, 0xc1, 0xc2, 0xc3, 0xc5, 0xc6, 0xc7, 0xc9, 0xca, 0xcb, 0xcd, 0xce, 0xcf) and length >= 7:
                height, width = struct.unpack_from(">HH", data, offset + 3)
                return {"format": "JPEG", "width": width, "height": height}
            offset += length
    return {"format": "UNKNOWN", "width": None, "height": None}


def image_memory_estimate(image):
    width, height = image.get("width"), image.get("height")
    if not width or not height:
        return {"rgba8_base_bytes_estimate": None, "rgba8_full_mip_bytes_estimate": None}
    base, total = width * height * 4, 0
    while True:
        total += width * height * 4
        if width == height == 1:
            break
        width, height = max(1, width // 2), max(1, height // 2)
    return {"rgba8_base_bytes_estimate": base, "rgba8_full_mip_bytes_estimate": total}


def audit(path):
    doc = Document(path)
    data = doc.data
    meshes, primitive_reports, positions_by_mesh = data.get("meshes", []), [], []
    mesh_triangles, mesh_slots, warnings = [], [], []
    for mesh_id, mesh in enumerate(meshes):
        mesh_points, count, slots = [], 0, 0
        for primitive_id, primitive in enumerate(mesh.get("primitives", [])):
            if "KHR_draco_mesh_compression" in primitive.get("extensions", {}):
                raise Unsupported("KHR_draco_mesh_compression requires a decoder; accessor counts alone are not verified geometry")
            position_id = primitive.get("attributes", {}).get("POSITION")
            position_accessor = indexed(data.get("accessors", []), position_id, "POSITION accessor")
            if position_accessor["type"] != "VEC3":
                raise ValueError("POSITION accessor must be VEC3")
            positions = doc.accessor(position_id)
            if "indices" in primitive:
                accessor = indexed(data.get("accessors", []), primitive["indices"], "indices accessor")
                if accessor["type"] != "SCALAR" or accessor["componentType"] not in (5121, 5123, 5125) or accessor.get("normalized"):
                    raise ValueError("invalid index accessor encoding")
                indices = [row[0] for row in doc.accessor(primitive["indices"])]
            else:
                indices = list(range(len(positions)))
            if any(i < 0 or i >= len(positions) for i in indices):
                raise ValueError("primitive index references missing position")
            mode = primitive.get("mode", 4)
            triangles = triangle_indices(indices, mode)
            rendered = [positions[i] for i in sorted(set(indices))]
            mesh_points.extend(rendered)
            count += len(triangles)
            slots += 1
            if "material" in primitive:
                indexed(data.get("materials", []), primitive["material"], "material")
            primitive_reports.append({
                "mesh": mesh_id, "primitive": primitive_id, "mode": MODES[mode],
                "position_accessor": position_id, "positions": len(positions), "index_count": len(indices) if "indices" in primitive else None,
                "triangles_submitted": len(triangles), "repeated_index_degenerate_triangles": sum(len(set(t)) < 3 for t in triangles),
                "material": primitive.get("material"), "position_bounds": bounds(positions),
                "referenced_position_bounds": bounds(rendered),
                "declared_position_bounds": {"min": position_accessor.get("min"), "max": position_accessor.get("max")},
                "morph_target_count": len(primitive.get("targets", [])),
                "has_joint_weights": "JOINTS_0" in primitive.get("attributes", {}) and "WEIGHTS_0" in primitive.get("attributes", {}),
            })
        positions_by_mesh.append(mesh_points)
        mesh_triangles.append(count)
        mesh_slots.append(slots)
    nodes, scenes = data.get("nodes", []), data.get("scenes", [])
    scene_index = data.get("scene", 0) if scenes else None
    roots = indexed(scenes, scene_index, "scene").get("nodes", []) if scenes else [i for i in range(len(nodes)) if i not in {j for n in nodes for j in n.get("children", [])}]
    if scenes and "scene" not in data:
        warnings.append("No default scene declared; scene 0 was selected for scene-instance counts and bounds.")
    scene_points, scene_counts, visited = [], {"mesh_instances": 0, "triangles_submitted": 0, "primitive_material_slots": 0}, set()
    def visit(node_id, parent):
        if node_id in visited:
            raise ValueError("scene node repeated or cyclic")
        visited.add(node_id)
        node = indexed(nodes, node_id, "node")
        if "EXT_mesh_gpu_instancing" in node.get("extensions", {}):
            raise Unsupported("EXT_mesh_gpu_instancing not evaluated")
        matrix = multiply(parent, node_matrix(node))
        if "mesh" in node:
            mesh_id = node["mesh"]
            points = indexed(positions_by_mesh, mesh_id, "mesh")
            scene_points.extend(transform(matrix, point) for point in points)
            scene_counts["mesh_instances"] += 1
            scene_counts["triangles_submitted"] += mesh_triangles[mesh_id]
            scene_counts["primitive_material_slots"] += mesh_slots[mesh_id]
        for child in node.get("children", []):
            visit(child, matrix)
    for root in roots:
        visit(root, IDENTITY)
    image_reports = []
    for image_id, image in enumerate(data.get("images", [])):
        payload = doc.uri(image["uri"]) if "uri" in image else bytes(doc.view(image["bufferView"])[0])
        metadata = image_dimensions(payload)
        image_reports.append({"image": image_id, "name": image.get("name"), "declared_mime_type": image.get("mimeType"),
                              "encoded_bytes": len(payload), "sha256": hashlib.sha256(payload).hexdigest(), **metadata, **image_memory_estimate(metadata)})
    used_materials = sorted({p["material"] for p in primitive_reports if p["material"] is not None})
    skins = data.get("skins", [])
    for skin in skins:
        for joint in skin.get("joints", []):
            indexed(nodes, joint, "joint node")
    if skins or any(p["morph_target_count"] for p in primitive_reports) or data.get("animations"):
        warnings.append("Bounds are base geometry with node transforms only; skinning, morph weights and animation are not evaluated.")
    if not scene_counts["mesh_instances"]:
        warnings.append("No mesh instances in the selected scene; unique-mesh counts remain available.")
    return {
        "file": str(doc.path), "file_bytes": len(doc.raw), "sha256": hashlib.sha256(doc.raw).hexdigest(),
        "audit_status": "MEASURED", "generator": data.get("asset", {}).get("generator"),
        "extensions_used": data.get("extensionsUsed", []), "extensions_required": data.get("extensionsRequired", []),
        "mesh_count": len(meshes), "node_count": len(nodes), "primitive_count": len(primitive_reports),
        "unique_mesh_triangles": sum(mesh_triangles), "mesh_triangle_counts": mesh_triangles,
        "scene": {"index": scene_index, "visited_nodes": len(visited), **scene_counts},
        "base_geometry_scene_bounds_m": bounds(scene_points),
        "bounds_note": "glTF meter units; generated authoring scale is not validated. Base POSITION data transformed by scene nodes, not animated/skinned/morphed bounds.",
        "materials_defined": len(data.get("materials", [])), "used_material_ids": used_materials,
        "used_material_count": len(used_materials), "uses_default_material": any(p["material"] is None for p in primitive_reports),
        "primitive_material_slots": len(primitive_reports), "texture_count": len(data.get("textures", [])),
        "image_count": len(image_reports), "image_encoded_bytes": sum(i["encoded_bytes"] for i in image_reports),
        "all_images_rgba8_base_bytes_estimate": sum(i["rgba8_base_bytes_estimate"] or 0 for i in image_reports),
        "all_images_rgba8_full_mip_bytes_estimate": sum(i["rgba8_full_mip_bytes_estimate"] or 0 for i in image_reports),
        "image_memory_estimate_complete": all(i["width"] and i["height"] for i in image_reports),
        "image_memory_note": "Estimates assume decoded RGBA8, count all defined images, and exclude unknown image dimensions. Actual Unity GPU format, compression, mip residency and runtime memory have not been measured.",
        "images": image_reports, "skin_count": len(skins), "skin_joint_counts": [len(s.get("joints", [])) for s in skins],
        "unique_joint_node_count": len({j for s in skins for j in s.get("joints", [])}),
        "skinned_node_count": sum("skin" in n for n in nodes), "animation_count": len(data.get("animations", [])),
        "rig_note": "Skin/joint metadata is presence evidence only; rig usability is not evaluated.",
        "primitives": primitive_reports, "warnings": warnings,
        "not_evaluated": ["watertightness", "manifoldness", "geometric zero-area triangles", "UV quality", "rig usability", "visual quality", "headset performance"],
    }


def budget_records(path):
    if not path.is_file():
        return {}
    value = json.loads(path.read_text())
    if isinstance(value, list):
        return {row["image_id"]: row for row in value}
    rows = value.get("images", value.get("assets", value.get("budgets", value)))
    return {row["image_id"]: row for row in rows} if isinstance(rows, list) else rows


def compare_budget(report, budget):
    if not budget:
        return {"status": "NOT_RUN", "reason": "No matching per-image budget record."}
    target, cap = budget.get("target_polycount"), budget.get("cap")
    if not isinstance(target, int) or not isinstance(cap, int) or target <= 0 or cap < target:
        return {"status": "NOT_RUN", "record": budget, "reason": "Missing or invalid triangle target/cap."}
    measured = max(report["unique_mesh_triangles"], report["scene"]["triangles_submitted"])
    multiplicity = budget.get("instances_per_source", 1)
    return {"status": "PASSED" if measured <= cap else "FAILED", "record": budget,
            "measurement": "Maximum of unique-mesh triangles and selected-scene submitted triangles; includes degenerate triangles.",
            "actual_triangles": measured, "target": target, "cap": cap,
            "target_status": "WITHIN" if measured <= target else "EXCEEDED",
            "target_difference": measured - target, "cap_difference": measured - cap,
            "instances_per_source": multiplicity, "source_contribution_triangles": measured * multiplicity}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths", nargs="*", type=Path)
    parser.add_argument("--image-id", help="Explicit image ID for a single input file.")
    parser.add_argument("--budgets", type=Path, default=ROOT / "budgets.json")
    parser.add_argument("--output", type=Path, default=ROOT / "audits/glb-audit.json")
    args = parser.parse_args()
    paths = args.paths or sorted([*(ROOT / "models/raw").glob("*.glb"), *(ROOT / "models/raw").glob("*.gltf")])
    if not paths or (args.image_id and len(paths) != 1):
        parser.error("No raw GLBs/glTFs found, or --image-id was used with multiple files.")
    budgets = budget_records(args.budgets)
    reports = []
    for path in paths:
        image_id = args.image_id or next((key for key in sorted(budgets, key=len, reverse=True) if path.stem == key or path.stem.startswith(key + "-")), path.stem)
        try:
            report = audit(path)
            report["image_id"] = image_id
            report["budget"] = compare_budget(report, budgets.get(image_id))
        except (OSError, ValueError, KeyError, IndexError, struct.error) as error:
            report = {"file": str(path.resolve()), "image_id": image_id, "audit_status": "UNRESOLVED" if isinstance(error, Unsupported) else "FAILED", "error": str(error)}
            try:
                raw = path.read_bytes()
                report.update(file_bytes=len(raw), sha256=hashlib.sha256(raw).hexdigest())
            except OSError:
                pass
        reports.append(report)
        print(image_id, report["audit_status"], f"triangles={report.get('unique_mesh_triangles', 'unknown')}", f"budget={report.get('budget', {}).get('status', 'NOT_RUN')}")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps({"schema_version": 1, "audit_tool": "audit_glb.py", "budgets_file": str(args.budgets.resolve()), "assets": reports}, indent=2) + "\n")
    print("Report:", args.output.resolve())
    return 2 if any(r["audit_status"] != "MEASURED" or r.get("budget", {}).get("status") == "NOT_RUN" for r in reports) else 1 if any(r["budget"]["status"] == "FAILED" for r in reports) else 0


if __name__ == "__main__":
    sys.exit(main())
