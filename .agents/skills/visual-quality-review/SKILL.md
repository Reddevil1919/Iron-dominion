---
name: visual-quality-review
description: Review genuine Godot renders of a vehicle at tactical and inspection zoom.
---

# Visual Quality Review

Run scripts/review-vehicle.sh --render with a display. Open front.png, rear.png and tactical.png from the printed studio directory. Compare the same renderer, pose, camera size and resolution. Check silhouette, team identification, seams, floating parts, aliasing and shadows. Record at least one concrete observation per view and repeat after fixes.

For gameplay comparisons use tests/godot/graphics_capture.gd and docs/v2/26-VISUAL-TRANSFORMATION.md. Label software rendering, third-party previews and review-only assets. Keep human approval pending until received.
