# Technical Architecture — ADRs and flows

## Stack
Godot 4.6.3 .NET desktop, .NET SDK 10.0.404, xUnit, GitHub Actions and Blender/glTF. See the [toolchain setup](08-SETUP.md) for the pinned versions and install commands.

## Projects and dependencies
```text
IronDominion.Game (Godot) ───> Application ───> Simulation ───> Domain
          │                        │                 │
          └── GodotAdapters ───────┘                 └── AI (optional adapter/service)
Infrastructure ───────────────> Domain/Application interfaces
Tests ───────────────> Domain/Simulation/Application
```
No Godot namespace in Domain, Simulation or AI. Dependency inversion for navigation, line-of-sight and clocks.
The Godot startup code also references Infrastructure to load the default configuration. Domain validates the values and Infrastructure handles JSON and packaging.

## Proposed repository
```text
/game/{project.godot,Scenes/,Scripts/,Assets/,UI/}
/src/IronDominion.Domain/{Entities/,Commands/,Events/,ValueObjects/}
/src/IronDominion.Simulation/{Systems/,World/,Rules/}
/src/IronDominion.Application/{GameSession.cs,CommandScheduler.cs,Queries/}
/src/IronDominion.AI/{Strategy/,Tactics/}
/src/IronDominion.GodotAdapters/{Navigation/,Visibility/,Views/}
/src/IronDominion.Infrastructure/{Serialization/,Configuration/}
/tests/{Domain.Tests/,Simulation.Tests/,Integration.Tests/}
/docs/ and /.github/instructions/
```
The Godot project references the C# projects using relative paths. If Godot's assembly loading requires adjustment, keep adapters inside the Game project rather than introducing a circular dependency.

## Tick pipeline (20 Hz)
1. Read scheduled player/AI commands, sort deterministically, validate ownership and game state.
2. Advance path-following movement (path requests cached; avoid pathfinding every tick).
3. Update vision/line-of-sight for targeting.
4. Resolve targeting, cooldown and damage; aggregate simultaneous damage before destruction resolution.
5. Advance research and repair after combat. Advance construction while the match is still running, then advance sector capture, economy and production.
6. Resolve victory; append ordered events; publish immutable snapshot.
7. AI plans against snapshot every 40 ticks, scheduling commands for a subsequent tick.

## Adapter boundaries
`INavigationService` returns waypoint paths using immutable input; Godot NavMesh calculations run on appropriate Godot thread. Domain stores paths/waypoints as plain vectors, never Node references. `ILineOfSightService` uses map obstacle data or Godot physics queries via adapter. To preserve replay repeatability, record authoritative path responses or use a deterministic test adapter; Godot navigation is not guaranteed cross-platform deterministic.

## State and data
WorldState stores players, units, buildings, sectors, map data, tick counter, seeded PRNG state. All money is integer. Prefer explicit integer tick cooldowns. Float positions are adequate for single-player MVP but prevent claims of bitwise determinism across hardware. Static definitions in JSON, parsed and validated into immutable C# objects. RTS-018 saves a versioned match checkpoint with the configuration fingerprint, battlefield ID, tick, entities and pending commands. The current battlefield and enemy AI are deterministic. The golden replay fixture has a separate test seed.

## Performance
Pool unit visuals/projectiles, cache scene resources, avoid per-unit Node trees for individual infantry soldiers, group path requests, throttle AI, update HUD on changes. Profile with 50/100/200 units; record frame time, simulation tick duration, memory and path request count. 60 FPS at 50 units is a target on target hardware, not an SLA.

## Security and extensibility
Never execute arbitrary data files as code; validate config bounds; sanitize save paths. For future multiplayer, authoritative server and command protocol can be introduced; do not assume current single-player architecture is network-safe.

## ADR-001 Pure C# simulation
Decision: decouple gameplay from Godot. Consequence: extra adapter code; enables headless tests and balancing.

## ADR-002 Fixed tick
Decision: 20Hz authoritative simulation, rendering interpolation separately. Consequence: command latency up to one tick plus path computation.

## ADR-003 Squad entity
Decision: infantry squad is one simulation entity; members are visual instances. Consequence: simpler selection/combat; less granular casualty simulation.

