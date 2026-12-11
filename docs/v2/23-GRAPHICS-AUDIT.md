# Sprint 7.2 graphics audit

Baseline source is main at `5ea1d1c`, before any sprint art changes.
The gameplay and art review covers both Logistics Depot and Desert Supply.
Visual captures use the actual battlefield scene and starting roster.

| Area | Baseline implementation | Quality and scaling issues |
| --- | --- | --- |
| Renderers | Compatibility is the project default. Forward+ is an argument override. It adds depot SSAO and two local fog volumes. | The same depot haze and atmosphere path is also called on desert maps. No quality selection, fallback UI or scalable shadow settings. |
| Lighting | One warm directional sun, cool fixed ambient light, procedural sky for reflections, directional shadows, local contact stamps. | Desert inherits the depot setup. The broad warm fill and monochrome sand compress the contrast between routes, structures and terrain. |
| Tank | Original Blender source, three indexed OBJ meshes, painted/bare metal, rubber, glass, wear, and three 2048² SVG atlas channels. Approximately 10,240 triangles before belts. Independent suspension, turret, recoil, tread phase and muzzle. | Broad flat plates dominate. Raw wheels are static, the roof lacks a clear secondary weapon silhouette, and small repeat wear motifs read uniformly. No authored tactical mesh tiers. |
| Infantry | Four skinned soldiers in one mesh and a 64-bone skeleton, shared per team and role. Bind-space weave, stitching, painted identification, planted-foot kneel-to-gait interpolation, suppression, firing and death. | The well-equipped silhouette reads more clearly close up than in a fight. Uniform and equipment values are similar. The visible squad always runs the full procedural pose and uses the same source mesh. |
| Buildings | Original procedural depot kit with headhouse, optics, communications and construction staging. Concrete pads and oriented production aprons share the depot material. | The HQ has a mostly rectangular profile. The economy-role structures and stockpiles use simpler cubes and large team-color fills. There are no mesh tiers. |
| Desert | Flat scenario geometry with noise-driven sand, gravel cover, symmetric obstacles and stockpiles. Legacy depot already has surface transitions, industrial landmarks and vegetation. | Desert Supply lacks a continuous road network, rock strata, environmental clusters and weathering transitions. Cover and resources must remain recognizable above decoration. |
| Combat effects | Mesh-batched muzzle flashes, shells, smoke, debris, contact-based impacts, tread marks, engine damage and casualties. Visuals use events, interpolation and visibility checks. | Presentation budgets are fixed. Some effects share too broad a silhouette. Tanks lack a clear secondary visual muzzle and structures have little progressive feedback. |
| Camera and readability | Orthographic tactical camera, panning and edge limits, actor rings, health bars and player-filtered minimap. Terrain visibility uses a fog mask; enemy views hide with contacts. | Upgrading ground and atmosphere must maintain fog value separation, not introduce new apparent obstacles, and retain team-color shapes at the widest zoom. |
| Asset sharing | Source geometry and material caching for several kinds, combined infantry and building surfaces, MultiMesh for trails/effects. | More prop detail needs spatially chunked instancing. Measure actual rendered primitives, since tick and actor counts omit these costs. |

The strongest source of the prototype look is the desert's single broad
surface and box silhouettes around the more developed tank and infantry
art. Invest first in architectural profiles, material boundaries, road
routing cues and restrained identification. Adapt the existing actor rigs,
combat event path and fog model.

## Reproduction

Use Godot 4.6.3 .NET, 1280×720, the Compatibility renderer, the default
fixed sun, the passive opponent and the capture harness at 12 physics
frames after scene load. Desert Supply supplies the starting base,
headquarters, rifle squad and wide shot. The depot supplies a tank and
mixed roster at its existing starting positions. The harness freezes
the tree and uses an identical set of orthographic camera transforms.

```bash
export IRON_GRAPHICS_CAPTURE=/tmp/iron-baseline
"$GODOT_BIN" --path game --resolution 1280x720 --fixed-fps 20 \
  --script "$PWD/tests/godot/graphics_capture.gd" -- --passive-opponent --profile economy
"$GODOT_BIN" --path game --resolution 1280x720 --fixed-fps 20 \
  --script "$PWD/tests/godot/graphics_capture.gd" -- --passive-opponent
```

The cloud machine exposed no physical render device or Vulkan ICD at
baseline. Godot launched graphically in private Xvfb on Mesa llvmpipe
(OpenGL 4.5). Use that renderer for image comparisons only. It cannot
establish Windows or physical GPU performance.

Set `IRON_GRAPHICS_ACTION=1` for the depot run to capture the same
issued movement orders and a live cannon flash. On software rendering
add `--disable-render-loop` so the harness only draws its samples.
