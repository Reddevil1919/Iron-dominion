# Contemporary art direction

Iron Dominion takes place in a fictional present-day conflict. The first
battlefield is a temporary military logistics depot. Concrete approaches,
patched asphalt, gravel, conifers and weathered freight containers establish
the setting. Warm low-angle sunlight and cool ambient fill define the light.
Both forces use muted uniforms and paint. Blue and orange identification
panels and existing tactical overlays distinguish the forces at overview zoom.

| Subject | Visual language | Motion |
| --- | --- | --- |
| Infantry | Four helmeted soldiers with vests, packs and small identification panels. Cool olive-pattern fabric and a deeper pack for Blue. Warm clay tones and a flatter pack for Orange. | Weighted joints with staggered steps, lateral steps through turns and foot lift. The squad lowers in cover, takes staggered positions at the halt and recovers into a stride when leaving. |
| Tracked armor | Low hull, exposed track wheels, weathered armor panels, rear grille and contrasting identification marks. | Each belt follows travel and steering. The armor pitches at launch and braking, rolls outward in a turn and settles over the tracks. The turret turns separately and the gun recoils and recovers. |
| Buildings | Concrete command posts with roof equipment. Barracks use low ribbed metal roofs and repeated doors. | Building damage and destruction retain the tactical feedback used in the original battlefield. |
| Ground | Service roads, slab yards and scrub transition through gravel verges. Directional cover uses a compacted gravel surface and a dark protective edge with ochre diagonal markings. | Surface wear and markings remain fixed in world space at every camera zoom. |

All geometry and ground shading in this pass are authored in the repository.
The models are sized for an RTS camera. Collision, visibility, navigation,
combat and saved game positions use the same simulation data. Factions,
equipment and identification markings are fictional.

## Infantry reference

One skinned mesh and one Godot skeleton render the four members of each
squad. Each soldier uses sixteen joints. The meshes for each faction and
their skin binds are shared by its squads. The view generates the final pose
from movement speed, cover, fire events and suppression. The view limits how
quickly the formation rotates on a move order and combines its travel with
the arc followed by each soldier. Each soldier advances the gait at their own
pace, takes shorter lateral steps and turns their head into the new direction.
The boots travel back against the local direction during ground contact.
If the squad is told to halt during a turn, it can finish repositioning its
feet at the halt. Foot contact is estimated from the gait and can still slide
briefly. Firing keeps its immediate rifle alignment to the target.

On marked gravel, movement uses a shorter, lower stride. At a halt the
front pair settle onto opposite knees while the rear pair crouch and scan
outward. Their boots reposition in short lifts with staggered timing.
The front pair can shoulder and fire their rifles from the low stance.
Suppression adds a deeper tuck. On a renewed move from a settled kneel,
each lead soldier keeps the forward boot planted in world space and shifts
the hips over it at knee height. The planted leg pushes the pelvis up,
then the foot lifts into the moving gait. The soldiers lead with opposite
feet and start slightly apart. A loaded match restores the resting pose
from the cover and suppression state.

The uniform shader uses bind-space coordinates so the camouflage moves with
the fabric. Pouches, webbing and boots use muted rough surfaces. Metal
equipment has a separate roughness and reflectance response. Team markings
are placed on the pack and sleeves and stay readable at tactical zoom.
The look uses original programmatic geometry and materials. Motion uses
authored procedural poses and IK.

The target for a later art pass is finer cloth detail and prone transitions.
Check replacement models
at tactical zoom and overview. Preserve silhouette, faction identification
and the frame budget at 50 and 100 units.

## Engineer squad

The engineers use the infantry skeleton with tinted welding visors,
amber tool packs and short torches. The existing identification panels
carry each faction's color. During a repair, the lead engineer raises
the torch and traces a short seam. A blue-white arc follows the weld on
the tank hull. Small amber sparks fall away from the contact.

The compact overhead health bars sit closer to the units. Their fills
track damage and repair. The interface labels cover, and the infantry
posture and speed communicate suppression.

## Reference tank

The tank model was authored in Blender around the existing turret, barrel
and suspension pivots. A sloped glacis and beveled skirt panels define
the hull. Hatches, blue-gray optics, stowage, wheel hubs and cooling ribs
are modeled at RTS scale. The hull, turret and gun total 10,240 exported
triangles. Godot reads one indexed surface per part. The tread loops use
the same atlas while traveling independently in the existing rig.

One 2048 × 2048 atlas layout supplies albedo, tangent-space normals and
packed occlusion, roughness and metallic maps. Shared geometry and
textures support olive-blue and ochre-orange paint schemes. Separate
atlas regions keep identification paint distinct as the armor chips and
scorches. The smoke starts over the rear grille.

