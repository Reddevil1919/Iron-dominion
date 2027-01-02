"""Offline conversion of Artem Goyko's CC BY 4.0 M1 Abrams into TankMotion coordinates."""
import hashlib
import json
import struct
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix

source = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
output = Path(__file__).resolve().parents[1] / "game/Assets/Abrams"
data = source.read_bytes()
if hashlib.sha256(data).hexdigest() != "b6d0b9c75dcaa4ff0aa2f85cc207a0def4d6d4b0ce47378979288cccfe835c3b":
    raise ValueError("Unexpected source revision. Check provenance and recalibrate pivots before import.")
output.mkdir(exist_ok=True)
length = struct.unpack_from("<I", data, 12)[0]
doc = json.loads(data[20:20+length])
for image, name in zip(doc["images"], ("body.jpg", "orm.png", "normal.jpg",
                                       "track.png", "track_orm.png", "track_normal.png"), strict=True):
    view = doc["bufferViews"][image["bufferView"]]
    start = 28 + length + view["byteOffset"]
    (output / name).write_bytes(data[start:start+view["byteLength"]])


def classify(obj, points):
    # UV and hard-normal seams duplicate vertices. Group by position for
    # classification only, leaving the original UV loops and split normals intact.
    ids = {}
    parent = [ids.setdefault(tuple(v), i) for i, v in enumerate(points.round(5))]

    def root(i):
        while parent[i] != i:
            i = parent[i]
        return i

    for edge in obj.data.edges:
        a, b = edge.vertices
        parent[root(a)] = root(b)
    groups = {}
    for i in range(len(points)):
        groups.setdefault(root(i), []).append(i)
    if len(groups) != 349:
        raise ValueError("Unexpected body topology")
    labels = np.zeros(len(points), dtype=int)
    for group in groups.values():
        lo, hi = points[group].min(0), points[group].max(0)
        if lo[0] < -.48 and hi[1] < .025:
            labels[group] = 2  # barrel, bore and forward fittings
        elif hi[2] > -.08 and lo[2] > -.082 and lo[0] < .41:
            labels[group] = 1  # turret, bustle, sights and aerials
    return labels


def export(obj, labels, part, name, pivot):
    mesh = obj.data.copy()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if labels[v.index] != part], context="VERTS")
    bm.to_mesh(mesh)
    bm.free()
    # +X in the source points aft. Bake scale and orientation into local
    # coordinates before writing Blender +Y forward as Godot -Z forward.
    transform = Matrix(((0, 9, 0, 0), (-7.38, 0, 0, .065 * 7.38 - pivot[0]),
                        (0, 0, 9, .2421 * 9 - pivot[1]), (0, 0, 0, 1)))
    mesh.transform(transform @ obj.matrix_world)
    mesh.update()
    piece = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(piece)
    bpy.ops.object.select_all(action="DESELECT")
    piece.select_set(True)
    decimate = piece.modifiers.new("Distance", "DECIMATE")
    for level, ratio in enumerate((1, .35, .1)):
        decimate.ratio = ratio
        bpy.context.view_layer.update()
        path = output / f"{name}{level}.obj"
        bpy.ops.wm.obj_export(filepath=str(path), export_selected_objects=True, export_materials=False,
                              export_triangulated_mesh=True, forward_axis="NEGATIVE_Z", up_axis="Y")
        print(path.name, path.read_text().count("\nf "))


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(source))
for obj in list(bpy.context.scene.objects):
    if obj.type != "MESH":
        continue
    points = np.array([obj.matrix_world @ v.co for v in obj.data.vertices])
    if obj.name.startswith("Material_002"):
        export(obj, np.zeros(len(points)), 0, "tracks", (0, 0))
    else:
        labels = classify(obj, points)
        export(obj, labels, 0, "hull", (0, 0))
        export(obj, labels, 1, "turret", (0, 1.43))
        export(obj, labels, 2, "gun", (1.12, 1.81))
