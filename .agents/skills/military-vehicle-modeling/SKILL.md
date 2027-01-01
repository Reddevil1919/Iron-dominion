---
name: military-vehicle-modeling
description: Author or revise a vehicle silhouette, track layout or articulated rig in Iron Dominion.
---

# Military Vehicle Modeling

Read docs/v2/24-ART-DIRECTION-BIBLE.md for scale. Start with the profile and the view from above. Keep metric scale, ground centre origin, Blender +Y forward and +Z up. Godot faces -Z.

For tank experiments edit scripts/vehicle-review/desert.py. Use the existing box, disc and section groups. Work in assembled coordinates before parenting. Keep chassis parts stationary when traversing. Parent the secondary socket to the turret and the main muzzle to the barrel. Check both at rest and deflected.

Run scripts/review-vehicle.sh --render. Check wheel contact, track continuity and turret clearance in all views. Report triangle count and bounds, identify unresolved clipping. Preserve simulation dimensions.