Regenerate the original models and texture maps with Blender 4.3:

```bash
blender --background --factory-startup --python-exit-code 1 \
  --python scripts/author-reference-tank.py -- --output game/Assets/ReferenceTank
```

Pass `--blend path/to/reference-tank.blend` to save the assembled source
preview with its editable parts. Godot imports the text OBJ and SVG
assets and generates mesh tangents, LODs and texture mipmaps.

## Tracked armor and combat feedback

Each belt follows a closed mesh around the running gear. A shared shader
draws tread links with separate phases for left and right. Travel and
steering drive the phases. The sprung armor above the belts responds to
acceleration and braking. Turn rate and speed drive a damped roll toward
the outside of a turn while the belts remain on the ground. The armor
returns level as the turn and braking finish. The paint finish and faction
marks stay on the same panels while the suspension moves.

Infantry fire poses the front pair's rifles and staggers three brief
recoil pulses across them. Flashes stay at the rifle muzzles. Small
smoke wisps and impact puffs follow the burst cadence.

A cannon shot produces one larger, irregular flash with gun recoil,
layered smoke and low dust kicked up under the muzzle. A compact shell
passes between the muzzle and the target. The heavier impact adds sparks
and debris that fall and fade near the hit. Effects follow the existing
shot event. Damage resolves on the simulation tick.

Rifle flashes, cannon flashes, shells, impacts and track dust use bounded
mesh batches. They respect fog of war and can finish a lethal impact
at a target's last visible position. Loading a match clears the batches.

## Surface impacts

Hits near infantry strike the ground in front of the squad. Dirt and
gravel kick up warm dust, grit and a dark mark. Concrete walls and
slabs give off pale dust and angular chips. Asphalt throws darker
aggregate. Tank hulls give a brief fan of sparks and retain a soot mark
on the struck panel as the tank moves.

The ground shader and the impact system use the same paved areas authored
in the main scene. Gravel parcels take precedence over the pavement under
them. Rifle bursts use smaller impacts than cannon fire. Marks fade over a
few seconds. Visible impacts follow the existing combat events.

## Tracks and footstep dust

Each belt leaves an independent tread pattern on loose soil and gravel.
The soil shows darker compressed tracks and warmer dust. The gravel has
lighter, shorter-lived dust and a weaker imprint. The authored asphalt
and concrete remain clean. A small cloud starts at the leading soldier's
boot during a footfall on loose ground.

The tread marks stay in place as the tank moves on. They fade between
7.5 and 12 seconds on the match clock. Enemy marks render in visible
ground cells after a visible pass. Loading clears the earlier trails.
The tread mesh uses a bounded instance pool, and puffs use bounded
particle batches.

## Damage on living tanks

At 65% health or below, chips and abrasions expose metal on the hull and
turret. At 30% or below, the panels show deeper soot and the rear grille
emits dark smoke. The faction markings remain visible. The smoke rises
and spreads behind a moving tank. Emission follows match time and visible
actors, and destruction hands the effect over to the existing blast.
The thresholds are presentation rules derived from the match's health data.
The same armor finish is restored when loading a save.

## Tank destruction and infantry casualties

The tank blast throws the turret and several armor and track fragments
through the flash, dust and smoke. Fragments tumble, settle individually
and stay on the ground for three seconds each.

Infantry still has one shared health pool per squad. On defeat, each of
its four soldiers blends from their current pose through a buckling pose
into a prone position. The timing and limb poses vary within the squad.
The fallen uniforms have localized stains, and the bodies stay down for
three seconds. Ground stains start on contact, stay red for three seconds,
dry toward brown until ten seconds and fade to clear by thirteen seconds.

Enemy effects start at a visible loss. Bodies, stains and debris respect
ground visibility as units move. These effects use the match clock and
clear when a save is loaded.

## Depot landmarks and wayfinding

The central loading frame is built into the freight yard footprint. The
yard also has a parked forklift, strapped pallets, a marked handling lane
and container doors with lock bars. The handling equipment sits inside
the roadblock's existing footprint. Selected painted surfaces use
procedural runoff and settled dust. The static freight yard takes its
light level from nearby visible ground around the roadblock.

The barracks show shuttered maintenance bays with protective bollards and
roof ventilation. Photovoltaic panels accompany the western relay mast.
The two perimeter gates have glazed guard booths outside the navigable
edge. Road arrows and stop lines mark the approaches.

The three capture points have ground names and distinct concrete aprons.
A marks Relay, B marks Service, and C marks Checkpoint. The segmented
capture outline follows the configured radius and changes color with
capture state. The floating sector letter becomes smaller at close zoom
to leave space for units, health bars and orders.

