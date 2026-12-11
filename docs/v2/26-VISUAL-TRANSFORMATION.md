# Desert Supply visual transformation

The Sprint 7.2 review found a bounded, noisy terrain slab, low-contrast
architecture and several detached diagnostic panels. Sprint 7.3 uses a
light, dry basin around a dark asphalt corridor. Field installations
share chamfered blast faces, graded concrete, charcoal roof planes,
protective glazing and a small three-strike service mark. Generals and
Company of Heroes provided visual reference for silhouette and layout.
All kit and command graphics have original forms.

## Development renders

| Milestone | What was inspected | Visible follow-up |
| --- | --- | --- |
| Terrain | Matched start and wide renders showed that the landscape hid the slab, but the unscouted mask still drew a hard rectangle. | Feathered the mask only outside the game bounds. Broke up asphalt with exposed aggregate and shoulder dirt. |
| Headquarters and infrastructure | Matched front and wide renders showed the new bunker volume, recessed armor, command glazing, antenna and equipment. | Added the rest of the kit to a valid checkpoint and checked silhouettes together at 39 and 60 metres. |
| Command interface | Matched starting renders showed the new map dock and information strip, with the two permanent diagnostics removed from the open field. | Checked selection, alert, production and construction during a staged match. |
| Integrated battlefield | The matched 1080p fixture uses a developed base, scout helicopter, air defense, infantry, tank, builder and supply truck. | Inspected live screenshots for boundaries, visible world state and command readability. |

## Capture the same match state

Use Godot 4.6.3 .NET at 1920×1080 with Compatibility and Medium.
Build and import both revisions. Both runs call the **same** script from
this branch. Supply a fresh app data directory for each launch. The
script builds the same version-12 checkpoint through the game's save and
load path. It adds a validated roster and the completed buildings,
selects units and issues an ordinary supply assignment. The cargo shot
waits until the truck actually loads 100 credits. The depot pass follows
the same orders until Godot draws a real cannon burst.

```bash
export IRON_GRAPHICS_CAPTURE=/tmp/iron-s73
export IRON_GRAPHICS_SHOWCASE=1 IRON_GRAPHICS_ACTION=1
script="$PWD/tests/godot/graphics_capture.gd"
XDG_DATA_HOME="$(mktemp -d)" "$GODOT_BIN" --path game --audio-driver Dummy \
  --disable-render-loop --resolution 1920x1080 --fixed-fps 20 \
  --script "$script" -- --passive-opponent --graphics medium --profile economy
XDG_DATA_HOME="$(mktemp -d)" "$GODOT_BIN" --path game --audio-driver Dummy \
  --disable-render-loop --resolution 1920x1080 --fixed-fps 20 \
  --script "$script" -- --passive-opponent --graphics medium
```

Use a separate output folder when running the baseline at main revision
`1ae38af`. The fixture reloads through the real persistence path and
uses the normal scene, fog, HUD and rendering resource loaders. It
is an isolated test fixture. The same visuals load in an ordinary
economy match through the normal launcher.

The comparison set contains 14 pairs at 1920×1080. It includes the
starting and developed bases, HQ close-up, a multi-building view, wide
and western-perimeter views, infantry and tank close-ups, a mixed
army, a loaded supply truck, live cannon fire, construction placement,
production and the tactical HUD. The terrain and base, units and
combat, and tactical interface boards are assembled from those
unretouched screenshots.

## Architecture boundaries

The rendered landscape continues past the playfield. Elevation ramps
begin outside the legal area. The gameplay ground box remains visible
to navigation, picking and impact queries through the original adapter.
Camera panning limits, cover, production, resources and scenario hashes
derive from the existing authored simulation data. Atmosphere and the
feathered perimeter mask affect presentation only. Rock scans and dry
vegetation never join a collision layer. The seven new meshes use the
same authored local axes and scale to the validated footprint.

The render profiles and mesh switching from ADR-014 still apply. The
command interface retains existing callbacks for attack, movement,
repair, rally, production and construction. Graphite panels use backed
labels and signal shapes. Detailed logistics is selectable and can be
pinned through `--hud-diagnostics`. The standard graphical economy
opening starts near the local HQ at a 76 m orthographic view.
The existing minimap continues to filter contacts by player visibility.

## Asset workflow

Generate the original kit using Blender 4.3.

```bash
blender --background -t 2 --factory-startup --python-exit-code 1 \
  --python scripts/author-desert-structures.py -- --output game/Assets/DesertKit
blender --background -t 2 --factory-startup --python-exit-code 1 \
  --python scripts/prepare-desert-rock.py -- --source /path/to/namaqualand_rocks_01_1k.gltf \
  --output game/Assets/DesertKit/namaqualand_rock.obj
```

Each kit surface stores a finish class in its UVs. The shared Godot
material applies concrete, dark steel, glass and team identification.
Godot scales the meshes to the existing footprint and retains the
local exit orientation. The assets use inspectable OBJ and SVG files. The [asset manifest](../../assets/ASSET_MANIFEST.md)
records the scanned rock provenance, acquisition and license.

## Pending visual acceptance

The reference capture host uses Mesa llvmpipe. Physical GPU targets,
Forward+ visual parity, native Windows execution and human artistic
approval remain open. The playable ground remains logically flat.
Unit portraits and building thumbnails use original silhouette icons.
The complete command dock is scoped to the economy profile. The legacy
depot retains its panel placement with the shared visual style.
Infantry retains the existing procedural rig, and the existing
simulation-controlled rotor and track mounts still drive motion.
The smoke and sparks are reference effects and the wreck glow is
short-lived. Tank and infantry changes are smaller than the environment
and HUD changes in the paired renders. Roof details, contact shadows
and team markings still need a human readability check at native
resolution across the normal camera range.
