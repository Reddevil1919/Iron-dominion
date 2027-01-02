---
name: blender-asset-pipeline
description: Regenerate the original tank in Blender or diagnose GLB handoff failures.
---

# Blender Asset Pipeline

Check blender -v and the Godot version specified in docs/08-SETUP.md. Use Bash from the repository root with GODOT_BIN set. Run scripts/review-vehicle.sh --headless for isolated generation and import. Use --render with a display to include image review.

Inspect the printed workspace. Verify tank.blend, studio/tank.glb, three OBJ tiers per section and three SVG atlases. On export failure inspect the first Python exception and confirm the bundled glTF exporter is present. Optional Draco is unused.

Keep generated files out of commits. Check git status and report versions, checks and the temporary output directory.