## ADR-004 Simplified cover
Decision: static cover zones with infantry damage reduction. RTS-019
assigns the battlefield zones a protected direction and stores infantry
suppression as an absolute expiry tick. Combat evaluates cover per shot
and combines damage before publishing the snapshot. Movement reads the
suppression timer before following the existing route.

## ADR-005 No server in MVP
Decision: offline single-player, no Spring Boot or database service. Consequence: simpler deployment; multiplayer needs separate design.

## ADR-006 Depot and replay compatibility

The current depot is the legacy gameplay fixture for V2. Preserve
`game/Scenes/Battlefield.tscn`, its normal opening roster, production,
recon flight, Workshop tooling, and last-completed-HQ victory through
incremental changes. `tests/godot/legacy_production_smoke.gd` also
exercises a historical roster with HQ tank production. Keep both
fixtures when a later sprint introduces data-loaded scenarios.

Save envelopes currently write format 7 and accept supported legacy
formats 1–6 with a matching battlefield and configuration fingerprint.
Format 3 has a dedicated order decoder. Formats 1–4 use historical
configuration hashes. Keep the golden replay and checkpoint tests in
`GoldenMatchTests.cs` as the same-adapter determinism baseline. They
do not establish bitwise parity for Godot navigation across platforms.

Review an ADR before changing authoritative tick ordering, save or
replay compatibility, core dependencies, or the network boundary.
Sprint 1 keeps the existing contracts and configuration format.

## ADR-007 String-ID catalog with a legacy depot projection

Load authored content through Infrastructure into one immutable format-2
registry. Use case-sensitive, category-specific stable IDs, cross-reference
validation and an ordinal canonical fingerprint. Keep the runtime simulation
on its current pure C# contracts. A compatibility projection resolves weapons
and Workshop tooling and emits unit and building values in legacy enum order.
The shipped catalog is the source of those values.

The depot continues to write checkpoint format 7. Its stock configuration
hash matches the pre-migration value. Older hashes and enum wire values
remain supported. Non-default Workshop rules join the effective checkpoint
hash. The full catalog fingerprint remains available for tooling and future
content-aware formats. See the [content authoring reference](v2/17-CONTENT-AUTHORING.md).

## ADR-008 Versioned battlefields and deterministic spatial candidates

Infrastructure loads and validates immutable scenario definitions and
resolves their unit and building IDs through the shipped content registry.
`WorldFactory` builds the pure C# world and construction layout. Godot
uses the same coordinates to create terrain, colliders, directional cover,
sectors, production markers and navigation. The battlefield scene supplies
the common presentation shell. The two shipped scenarios use the same
20 Hz simulation, construction, AI, visibility and last-completed-HQ
victory. See the [scenario authoring guide](v2/18-SCENARIO-AUTHORING.md).

Keep the format-7 save schema and the stock configuration fingerprint.
New saves add a separate scenario version and fingerprint. Old envelopes
without scenario metadata remain eligible for the version-1 depot.
The depot definition retains the historical HQ exits and pre-factory
roster for restores. `GoldenMatchTests` remains the replay compatibility
fixture, with complementary Godot checks for the authored depot and
historical saves.

Combat uses a derived uniform grid for automatic target candidates. Cells
use floor division and results sort by ascending entity ID. The existing
range, ownership, priority and line-of-sight checks still decide actual
targets. The grid updates from authoritative positions, removes casualties
and rebuilds after load. It carries no persistent state. Observation and
pathfinding retain their existing queries. The benchmark and seeded grid
parity tests describe the basis for the 16-meter default.

## ADR-009 Opt-in weapon profiles and scheduled impacts

Content format 3 projects its ordered weapon slots, armor matrix and
producer IDs through the existing registry and kind adapter. The two
new unit kinds extend the current enum by appending values. Existing
format-2 content keeps its original projection, neutral armor and
single instant weapon behavior. The Golden Match applies to that
profile. Both profiles share movement, health, suppression and
simultaneous damage finalization.