Gravel indicates directional cover. Ochre stripes on the dark edge mark
the protected side. Dashes mark the opposite boundary. The annotations
follow the authored parcel bounds and sit below the fog plane.

## Depot lighting

A warm lateral sun and cool ambient fill give the depot a clear
late-afternoon look. Exposure is fixed. The procedural sky supplies
reflections for materials such as the tank's bare metal and optics.
Soft contact marks sit beneath the track runs, infantry footprints and
loaded pallets alongside the directional shadows. Unit contact marks
follow rendered positions and are emitted only for visible actors.

Forward+ uses the same lighting and adds screen-space ambient occlusion
and localized volumetric haze around the apron and treeline. The haze is
an atmospheric effect. Actor and terrain visibility still come from the
existing fog-of-war mask. Compatibility is the default Windows renderer.

## Depot building kit

The headquarters uses a stepped command room, wraparound observation
windows and roof communications. The barracks has two accommodation
modules facing a shared path. The western barracks retains the relay
mast and solar panels. The tank factory uses a wide shutter, clerestory
and marked vehicle apron. The airport combines a low flight pad with
an offset control booth. The research center uses a glazed entrance,
asymmetric plant room and rooftop intake fans.

The models share the depot's steel, painted trim, concrete and wear
shader. Roof seams, door ribs, flashings and fan grilles give the close
view depth. Restrained faction strips leave the building profiles easy
to read at tactical zoom. The placement preview uses the same meshes.

The structure stays inside its placement footprint. Ground aprons are
paint and paving, extending from the facade to the production position
without adding collision. The H is centered on the aircraft spawn.
Preplaced barracks and legacy tank-producing headquarters use their
authored exit markers. The comparison board uses the same two fixed
orthographic zooms, view direction and building positions for both versions.

## Depot construction and dispatch motion

A concrete footing and exposed anchors mark the start of construction.
Steel frames appear at 35 percent and partial cladding at 75 percent.
The finished model replaces the site on the construction-completed tick.
The airport uses the same stages on its control booth and landing pad.

Factory shutters roll into the header when a tank spawns at the marked
point on the apron. The shutter opens over eight ticks, holds until
the closing phase at tick 22 and is closed at tick 32. An amber lamp
marks a ready queue item waiting for a clear factory exit or helipad.
Aircraft rotor speed builds during the existing two-second ascent.
Construction, shutter and rotor poses take their timing from the match
snapshot so they freeze in pause and reconstruct on load.

## Uniform detail and transitions

The blue and orange uniforms use a filtered textile weave and double
stitching in the weighted mesh's bind coordinates. Stitch lines follow
the sleeve and trouser bends. Webbing, buckles, elbow and knee pads,
and dusty boot edges give the equipment separate finishes. The shoulder
patches and helmet panels carry faction color. Tool packs with amber
trim and paired canisters identify engineers at tactical zoom.

The lead boot settles early when a squad stops in cover or under
suppression. The existing support-foot transfer carries the lead
soldiers back into the gait as they resume movement. On approach to a
repair, the welder's reach feeds the lead soldier's foot cycle. Sparks
appear on a repair pulse once the torch reaches the hull. Loading an
active repair restores the working pose from the existing order.

## Building ground finishes

Concrete skirts give the five building types a visible ground contact.
The ground-production lanes follow the same local orientation and
endpoint as their spawn markings. The concrete thresholds transition to
worn asphalt, with gravel at the shoulders. Shallow aggregate relief
and slab joints fade with pixel footprint to keep the tactical view
stable. A soft contact band darkens the immediate wall perimeter.
The same depot palette drives the terrain, cover and building pads.

The finish is visual geometry beneath the fog plane. It adds no obstacle
or saved state. A producer's associated marks follow the existing actor
visibility and are removed with the building view.

## Sprint 7.2 Desert Supply slice

The desert uses a dedicated reusable environment, layered sand and
gravel, soft-edged logistics roads, rock shelves and instanced small
props. Reference command posts use a recessed entry, contrasting
protective glass and restrained identification. Supply, power and
utility equipment use distinct bay, stack, blade and cargo silhouettes.
Meshes stay presentation-only. See the [art direction
bible](v2/24-ART-DIRECTION-BIBLE.md) for palette and scale standards.

## Sprint 7.3 Desert Supply transformation

Desert Supply uses continuous landscape silhouettes beyond the
playable area, a primary asphalt route and compacted supply tracks.
Composed material zones give field structures readable silhouettes
against warm sand. Seven installations share one material palette
while separating command, accommodation, fabrication, aviation,
research, logistics and power through their profiles and entrances.
The economy command interface uses graphite surfaces, subdued team
accents and role silhouettes. See the [visual transformation report](v2/26-VISUAL-TRANSFORMATION.md)
for the matched fixture, milestone review and remaining limits.
