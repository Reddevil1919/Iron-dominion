# M1 Abrams · optional visual trial

The [credits and exact input revision](../../assets/ASSET_MANIFEST.md)
are part of this integration. Use the complete self-contained Sketchfab
GLB from the credited source. No account details or third-party binaries
belong in Git. The importer accepts only the reviewed hash. No dependency
on the review studio branch.

## Local setup

Use the [pinned toolchain](../08-SETUP.md), Blender 4.3.2 and GNU Bash.
From the repository root, with GODOT_BIN pointing at Godot 4.6.3 .NET:

```bash
dotnet build game -c Debug
scripts/install-abrams.sh /path/to/m1_abrams.glb
"$GODOT_BIN" --path game -- --profile economy --graphics medium --abrams
```

Both teams use the same model with distinct turret markings for comparison.
Without the flag or with an incomplete kit, the reference tank remains.
Only the optional local folder game/Assets/Abrams is generated. Delete it
before exporting a build without these assets. The game exports all resources.
When including this kit, ship the asset manifest. No changes to combat,
collision, production, navigation, saves or simulation.

## Checks

```bash
for scenario in unit_movement unit_combat; do
    "$GODOT_BIN" --headless --path game --fixed-fps 60 --quit-after 4500 \
      --script "$PWD/tests/godot/${scenario}_smoke.gd" -- --passive-opponent --graphics medium --abrams
done
IRON_GRAPHICS_CAPTURE=/tmp/abrams "$GODOT_BIN" --path game --audio-driver Dummy \
  --disable-render-loop --resolution 1280x720 --fixed-fps 20 \
  --script "$PWD/tests/godot/graphics_capture.gd" -- --passive-opponent --graphics medium --abrams
```

Require both success markers. Repeat the last command in a separate
directory without --abrams for matched views. These are real depot
fixtures. In Desert Supply produce a tank at the factory to inspect it.

## Adaptation

Blender imports two mesh instances and no animation clips. The body
has 349 position-connected components including UV seams joined for
classification only. Component bounds identify barrel and turret parts.
The rig maintains the existing suspension and traverse mounts, with a
3.20 m muzzle offset. Length and width are adjusted separately to retain
the game's proportions. Source textures are extracted without repainting.
One 4096² albedo/normal/ORM set covers the vehicle and a 1024² set
covers the belts. Each tier uses four surfaces. The two reduced tiers
use Blender decimation. Check thin railings and optics before final art
approval. Wheels and individual links remain rigid. The belt shader
suggests travel by moving highlights, with independent left/right phases.
The secondary shot still uses the game’s generic socket. Additional
artwork for a roof weapon and physical wheel rotation remains open.

## Measured review

Godot reported 40,167 / 14,057 / 4,015 triangles at 18 / 72 / 170 m
orthographic sizes. In matched 1280 × 720 Medium Compatibility renders
(Mesa llvmpipe), whole-frame draw calls held at 70 close and 92 tactical.
Reported primitives rose from 112,132 to 154,099 close and 172,056 to
185,647 tactical. These are render counters, not GPU timing. Adding the
optional kit increases texture memory. A physical GPU test remains open.

The first frame exposed a roof-obscuring health bar and color leaking
onto the wheels. The revised trial raises and narrows the bar and
restricts the two team stripes to the turret. At tactical zoom the desert
paint remains visible but the stripes are small. Human review is pending.