At 20 Hz the weapon system dequeues due impacts in impact tick, shooter
ID and slot order. It then acquires and fires in attacker ID and slot
order using the uniform grid and exact eligibility checks. Damage from
both phases resolves together by target ID. Pending projectiles store
their launch and impact ticks, shooter, original target, weapon ID,
origin and aim. Per-weapon ready ticks and pending projectiles are
validated on restore. The uniform grid remains derived state.

Legacy runs still write format 7 and can read the supported historical
formats. Format 8 binds advanced saves to the authored combat
fingerprint in addition to the scenario and effective configuration.
Advanced and legacy modes have separate slots and cannot open one
another's saves. This keeps the original game and format-7 restore
path available alongside format 8.

Godot consumes launch and impact events for animation, particles and
existing positional audio. It gates launches by actor visibility and
impacts by current line of sight. Loading restores damage scheduling
without replaying historical muzzle flashes and audio.

## ADR-010 Formation routing and format 9

Enable formations in normal advanced-combat matches. Keep the unflagged
legacy profile and historical benchmark workloads on their existing
movement rules. Validate movement profiles as versioned catalog data
keyed by stable unit ID. A separate movement fingerprint lets advanced
format-8 saves keep their original combat fingerprint and migrate into
format 9 with their routes and empty formation state.

Validate ownership once for the entire command, then plan and reserve
destinations per actor. Route admission can be deferred to a subsequent
tick. Preferring a newer command cancels the older pending request for
that actor before it can replace the current route. Aging and rotating
ties resolve local ground right-of-way. The spatial indexes and
navigation geometry derive from saved entities, routes and construction
state. Godot supplies navigation geometry and presents orders and
outcomes. The authoritative simulation owns positions and formation state.

See the [movement authoring guide](v2/19-MOVEMENT-AUTHORING.md) for controls
and the tested corridor limits.

## ADR-011 Economic profile and physical supply accounting

Select Desert Supply through the explicit economy profile. It extends
the advanced content and movement configuration while retaining the
historical profiles and saves. Format 10 binds scenario, combat,
movement and economic fingerprints and carries the resource ledger,
truck phase and cargo, survey memory, construction assignment, and
fractional production/research state. Power and spatial caches derive
from the restored world.

Each tick processes validated commands and movement, then combat.
Builder assignment and on-site work follow combat. Power is recomputed
from living completed buildings before production and research advance.
Logistics releases dead actors' reservations and may deposit cargo only
through PlayerEconomy. The existing victory and order sequence rules
still apply. The AI uses the same commands, surveyed resources, and
observations as the player. Its economic decisions derive from the saved
world and queues.

See the [economy authoring guide](v2/20-ECONOMY-AUTHORING.md) for recovery
and accounting rules.

## ADR-012 Tactical HUD and economic production dispatch

**Decision.** Build the tactical map from PlayerObservation, the
existing terrain fog mask and public scenario geometry. The map uses a
single Godot Control, an aspect-preserving pure C# projection and a
5 Hz marker refresh. A lost hostile contact is removed between refreshes.
Resource hover uses the visibility mask. The map consumes pointer events
and sends standard contextual commands. The selection and alert state is
presentation state; player settings use the Godot user settings file.

**Authoritative state.** Economic checkpoints write version 11. Formats
7–9 keep their original profiles and bytes. Format 10 retains its content
fingerprint. It assigns old queue entries deterministic negative IDs
on restore. New entries use the originating player's command sequence
as a positive ID. The producer ID scopes cancellation. A pending order
refunds 100%. Cancelling the queue head refunds half rounded down,
including when power or an occupied exit stalls the head. Refund
arithmetic rejects overflow. Commands apply in player/sequence order
before combat. If a producer dies later in the same tick, its remaining
orders and rally are lost. A cancellation issued after a producer has
died is rejected.

Rally placement validates map bounds, exit clearance and ground
walkability. Spawn and training progress are unchanged. A successful
spawn can claim a nearby formation slot and request a route within the
existing per-tick movement budget. For a blocked or exhausted budget
the unit remains at the exit and the HUD gives feedback. The player can
order it to move or change the rally. Rally never reserves a route for a
unit that has not spawned. Building rotation uses the existing
BuildingPlacement and rotated footprint/exit paths. No new angle state
is needed.

