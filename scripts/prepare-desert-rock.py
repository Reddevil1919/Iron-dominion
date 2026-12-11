"""Normalize and decimate the CC0 Poly Haven Namaqualand scan for tactical instancing."""
import argparse
import sys
from pathlib import Path

import bpy
from mathutils import Vector


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    options = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(options.source))
    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for mesh in meshes:
        mesh.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    rock = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bounds = list(map(Vector, rock.bound_box))
    minimum = Vector(tuple(min(c[i] for c in bounds) for i in range(3)))
    maximum = Vector(tuple(max(c[i] for c in bounds) for i in range(3)))
    scale = .97 / max(maximum.x - minimum.x, maximum.y - minimum.y)
    origin = Vector(((minimum.x + maximum.x) * .5, (minimum.y + maximum.y) * .5, minimum.z))
    for v in rock.data.vertices:
        v.co = (v.co - origin) * scale
    # Keep the scanned silhouette. Limit source geometry before the MultiMesh replicates it.
    modifier = rock.modifiers.new("Tactical rock budget", "DECIMATE")
    modifier.ratio = min(1.0, 184 / max(1, len(rock.data.polygons)))
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.ops.wm.obj_export(filepath=str(options.output), export_selected_objects=True,
                          forward_axis="NEGATIVE_Z", up_axis="Y", export_triangulated_mesh=True,
                          export_materials=False, export_normals=True, export_uv=False)


if __name__ == "__main__":
    main()
