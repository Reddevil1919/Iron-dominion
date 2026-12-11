# Art and audio pipeline
Preserve current procedural art as fallback. Use Blender -> UV/rig -> PBR textures -> glTF/GLB -> Godot imported resources. Original or permissively licensed assets only; asset manifest records author, source, license, modification and attribution. No copied Generals/CoH assets. Reference images not production assets.
Define consistent meters, pivot, forward axis, turret socket, muzzle socket, footprint and team-color mask. Infantry animation states idle, run, aim, fire, cover, suppressed, fall; vehicle track motion, steering, recoil; buildings construction, damaged, destroyed. LOD0/1/2 and simplified collision, shared materials, instancing and pooled VFX. Use readability tests at minimum/maximum tactical zoom. No per-unit expensive unique shaders by default.
Audio: original cues, spatial positioning, voice priorities, music/ambience buses, independent persisted levels, no hidden contact leaks. Fix retained WAV/playback references; benchmark with audio separately.
## Acceptance
One complete reference unit and building imported and reviewed before mass production; no missing textures, correct sockets, acceptable silhouette at zoom, documented LOD budgets, before/after GPU metrics. Human review of animations, clipping, mix and asset licenses.

## Sprint 7.2 reference implementation

Use the [graphics audit](23-GRAPHICS-AUDIT.md), [art direction
bible](24-ART-DIRECTION-BIBLE.md), [production
pipeline](25-ASSET-PRODUCTION-PIPELINE.md) and [asset
manifest](../../assets/ASSET_MANIFEST.md). This sprint establishes
the reference models, lighting and validation workflow. Sprint 15
industrializes the pipeline for larger asset sets. Sprints 16–18
extend the roster and buildings, presentation and effects, and the
full environment library.