**Alternatives.** Per-marker scene nodes and a second fog system would
add state and duplication. Global queue indexes would become invalid
when a previous order completes. A separate deferred rally queue would
need ownership, replacement and save/load rules. The first version uses
the existing bounded formation search and explicit failure feedback.

## ADR-013 Directional passages and bounded route retries

The navigation adapter derives candidate passages from opposing,
axis-aligned walkable faces. It publishes their overlap and width to
the simulation, including changes caused by construction. The existing
adapter still supplies routes and exact traversal checks. At an
opposing crossing that is too narrow for two actor diameters, the
movement coordinator reserves a direction, admits up to four actors
and stages the other actors in lateral queues outside the mouths. A
batch drains before the other queued direction is admitted. The same
swept-radius collision tests apply to passage steering as to ordinary
movement. Actors already inside finish clearing before a stop or a new
route can take effect there. A destroyed actor is removed immediately.
The active leases and waiter destinations persist. Authored mouths
need unobstructed space to form a queue and let traffic clear. The
policy has no special lane semantics on non-rectangular passages.

Focused attacks in the formation profiles scan a stable angular fan
on three bands per compatible weapon. The simulation keeps the
existing domain, min/max range, line-of-sight and visibility tests.
Each search probes at most five routes per actor per tick under the
shared formation budget. A saved cursor continues a deferred search.
The cursor restarts after the visible aim moves at least 1.5 m. A
search ends when candidates are exhausted or after 80 ticks. Failed
deferred searches emit an explicit event. An economic commander
remembers a focus attempt until the target changes or either actor
moves far enough to justify trying again.

After a successful spawn, a rally that cannot obtain a path enters a
bounded dispatch queue. Budget exhaustion retries on the next tick.
A temporarily unavailable route retries at ten-tick intervals. The
request expires after 100 ticks and tries to clear the exit once using
the same planner, with up to ten more ticks for budget deferral.
Expiry reports the missed rally. Hold, replacement orders, explicit
rally removal and destruction invalidate affected pending requests.
A moving unit that already received its route keeps that route after
its producer is lost.

Economic construction also reserves active builder work positions.
A placement that would cover one is rejected before spending
credits. If an older layout or congestion blocks an assigned work
route, the builder tries another interaction face after 60 blocked
ticks or when a stopped builder cannot route back to its assignment.
The original site keeps its paid cost and completed work.

Format 12 writes this state for formation and economy matches. It
uses the existing movement or economy fingerprint as appropriate.
Formats 8–11 resume with empty passage and route-retry state.
The legacy profile retains format 7 and its original combat and
movement rules. Patrol and shift-queued waypoints remain deferred
because their order and replacement semantics would extend the same
checkpoint and movement paths under stabilization.

## ADR-014 Renderer profiles and reusable reference art

Compatibility remains the project and Windows launcher default. A
Vulkan-capable player can launch the same project in Forward+ with
High. This choice happens at process start. A persisted preset controls
shadow distance and splits, terrain-instance counts, mesh LOD thresholds,
antialiasing and effect density. Presets do not select maps or profiles.
Display and graphics preferences live in `user://graphics.cfg`,
separate from match saves and interface preferences.

Keep the existing fixed-tick snapshot and event boundary. Infantry
shares its rig and bind-space materials across LODs. Articulated tank
parts share an atlas and swap independently of their pivots. The
visual registry maps stable content IDs to optional resources and
provides fallback geometry. The asset manifest records original
provenance and the Blender exporter emits reviewable text meshes and
an optional GLB preview. Use the same authoritative construction
footprints and visibility for every renderer. Decoration uses
non-colliding, spatially batched MultiMesh surfaces. Firing effects
retain the existing fog gating and bounded batches.

For an orthographic camera, projected size depends on camera zoom.
Select render tiers from that zoom and the preset at bounded
intervals. Preserve actor nodes, colliders, animation poses and
muzzle sockets through swaps. No content or scenario fingerprint
change, new checkpoint format or simulation dependency is required.
See the [pipeline](v2/25-ASSET-PRODUCTION-PIPELINE.md).
