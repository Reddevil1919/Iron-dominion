# Asset production pipeline

The [asset manifest](../../assets/ASSET_MANIFEST.md) records provenance.
Blender 4.3.2 and its Python/glTF exporter are available for the tank.
Godot 4.6.3 .NET builds the rifle and buildings as original procedural
meshes and renders them through the normal battlefield scene.

## Regenerate and review

```bash
blender --background -t 2 --factory-startup --python-exit-code 1 \
  --python scripts/author-reference-tank.py -- --output game/Assets/ReferenceTank \
  --blend /tmp/iron-reference-tank.blend --glb /tmp/iron-reference-tank.glb
"$GODOT_BIN" --headless --path game --editor --import
scripts/validate-godot.sh
```

The runtime imports text OBJ and SVG outputs to keep source reviewable;
the GLB is a standalone editable-review interchange export. The game
shader binds its own shared albedo, tangent normals and ORM atlas.
The GLB preview carries material slots and approximate flat finishes.
The Blender source assigns atlas UVs after bevels and exports each
articulated piece as a separate baked surface. Import uses generated
tangents and shadow meshes. Keep the OBJ/SVG source. Leave .blend,
GLB previews and Godot caches out of version control.

## Naming and assembly

One unit equals one metre. Source authored in Blender Z-up converts to
Godot Y-up. Vehicles face local -Z, with unit root on the ground center.
Place hull, turret traverse and barrel recoil pivots before adding
detail. `ArmoredHull`, `Turret`, `Gun` and `TrackBelts` are runtime
mounts. The main cannon socket sits at barrel-local (0, 0, -2.70) and
the secondary socket at turret-local (-0.54, 1.11, -1.09).
Use descriptive lowercase names for material texture roles. Use a
2048² tank atlas with three maps, each with fixed swatch layout and
mip filtering. The rifle uses bind-space garment coordinates with no
external texture atlas. Infantry poses use the shared 64-bone squad
skeleton. Keep idle, walk/run, aim, fire, cover, suppression, rise and
collapse as presentation states on the same rig.

Buildings face local +Z. Keep the root at ground center and apply the
existing quarter-turn transform. Use the authored or placement-derived
production exit and the matching visual apron. Validate build-preview
outline, mesh overhang, damage state and entrance before release.
The shared construction layers, footprint, picking proxy and production
rules carry through to all detail levels.

## Fallback and validation

The visual registry gives the tank a single asset root by content ID.
Missing LOD parts reuse the detailed mesh. Missing detailed parts use
shared procedural substitutes. Missing maps use safe, flat defaults.
The unit rig and collision proxies continue to use the existing picking
and gameplay dimensions in either case. All staging, rock, plant and
stockpile presentation roots outside the original picking bodies
omit gameplay collision.

The Godot graphics smoke measures triangle counts, checks fallback,
skeleton binds, settings restore, HQ bounds and LOD transitions.
Use the actual gameplay scenarios for construction, weapons, fog, save
restore and cleanup. Check the [performance report](../09-PERFORMANCE.md)
for rendered metrics and [graphics audit](23-GRAPHICS-AUDIT.md) for
reproducible sample cameras.

For the isolated articulated GLB preview, source inventory and visual screening procedure see the [vehicle workshop](27-VEHICLE-WORKSHOP.md).
