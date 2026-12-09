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
