"""Optional review configuration for the original tank. Runs inside Blender."""
import math

import bpy


def configure(box, disc, point, materials, parts):
    # Preserve the runtime OBJ rig. Work only on the assembled preview.
    for material, rgb in zip(materials, [
        (.48, .345, .19), (.092, .085, .07), (.029, .025, .019),
        (.018, .12, .16), (.21, .19, .14), (.038, .20, .34),
        (.18, .15, .08), (.058, .053, .045)
    ], strict=True):
        material.diffuse_color = (*rgb, 1)

    for side in (-1, 1):
        # Follow the same stadium curve as preview_tracks, at constant pitch.
        radius, straight = .411, 3.88
        half = straight + math.pi * radius
        for index in range(56):
            distance = index * half / 28
            sign = 1 if distance < half else -1
            phase = distance % half
            angle = max(0, phase - straight) / radius
            z = sign * (min(phase, straight) - straight / 2 + radius * math.sin(angle))
            y = .46 - sign * radius * math.cos(angle)
            shoe = box("hull", "Track shoe", (side * 1.42, y, z), (.732, .066, .153), 7, .01)
            shoe.rotation_euler.x = -angle
        for i in range(5):
            z = (i - 2) * .93
            box("hull", "Side screen", (side * 1.79, .969, z), (.065, .396, .895), 0, .02)
            for dz in (-.32, .32):
                disc("hull", "Screen fastener", (side * 1.83, 1.08, z + dz), .032, .024, 4, "x", 8)
        for i in range(3):
            box("turret", "Recognition bar", (side * 1.332, 1.84, (i-1)*.125),
                (.027, .17, .068), 5, .006)
        for i in range(4):
            disc("turret", "Rack post", (side * (i+.5)*.292, 2.10, 1.708), .018, .43, 1, sides=8)
    for y in (2.02, 2.16, 2.30):
        disc("turret", "Basket rail", (0, y, 1.71), .018, 2.13, 1, "x", 8)

    root = bpy.data.objects["TankReference"]
    turret = bpy.data.objects["Socket_Turret"]
    pivot = bpy.data.objects.new("GunPivot", None)
    bpy.context.collection.objects.link(pivot)
    pivot.parent = turret
    pivot.location = point(0, .38, -1.12)
    bpy.context.view_layer.update()
    for section, parent, socket in [
        ("hull", root, None), ("turret", turret, "Socket_SecondaryMuzzle"),
        ("gun", pivot, "Socket_CannonMuzzle")
    ]:
        for obj in parts[section] + ([bpy.data.objects[socket]] if socket else []):
            obj.location -= parent.matrix_world.translation
            obj.parent = parent
