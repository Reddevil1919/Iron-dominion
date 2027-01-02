---
name: pbr-material-authoring
description: Prepare, inspect or tune Iron Dominion vehicle finishes and maps.
---

# Pbr Material Authoring

Inspect FINISHES and atlas() in scripts/author-reference-tank.py and game/Scripts/TankArt.cs. Match the existing UV swatches. Treat albedo as sRGB, normals and ORM as data. Check occlusion in red, roughness in green and metallic in blue. Preserve identification masks.

Compare paint, steel, optics, rubber and canvas in sun and shade. Evaluate mip transitions at 32 m. Check the game shader with the gameplay capture procedure in docs/v2/26-VISUAL-TRANSFORMATION.md. The isolated GLB only checks material factors. Report which maps were actually sampled and their sizes.
