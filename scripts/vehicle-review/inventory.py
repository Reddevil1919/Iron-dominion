"""Inventory a cleared local GLB without loading a .blend file or fetching resources."""
import hashlib
import json
from pathlib import Path
import struct
import sys

import bpy


def inspect(path):
    with path.open("rb") as stream:
        digest = hashlib.file_digest(stream, "sha256").hexdigest()
    with path.open("rb") as stream:
        magic, version, size, length, kind = struct.unpack("<4sIII4s", stream.read(20))
        if (magic, version, size, kind) != (b"glTF", 2, path.stat().st_size, b"JSON"):
            raise ValueError("Expected a complete glTF 2.0 binary")
        document = json.loads(stream.read(length))
    for key in ("buffers", "images"):
        if any("uri" in item for item in document.get(key, [])):
            raise ValueError("Use a self-contained GLB with embedded buffer views")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if bpy.ops.import_scene.gltf(filepath=str(path)) != {"FINISHED"}:
        raise ValueError("GLB import failed")
    meshes = [obj.data for obj in bpy.context.scene.objects if obj.type == "MESH"]
    if not meshes:
        raise ValueError("No visible geometry to review")
    return {
        "sha256": digest,
        "mesh_instances": len(meshes),
        "triangles_including_instances": sum(len(mesh.loop_triangles) for mesh in meshes),
        "instances_without_uv": sum(not mesh.uv_layers for mesh in meshes),
        "materials": sorted(mat.name for mat in bpy.data.materials),
        "image_pixels": {image.name: list(image.size) for image in bpy.data.images if image.users},
        "animations": [clip.get("name") for clip in document.get("animations", [])],
    }


if __name__ == "__main__":
    asset = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
    print("VEHICLE_INVENTORY", json.dumps(inspect(asset), sort_keys=True))
