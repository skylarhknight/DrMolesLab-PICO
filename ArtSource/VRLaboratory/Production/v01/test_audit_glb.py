"""Focused binary geometry/transform regression checks; synthetic temporary fixtures only."""

import base64
import copy
import json
import math
from pathlib import Path
import struct
import tempfile
import unittest

from audit_glb import Unsupported, audit, compare_budget, image_dimensions, image_memory_estimate


def fixture(mode=4, indices=(0, 1, 2, 2, 1, 3)):
    positions = [(0, 0, 0), (2, 0, 0), (0, 1, 0), (2, 1, 0), (999, 999, 999)]
    # Initial accessor offset and interleaved trailing attribute exercise both strides.
    binary = b"HEAD" + b"".join(struct.pack("<ffff", *p, 9) for p in positions)
    offset = len(binary)
    binary += struct.pack("<" + "H" * len(indices), *indices)
    data = {
        "asset": {"version": "2.0"}, "buffers": [{"byteLength": len(binary)}],
        "bufferViews": [{"buffer": 0, "byteOffset": 0, "byteLength": offset, "byteStride": 16},
                        {"buffer": 0, "byteOffset": offset, "byteLength": len(indices) * 2}],
        "accessors": [{"bufferView": 0, "byteOffset": 4, "componentType": 5126, "type": "VEC3", "count": 5,
                       "min": [0, 0, 0], "max": [999, 999, 999]},
                      {"bufferView": 1, "componentType": 5123, "type": "SCALAR", "count": len(indices)}],
        "meshes": [{"primitives": [{"attributes": {"POSITION": 0}, "indices": 1, "mode": mode, "material": 0}]}],
        "materials": [{}], "nodes": [{"mesh": 0}], "scenes": [{"nodes": [0]}], "scene": 0,
    }
    return data, binary


def write_glb(path, data, binary):
    encoded = json.dumps(data).encode()
    encoded += b" " * (-len(encoded) % 4)
    binary += b"\0" * (-len(binary) % 4)
    payload = struct.pack("<II", len(encoded), 0x4e4f534a) + encoded + struct.pack("<II", len(binary), 0x004e4942) + binary
    path.write_bytes(struct.pack("<III", 0x46546c67, 2, len(payload) + 12) + payload)


class AuditTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.path = Path(self.temp.name) / "fixture.glb"

    def tearDown(self):
        self.temp.cleanup()

    def test_indexed_strided_instances_transforms_and_unused_vertices(self):
        data, binary = fixture()
        data["nodes"] = [
            {"translation": [10, 0, 0], "children": [1, 2]},
            {"mesh": 0, "scale": [-2, 3, 1], "rotation": [0, 0, math.sqrt(.5), math.sqrt(.5)]},
            {"mesh": 0, "matrix": [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 4, 1]},
        ]
        write_glb(self.path, data, binary)
        result = audit(self.path)
        self.assertEqual(result["unique_mesh_triangles"], 2)
        self.assertEqual(result["scene"]["triangles_submitted"], 4)
        self.assertEqual(result["scene"]["mesh_instances"], 2)
        self.assertEqual(result["primitives"][0]["position_bounds"]["max"], [999, 999, 999])
        self.assertEqual(result["primitives"][0]["referenced_position_bounds"]["max"], [2, 1, 0])
        for actual, expected in zip(result["base_geometry_scene_bounds_m"]["dimensions"], [5, 5, 4]):
            self.assertAlmostEqual(actual, expected)
        comparison = compare_budget(result, {"target_polycount": 3, "cap": 4, "instances_per_source": 3})
        self.assertEqual(comparison["status"], "PASSED")
        self.assertEqual(comparison["target_status"], "EXCEEDED")
        self.assertEqual(comparison["source_contribution_triangles"], 12)
        self.assertEqual(compare_budget(result, {"target_polycount": 2, "cap": 3})["status"], "FAILED")

    def test_strips_fans_lines_and_degenerate_indices(self):
        for mode, indices, expected, degenerates in ((5, (0, 1, 2, 2, 3, 0), 4, 2),
                                                     (6, (0, 1, 2, 3), 2, 0),
                                                     (1, (0, 1, 2, 3), 0, 0)):
            with self.subTest(mode=mode):
                data, binary = fixture(mode, indices)
                write_glb(self.path, data, binary)
                result = audit(self.path)
                self.assertEqual(result["unique_mesh_triangles"], expected)
                self.assertEqual(result["primitives"][0]["repeated_index_degenerate_triangles"], degenerates)

    def test_sparse_nonindexed_gltf_external_binary(self):
        binary = bytes([1, 2]) + b"\0\0" + struct.pack("<ffffff", 1, 0, 0, 0, 1, 0)
        data = {"asset": {"version": "2.0"}, "buffers": [{"uri": "positions.bin", "byteLength": len(binary)}],
                "bufferViews": [{"buffer": 0, "byteLength": 2}, {"buffer": 0, "byteOffset": 4, "byteLength": 24}],
                "accessors": [{"componentType": 5126, "type": "VEC3", "count": 3, "sparse": {
                    "count": 2, "indices": {"bufferView": 0, "componentType": 5121}, "values": {"bufferView": 1}}}],
                "meshes": [{"primitives": [{"attributes": {"POSITION": 0}}]}], "nodes": [{"mesh": 0}]}
        path = self.path.with_suffix(".gltf")
        path.write_text(json.dumps(data))
        (path.parent / "positions.bin").write_bytes(binary)
        result = audit(path)
        self.assertEqual(result["unique_mesh_triangles"], 1)
        self.assertEqual(result["base_geometry_scene_bounds_m"]["dimensions"], [1, 1, 0])
        self.assertTrue(result["uses_default_material"])

    def test_image_headers_and_explicit_rgba8_estimates(self):
        png = b"\x89PNG\r\n\x1a\n" + struct.pack(">I", 13) + b"IHDR" + struct.pack(">II", 2048, 1024)
        self.assertEqual(image_dimensions(png), {"format": "PNG", "width": 2048, "height": 1024})
        jpeg = b"\xff\xd8\xff\xc0" + struct.pack(">HBHH", 7, 8, 16, 32)
        self.assertEqual(image_dimensions(jpeg), {"format": "JPEG", "width": 32, "height": 16})
        self.assertEqual(image_memory_estimate({"width": 2, "height": 2}),
                         {"rgba8_base_bytes_estimate": 16, "rgba8_full_mip_bytes_estimate": 20})
        data, binary = fixture()
        data["images"] = [{"uri": "data:image/png;base64," + base64.b64encode(png).decode()}]
        write_glb(self.path, data, binary)
        self.assertEqual(audit(self.path)["image_encoded_bytes"], len(png))

    def test_compression_and_invalid_indices_are_not_reported_as_measured(self):
        data, binary = fixture()
        compressed = copy.deepcopy(data)
        compressed["meshes"][0]["primitives"][0]["extensions"] = {"KHR_draco_mesh_compression": {}}
        write_glb(self.path, compressed, binary)
        with self.assertRaises(Unsupported):
            audit(self.path)
        data, binary = fixture(indices=(0, 1, 9))
        write_glb(self.path, data, binary)
        with self.assertRaisesRegex(ValueError, "missing position"):
            audit(self.path)


if __name__ == "__main__":
    unittest.main()
