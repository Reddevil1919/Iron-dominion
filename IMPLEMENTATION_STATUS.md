# Implementation status

## V2 Sprint 7.4B — optional M1 Abrams trial

From main 429d20c. [Install and review](docs/v2/29-ABRAMS.md).
The supplied GLB was reconstructed from two CRC-checked ZIPs and its
declared length and attribution verified. The local Blender converter
extracts six maps and splits the vehicle into hull, turret, gun and belts.
Use --abrams after local installation. The default model stays available.
Generated assets are outside Git. No simulation or save changes.

Linux Release build clean, 308 xUnit tests and 33 standard Godot 4.6.3
.NET scenarios passed. The first suite invocation selected the system
4.7.2 editor and stopped at the version check. Reran with GODOT_BIN set.
Ten ObjectDB exit warnings in the standard suite. The fresh duel ended
at tick 8219. Two additional --abrams movement and combat scenarios passed
(including LOD, recoil and aim), with an ObjectDB warning on movement exit.
Reviewed matched depot close, tactical, movement and firing captures in
software Compatibility. The firing camera follows the muzzle flash.

No Windows build or physical GPU test in this trial. Rigid wheels, simulated
tread shading and third-party provenance limitations remain. Human visual
acceptance and G1 are pending.

## V2 Sprint 7.4A — vehicle workshop

From main 429d20c. [Reproduction and review](docs/v2/27-VEHICLE-WORKSHOP.md)
and [eight Abrams candidates](docs/v2/28-ABRAMS-REVIEW.md). Six repository
skills and a temporary articulated desert GLB extend the original tank pipeline.
No change to runtime assets, simulation, navigation, saves or scenario data.

Verified Linux Release build (zero warnings/errors), 308 xUnit tests and all
33 scenarios in scripts/validate-godot.sh. Fresh duel ended in defeat at
tick 8219. Four ObjectDB exit warnings remain. The review script also passed
headless pivot, finish and scale checks and rendered three repeatable 1280×720
views via Mesa llvmpipe. Blender 4.3.2 and Godot 4.6.3 .NET both counted
20,344 triangles. No hardware GPU or Windows measurements.

Third-party files require authenticated acquisition and provenance review.
Texture dimensions and in-engine compatibility of the candidates remain
unverified. The untextured review variant is separate from gameplay.
Human model selection, visual acceptance and G1 remain open.

## V2 Sprint 7.3 — visual transformation

Started from merged main at `1ae38af`. Desert Supply has a continuous
desert basin beyond the playable rectangle, a weathered asphalt route,
compacted logistics tracks, distant ridges and a feathered outer fog
mask. A shared military kit gives all seven installations distinct
silhouettes. The builder, supply truck, air defense and scout helicopter
use new visual meshes. Tank and infantry finishes, contact shadows,
selection markers and reference combat effects have been refined.
The active-economy profile uses a graphite command dock, integrated
status strip and minimap, contextual production and a construction grid.
The legacy depot retains its panel placement with the shared styling.

The terrain and kit changes are presentation-only. Scenario data, map
bounds, navigation, production, the 20 Hz simulation and checkpoint
formats 7–12 use the existing contracts.
[Visual review and capture fixture](docs/v2/26-VISUAL-TRANSFORMATION.md) ·
[Asset provenance](assets/ASSET_MANIFEST.md) ·
[Architecture](docs/03-ARCHITECTURE.md#adr-014-renderer-profiles-and-reusable-reference-art)

| Check | Observed result |
| --- | --- |
| Release build | Godot 4.6.3 .NET and .NET SDK 10.0.404. Zero warnings and errors. |
| xUnit | 308 passed. The Golden Match still ends at tick `855` with digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| Godot headless | All 33 scenarios passed. The fresh Desert Supply AI duel ended in defeat at tick `8219` with no reported command rejections. Both opposing-flow fixtures cleared 20/20 actors, and the constrained logistics route delivered 600 credits with zero loss. The existing intermittent ObjectDB shutdown warning still appears. |
| Art integration | The smoke test checked all seven building footprints, all four support meshes and the absence of decorative gameplay colliders. The developed fixture used normal save/load, construction preview, the production UI and a truck carrying 100 credits. |
| Visual review | Four in-development milestones and 14 matched 1080p pairs were rendered in Compatibility and inspected. The developed-base, perimeter and tactical HUD views show the largest changes. The tank and infantry remain targeted refinements. |
| Windows package | Built from `3e1a642c25657f7e3c57857068b8d4cfcd4aacc2`. Verified extraction, x86-64 PE32+ executable, Godot 4.6.3, bundled .NET 10.0.15, packed art, provenance and both launchers. The full and split transfers matched SHA-256 `7b9a2ebedcc92acc0aea1dfdd35e527b777073df7401704d9ba7319ef1038374` from the cloud service. |
| GitHub Actions | The account billing lock prevented the jobs from starting. Local validation used the existing repository scripts. |

Three headless 400-actor runs matched the previous path and combat
counters. The median simulation p95 was 6.539 ms and p99 was
15.024 ms across 80 measured ticks each.

The captured renderer was Mesa llvmpipe. Forward+ was requested
separately, reported missing `VK_KHR_surface` and switched to OpenGL.
Forward+ visual review, the physical GPU performance target, and native
Windows execution remain open. The graphics pass has original
silhouette portraits and retains the existing infantry animation rig
and effects architecture. Human artistic approval and G1 both remain
pending. [Render counters and Windows benchmark instructions](docs/09-PERFORMANCE.md#sprint-73-matched-render-counters)

## V2 Sprint 7.2 — graphics foundation

Started from main at `5ea1d1c`. Desert Supply uses a dedicated
sun and atmosphere, world-space compacted roads, stratified rock,
instanced small props and improved stockpiles and utility assets.
The playable economy profile uses the reference tank, rifle and HQ
through the existing actor, selection, visibility and construction
paths. This pass changes presentation only. Stock scenario and
content hashes and checkpoint formats 7–12 are retained.
[Graphics audit](docs/v2/23-GRAPHICS-AUDIT.md) ·
[Art direction](docs/v2/24-ART-DIRECTION-BIBLE.md) ·
[Asset pipeline](docs/v2/25-ASSET-PRODUCTION-PIPELINE.md) ·
[Manifest](assets/ASSET_MANIFEST.md)

The Low, Medium and High presets manage LOD, shadows, effects,
scenery density and anti-aliasing. The pause menu also saves
fullscreen and VSync independently of match saves. The Windows
Compatibility launcher is the verified default. High can be paired
with the separate Forward+ launcher on a supported Vulkan system.
The local Forward+ probe fell back to Compatibility because
`VK_KHR_surface` was unavailable.
[ADR-014](docs/03-ARCHITECTURE.md#adr-014-renderer-profiles-and-reusable-reference-art)

| Check | Result |
| --- | --- |
| Release build | Godot 4.6.3 .NET and .NET SDK 10.0.404. Zero warnings and errors. |
| xUnit | All 308 cases passed. The legacy result retains tick `855` and digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| Godot headless | All 33 scenarios passed, including the fresh Desert Supply duel at tick `8219`, the original opposing infantry and truck routes, construction orientation, fog-gated effects and save/load. Godot still reports its intermittent ObjectDB warning on shutdown in some headless scenarios. |
| Economy replay matrix | All ten fresh matches completed across five openings. Their outcome, telemetry and save/load reports matched the Sprint 7.1 JSON files byte for byte. |
| Blender and glTF | Blender 4.3.2 regenerated the checked-in OBJ and SVG files byte for byte. Godot imported and instantiated the GLB review asset with named mounts and a picking-reference node. |
| Graphics smoke | Verified positive asset fallback, rig binds, visual tiers, footprint and graphics settings after restart. The existing cover test caught a planted-foot regression during development. Cadence reduction now applies only to far, stationary squads without active pose transitions. |
| Before and after | Real 1280×720 Compatibility screenshots on Mesa llvmpipe. Base, HQ, infantry and wide capture use Desert Supply. Tank, mixed movement and live firing use the depot. |
| Windows x64 ZIP | Exported from `dcab32361cb02a19b9e1661cef2a56af50d1ec69`. Complete extraction, PE32+ x86-64 executable, Godot 4.6.3, .NET 10.0.15, packed art, attribution and both launchers verified. Full and split transfer hashes matched `7d1de703cbfc4ba4c82484099983c5a811cc994536b794643f01ef0ce4ce00c3`. |
| GitHub Actions | A billing lock prevented [build](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48854873776), [Godot](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48854873687), and [Windows](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48854873663) jobs from starting. |

All 15 headless benchmark runs matched Sprint 7.1 path, shot, damage
and spatial-candidate counts. At 400 actors over 80 measured ticks,
the median simulation p95 was 7.374 ms and p99 was 16.957 ms. These
are shared-host CPU measurements. [CPU comparison](docs/09-PERFORMANCE.md#sprint-72-headless-cpu-comparison)

This is a reference art pass. Full faction and map production remain
scheduled for later sprints. Rifle animation remains procedural, road
wheels remain baked and track belts are animated. The HQ uses the
existing ruined-state treatment and new damage smoke. The terrain work
covers the existing playable landscape and keeps a visibly bounded map.
Human visual review, native Windows execution, physical GPU targets and
G1 acceptance remain pending. [Benchmark procedure](docs/09-PERFORMANCE.md#sprint-72-graphical-measurement-on-windows) ·
[G1 playtest form](docs/v2/21-G1-CORE-GAMEPLAY-PLAYTEST.md)

## V2 Sprint 7.1 — core gameplay stabilization

Started from main at `d5544096520e6f6f672a465a51a8e76f9b9ceee1`.
A directional reservation admits bounded batches, stages opposing
traffic outside narrow passages, and keeps clearance and unit
separation active. Format 12 preserves reservations, queued actors,
firing search cursors, and deferred rallies. Formats 7–11 still load.
The legacy profile continues to write format 7.
[ADR-013](docs/03-ARCHITECTURE.md#adr-013-directional-passages-and-bounded-route-retries)

Both 20-actor narrow-corridor fixtures completed. Four trucks delivered
all 600 credits through the opposing supply routes with no loss.
Restored positions and transactions matched. The same diagnostic
verified Stop, route replacement and destruction during an admission.
[Traffic and G1 validation](docs/v2/22-G1-STABILIZATION-REPORT.md)

Focused attack orders try alternate firing bands under the shared
path budget. The economic commander avoids reissuing the same
stationary focus. Rally dispatch survives a busy budget or a temporary
route failure and yields to a newer order. Builder work positions
stay clear of new sites, and older blocked assignments can use a
different construction face. Patrol and queued waypoints remain
deferred.

| Verification | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln -c Release --no-restore` | Passed with zero warnings and errors on Debian 13 x64 with .NET SDK 10.0.404. |
| `dotnet test IronDominion.sln -c Release --no-build` | All 308 tests passed, including format compatibility, deferred searches and rallies, builder access protection and recovery. |
| `scripts/validate-godot.sh` | All 32 headless scenarios passed on Godot 4.6.3 .NET. The standard fresh Desert Supply duel ended at tick 8219 with zero immediate command rejections. |
| Legacy Golden Match | Tick `855`, digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| GitHub Actions | Account billing lock prevented the [.NET](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48802395178), [Godot](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48802395141) and [Windows](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48802395121) jobs from starting. |

Ten fresh Desert Supply matches across five openings completed in
4:28–12:38 of simulation time. All ten retained identical authoritative
state across save/load. The matrix recorded zero immediate command
rejections and 195 accepted attack searches that later reported no
reachable firing position. Up to two individual routes remained
blocked when a match ended. [Match data](docs/v2/22-G1-STABILIZATION-REPORT.md#measured-godot-matches)

Three benchmark samples per workload reproduced the Sprint 7 path,
combat and delivery counts. Shared-cloud 400-actor median p95 was
7.987 ms over the same 80-tick window, with a 14.353 ms median p99.
[Benchmark comparison](docs/09-PERFORMANCE.md#sprint-71-measured-stabilization-workloads)

The verified Windows x64 archive came from
`4a868213b7700ad69f5f9653e6debd739b625179`. The executable is
PE32+ x86-64. The archive includes Godot 4.6.3 .NET, the .NET 10.0.15
win-x64 runtime, and the Desert Supply launcher. The archive, full HTTP
download and joined split files matched SHA-256
`f1f7d790d06f577d8b55bf2d4b70466a57bbfe357648ddc19702c1b36e1e44ed`.

G1 remains pending a human match and scored feedback. Native Windows
execution and physical GPU measurements remain unverified.
[Playtest checklist and evaluation form](docs/v2/21-G1-CORE-GAMEPLAY-PLAYTEST.md)

## V2 Sprint 7 — tactical HUD and core gameplay gate

Sprint 7 targets main at `8540829654ff9e0e6b3b1d6792af36db58d42bca`.
The tactical map uses filtered contacts, ground fog, scenario terrain,
selection, rallies and alerts. It accepts contextual orders and camera
panning. Match setup selects the scenario, profile and its save slot.
Desert Supply adds the economic command panel, queue cancellation,
rallies, and separate UI preferences. Existing rotation geometry
controls previews, builder approach, footprints and production exits.
[UI controls](docs/v2/10-UI-UX-DESIGN.md#sprint-7-controls)

Format 11 adds economic queue IDs, rally positions and pending
management orders. Formats 7–10 continue to load in their original
profiles. A legacy match continues to write its original save format.
[ADR-012](docs/03-ARCHITECTURE.md#adr-012-tactical-hud-and-economic-production-dispatch)

| Verification | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln -c Release --no-restore` | Passed with zero warnings and errors on Debian 13 x86-64, .NET SDK 10.0.404. |
| `dotnet test IronDominion.sln -c Release --no-build` | All 300 xUnit cases passed, including format-10 migration, duplicate refunds, same-tick producer destruction, exit and rally after restore, and minimap coordinate transforms. |
| Golden Match | Tick `855` and original digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| `scripts/validate-godot.sh` | Headless import and launch passed with all 32 scenarios on Godot 4.6.3 .NET. Tactical HUD checks cover map panning and commands, hidden contacts, alert focus, queue and rally UI, settings, and layout at all four requested resolutions. Existing intermittent shutdown warnings remain. |
| GitHub Actions | Billing lock blocked the [.NET](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48667559390), [Godot](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48667559481) and [Windows](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48667559425) jobs before execution. |
| Windows x64 archive | Exported from `29e79205276124c1004cee8c91a0d4ac853b98fa`. Godot 4.6.3 .NET, included .NET 10.0.15 runtime. ZIP and reconstructed split download passed integrity checks. SHA-256 `8458f54a5c13080ec015f912a679a4a400d7390fe119bfecf095bb1abc00d4ef`. |

A fresh Godot Desert Supply duel ended in local defeat at tick 6,597
(5 min 29.85 s of simulation) with 52 unreachable firing position
rejections. Two fresh fixed-step xUnit fixtures, using the straight
navigation test adapter, reached victory at ticks 6,192 and 5,284
with one active commander in the shorter match and two in the longer.
There were zero command rejections in those fixtures. The first full
Godot duel exposed a kneel-to-gait interpolation exception. A
presentation-only change normalizes the animation rotations.

Three repeats of each compatibility, logistics and HUD workload
completed. The 400-actor legacy median p95 was 7.31 ms over the
80-tick window, with p99 samples from 12.90 to 17.81 ms. The corrected
200-actor UI workload kept construction active for all 120 measured
ticks and measured minimap CPU p95 between 0.42 and 0.60 ms.
[Measured results and Windows benchmark commands](docs/09-PERFORMANCE.md#v2-026-sprint-7-core-gameplay-measurement)

Issue #60 remains open. In 70 simulation seconds only 1 of 20 infantry
crossed the opposing 2.5 m corridor and 2 of 20 trucks crossed a 4.8 m
corridor. Restoring during replan reproduced the same positions.
The open-route logistics fixtures verify accounting and ordinary dock
contention. They do not prove single-lane clearance.
[Traffic diagnostic and performance reproduction](docs/09-PERFORMANCE.md#v2-026-sprint-7-core-gameplay-measurement)

Patrol and queued waypoints remain deferred. Rally can fail when
no nearby route is available or the path budget is spent, in which
case the spawned actor stays at the exit and the HUD reports it.
Native Windows, physical GPU performance and the human review remain
unverified. The G1 gate remains open because human playtesting is
pending and issue #60 still blocks opposing narrow traffic.
[Windows playtest checklist and score sheet](docs/v2/21-G1-CORE-GAMEPLAY-PLAYTEST.md)

## V2 Sprint 6 — economy, logistics and base development

Sprint 6 started from main at `573bd26880bc01523e0bd231b947e999a95771ff`.
V2-019 through V2-022 add finite stockpiles, Supply Trucks, Supply
Centers, Power Plants, and Construction Bulldozers. Launch Desert
Supply with `-- --profile economy`. The economy includes the existing
advanced combat and formations and uses its own format-10 save slot.
The legacy and combat profiles retain format-7 through format-9
compatibility. [Rules and Windows playtest](docs/v2/20-ECONOMY-AUTHORING.md)

The player and AI use the same commands. Finite reserves are debited
only when loading completes, and successful unloads credit the owning
player. Power deficits halve research and production work. HQ builder
recovery and construction stay at full speed. A replacement builder
resumes the reserved work. [ADR-011](docs/03-ARCHITECTURE.md#adr-011-economic-profile-and-physical-supply-accounting)

| Verification | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln -c Release --no-restore` | Passed with zero warnings and errors. |
| `dotnet test IronDominion.sln -c Release --no-build` | All 291 xUnit cases passed, including all seven logistics phases across save/load, conservation, invalid transfers, brownouts, builder replacement, and AI recovery. |
| Golden Match | Final tick `855` and original digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| `scripts/validate-godot.sh` | All 29 headless scenarios passed. Desert Supply exercises brownout and power recovery, cargo after load, two trucks sharing finite stock, depletion and reassignment, depot and truck destruction, replacement-builder construction, a scripted victory, and active opponent logistics and unit production. Existing intermittent Godot shutdown warnings remain. |
| GitHub Actions | An account billing lock prevented the [.NET](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48611628272), [Godot](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48611628230) and [Windows](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48611628234) jobs from starting. |

Legacy and advanced workload counters matched Sprint 5. The 400-actor
headless tail latency and the 10-, 20- and 50-truck simulation results
are in the [performance report](docs/09-PERFORMANCE.md#v2-022-sprint-6-economy-and-logistics-comparison).

Single-lane opposing flows remain a limitation and are tracked in
[issue #60](https://github.com/Reddevil1919/Iron-dominion/issues/60).
The game uses one reservation at each loading or unloading point.
The scripted economy victory uses a controlled late-match checkpoint.
Native Windows, physical GPU performance, and a human playthrough
remain unverified.

## V2 Sprint 5 — advanced movement and formations

Sprint 5 started from main at `4aba94bde696b6b7c9bb8e58c605768c39b6f4e3`.
V2-016 through V2-018 add five centered formations, authored movement
radii, separate ground and air planning, partial order outcomes,
destination reservations, local separation, and bounded route recovery.
The existing `-- --advanced-combat` launch enables the features in
normal matches. [Controls and Windows playtest instructions](docs/v2/19-MOVEMENT-AUTHORING.md)

Legacy format 7 still loads in the original profile. Advanced format 8
loads in the same advanced slot and retains its routes. A new save
writes format 9 with pending formation requests, reservations and
congestion state. [ADR-010](docs/03-ARCHITECTURE.md#adr-010-formation-routing-and-format-9)

| Verification | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln -c Release --no-restore` | Passed with zero warnings and errors. |
| `dotnet test IronDominion.sln -c Release --no-build` | 269 xUnit cases passed. New tests cover formation geometry, partial orders, ownership, boundary fallback, budgeting, destruction, obstacles, focus and engineer repair, and checkpoint migration. |
| Golden Match | Final tick `855` and original digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| `scripts/validate-godot.sh` | Debug build, headless import and launch, and all 27 scenarios passed. The new group scenario checks the five formations, mixed infantry and armor, a map-edge destination, a blocked ground slot with accepted air movement, route obstruction by construction, Attack Move resumption, a formation save/load, and two controlled corridor workloads. The opposing-flow fixture also replays a congestion checkpoint. The existing intermittent Godot shutdown warning remains. |
| GitHub Actions | An account billing lock prevented the [.NET](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48534809546), [Godot](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48534809730) and [Windows](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48534809695) jobs from starting. |

All 20 actors completed the one-way corridor in 18.0 simulation seconds
and the wider opposing-flow fixture in 15.5 seconds, with zero actors
stuck at completion. An exploratory opposing-flow run in the narrower
2.5 m walkable corridor stalled. Single-lane opposing groups can require
player staging. The 24-query budget applies to formation planning and
recovery. Existing combat and production queries retain their schedules.

The separate movement benchmark completed 100% of the 20-, 50-, 100-,
and 200-actor workloads. The legacy and advanced-combat workload counts
matched Sprint 4 on the shared cloud runner. Native Windows,
physical GPU performance, and human playtesting remain unverified.
[Benchmark comparison and corridor geometry](docs/09-PERFORMANCE.md#v2-018-sprint-5-movement-comparison)

## V2 Sprint 4 — advanced combat

Sprint 4 started from main at `7495c3b2714d4d174b7eac3a047542fc814f57a0`.
V2-012 through V2-015 add a versioned armor matrix, independent weapon
slots, explicit target domains, and scheduled projectile and splash
damage. Launch with `-- --advanced-combat` to play the opt-in profile on
Desert Outpost. It includes the barracks' Anti-Tank Squad, the factory's
Mobile Air Defense, the two-weapon tank and AI counters based on visible
contacts. [Rules, balance, and play instructions](docs/v2/05-COMBAT-SYSTEM.md#sprint-4-advanced-combat)

The default profile retains the depot roster and format-7 save behavior.
Advanced saves use format 8 and separate slots, with the combat catalog
fingerprint, weapon cooldowns and in-flight projectiles. Scheduled
impacts resume after loading. Godot does not recreate a cosmetic flight
that started before the save. [ADR-009](docs/03-ARCHITECTURE.md#adr-009-opt-in-weapon-profiles-and-scheduled-impacts)

| Verification | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln -c Release --no-restore` | Passed with zero warnings and errors. |
| `dotnet test IronDominion.sln -c Release --no-build` | 251 xUnit tests passed. Coverage includes invalid references, armor and rounding, targeting domains, cooldowns, range, cover, suppression, simultaneous destruction, splash, pending impacts, production and AI. Sprint 3 spatial parity tests still pass. |
| Golden Match | Final tick `855`, digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| `scripts/validate-godot.sh` | Debug build, headless import and launch, and all 26 scenarios passed. The advanced scenario verifies both real production and movement flows, three controlled counters, aircraft immunity to ground-only weapons, dual tank weapons, and one damage application across an in-flight save/load. The historical format-7 depot fixture loaded. Existing intermittent shutdown warnings remain. |
| GitHub Actions | An account billing lock prevented the [.NET](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48499527005), [Godot](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48499526970) and [Windows](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48499527040) jobs from starting. |

The local checks used .NET SDK 10.0.404 and Godot 4.6.3 .NET on Debian
13 x86-64. Native Windows, physical GPU performance, graphical quality,
and human playtesting remain unverified. See the
[benchmark comparison](docs/09-PERFORMANCE.md#v2-015-sprint-4-combat-comparison).

## V2 Sprint 3 — maps and spatial index

Sprint 3 started from main at `33eb59e01492cc55381548169f26be791755fa61`.
V2-008 loads immutable schema-1 scenarios through the Sprint 2 content
registry and constructs the simulation world and Godot geometry from
the same validated data. V2-009 migrates the 128 × 128 m Logistics Depot,
still the default. V2-010 adds the 256 × 256 m Desert Outpost and five
contested sectors. Select it with `-- --scenario desert_outpost`.
V2-011 indexes automatic combat candidates in a deterministic uniform
grid. Exact range, ownership and line-of-sight checks still apply.
The grid rebuilds from authoritative state after load.

Format 7 and the stock configuration hash are unchanged. New saves
include a map version and fingerprint, with separate slots for each map.
The version-1 depot accepts older saves without scenario metadata and
retains the historical HQ production exits and pre-factory roster.

| Verification | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln -c Release --no-restore` and `dotnet test IronDominion.sln -c Release --no-build` | Zero compiler warnings or errors. All 234 tests passed. The new tests cover scenario geometry and validation, save identity and legacy compatibility, and seeded spatial queries against brute force. |
| Golden Match | Tick `855`, digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. |
| `scripts/validate-godot.sh` | Debug build, headless editor import, default launch and 25 scenarios passed. Desert Outpost covers both navigation detours, tank movement, fog, active AI, completed and restored construction, the map save slot, combat victory and restart. The historical Sprint 1 format-7 fixture loaded. The existing intermittent shutdown warnings remain. |
| Scenario argument | An unknown ID returned exit code 1 and listed both supported maps. |
| GitHub Actions | The account billing lock prevented the [.NET job](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48406874055), [Godot job](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48406874271) and [Windows job](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48406873940) from starting. |

The local checks ran on Debian 13 x86-64 with .NET SDK 10.0.404, runtime
10.0.15 and Godot 4.6.3 .NET. Native Windows, physical GPU performance,
graphical quality and a human playthrough remain unverified. The
[benchmark comparison](docs/09-PERFORMANCE.md#v2-011-sprint-3-spatial-index-comparison)
includes tick percentiles, counters, memory and the cell-size measurement.
The full 400-actor run timed out at 180 seconds. The 80-tick comparison completed.
See [ADR-008](docs/03-ARCHITECTURE.md#adr-008-versioned-battlefields-and-deterministic-spatial-candidates)
and the [scenario authoring guide](docs/v2/18-SCENARIO-AUTHORING.md).

## V2 Sprint 2 — verification on 9 December 2026

Sprint 2 started from main at `cb000b5a88638ec41d08d45b4a6b398996e60c4c`.
V2-005 introduces the immutable format-2 registry, ID and reference
validation, stable ordering and the canonical catalog SHA-256.
V2-006 projects the only shipped catalog into the existing enum-based
depot, resolving weapon values and Workshop tooling from registry data.
The four units, five buildings, two mirrored sides and their original
balance remain in use. [ADR-007](docs/03-ARCHITECTURE.md#adr-007-string-id-catalog-with-a-legacy-depot-projection)
and the [content authoring guide](docs/v2/17-CONTENT-AUTHORING.md) describe
the format and extension points.

### V2-007 Test execution

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` | Passed with SDK 10.0.404 and runtime 10.0.15 on Debian 13 x86-64. |
| `dotnet build IronDominion.sln -c Release --no-restore` | Passed with zero warnings and errors. |
| `dotnet test IronDominion.sln -c Release --no-build` | All 216 tests passed. Coverage includes invalid catalog input, ID mapping, ordering, both fingerprints, and the Workshop effect before and after restore. |
| Golden match and replays | The fixture still ends at tick 855 with the expected digest `9E9B435E33DA9A41E2506F26CD8D0325A135B2BF0771F849B13E916BD95092C4`. Save/load and replay ordering tests pass. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the depot headlessly. All 24 scenarios passed, including loading the original Sprint 1 format-7 depot save and restoring the legacy production roster. The existing intermittent audio exit warning remains. |
| [GitHub Actions](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48401483796) | The account billing lock prevented all three jobs from starting. |

The stock depot still writes format 7 with its original configuration hash.
Non-default Workshop rules contribute to checkpoint compatibility.
Native Windows launch, a human playthrough and physical GPU measurements
remain unverified. The runner exposed no physical GPU graphics device.

### Sprint 1 benchmark comparison

The Linux headless Debug runs used the same fixed-step profile, start
camera, actor counts and measured tick windows as Sprint 1. FPS is null.
The values below are sampled simulation timings and process memory from a
shared cloud runner. They do not establish a hardware performance trend.

| Actors | Measured ticks | Tick p95/p99 ms, S1 → S2 | Peak working set MiB, S1 → S2 |
| ---: | ---: | --- | --- |
| 50 | 600 | 0.82 / 1.53 → 0.80 / 1.14 | 482.2 → 488.7 |
| 100 | 600 | 1.68 / 3.65 → 1.16 / 1.68 | 494.8 → 506.4 |
| 200 | 600 | 10.52 / 39.06 → 4.33 / 6.10 | 512.6 → 519.5 |
| 400 | 80 | 34.72 / 53.43 → 13.97 / 31.85 | 528.0 → 535.1 |

Accepted and rejected moves, path requests and fired shots matched at all four sizes.
Sprint 1 timed out before completing the full 400-actor window.
Sprint 2 repeated the available 80-tick 400-actor profile.
The [Windows benchmark runbook](docs/09-PERFORMANCE.md#v2-002-windows-physical-gpu-baseline) remains applicable.

## V2 Sprint 1 — verification on 9 December 2026

The clean starting point was `bfb7cf16a78780eef1e8e62ee93fd05b5d195eed`
after the V2 design merge. This sprint covers V2-001 through V2-004.

### V2-001 Runtime and automated test baseline

The runner used Debian 13.6 x86-64, three visible logical CPUs on an
Intel Xeon Platinum 8573C and 9.7 GiB of visible RAM. It had .NET SDK
10.0.404, .NET runtime 10.0.15 and Godot
`4.6.3.stable.mono.official.7d41c59c4`. The runner exposed no hardware
graphics device and had no native Windows runtime.

Both the clean baseline and the Sprint 1 code passed
`dotnet restore IronDominion.sln`,
`dotnet build IronDominion.sln -c Release --no-restore` with zero
warnings and errors, `dotnet test IronDominion.sln -c Release --no-build`
with 177 xUnit cases, and `scripts/validate-godot.sh` with headless
editor import, main-scene launch and all 24 Godot scenarios. The
audio shutdown warning described below still occurs in some runs.
The Windows x64 Release archive was exported from
`598c11c1bb1b8cdbd7836dba8ebc1f663699fb20`. The bundled runtime,
executable architecture, ZIP integrity and SHA-256 were checked on
Linux. A native Windows launch, human match and hardware GPU run
remain unverified. [GitHub Actions](https://github.com/Reddevil1919/Iron-dominion/actions/runs/48397555841)
reported that the .NET, Godot and Windows jobs could not start because
of the account billing lock.

### V2-002 Performance benchmarking

The opt-in `--v2-baseline` profile samples a fixed simulation tick
window at 50, 100, 200 and 400 mobile actors. The existing time-based
50-unit profile and feature-rich depot profile both passed headless
checks. The parser rejects using both fixed-window profiles together.
The [Windows runbook](docs/09-PERFORMANCE.md#v2-002-windows-physical-gpu-baseline)
covers matching 1080p Release runs with three repetitions per size.
Windows hardware FPS, frame latency and throughput remain unmeasured.

The accelerated Linux headless checks validate the workload and report
generation. Their frame timing and throughput are synthetic.

| Actors | Measured ticks | Accepted moves | Rejected moves | Path requests | Shots |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 50 | 600 | 350 | 0 | 350 | 200 |
| 100 | 600 | 700 | 0 | 700 | 472 |
| 200 | 600 | 1400 | 0 | 1616 | 840 |
| 400 | 80 | 400 | 0 | 1138 | 368 |

The full 400-actor headless attempt reached its 180-second wall-clock
timeout without emitting a report. A four-second simulation window
completed at the same actor count. The Windows runbook retains the
30-second window for all four sizes.

### V2-003 Documentation reconciliation

The depot rules now describe recon flight, Workshop tooling, reserve HQs
and current controls. The V2 documents identify planned features as
future work. [ADR-006](docs/03-ARCHITECTURE.md#adr-006-depot-and-replay-compatibility)
records which depot roster, legacy saves and same-adapter golden replay
tests define compatibility. This sprint changes no gameplay, content
registry, save schema or replay contract.

### V2-004 Audio resource cleanup investigation

The three original save/load audio smoke runs passed without a shutdown
warning. The extended scenario saves, loads, resumes and restarts twice.
It verifies that the old audio scene is freed and the new scene has
its own playing ambience and empty positional streams. All six runs
passed. Godot printed retained `AudioStreamWAV` and
`AudioStreamPlaybackWAV` references at process exit in three of three
accelerated runs and two of three real-time paced runs.

The minimal GDScript below reproduces the same retained classes without
loading the game scene or managed code. It reproduced in three of three
accelerated runs and zero of three paced runs using Dummy output. The
paced control uses `--max-fps 60` in place of `--fixed-fps 60`.

```bash
"$GODOT_BIN" --headless --verbose --path game --fixed-fps 60 \
  --script "$PWD/tests/godot/diagnostics/audio_exit_repro.gd"
```

The warning is reproducible in the engine-only playback lifecycle.
Sprint 1 adds a regression check for the project-owned audio scene
lifecycle and leaves the game's playback code unchanged. These runs do
not establish memory growth during gameplay or behavior on the Windows
audio driver.

## Battlefield audio

The battlefield plays original synthesized cues for rifle reports, cannon
shots, impacts, visible tank destruction, footsteps and welding. It also plays a
looping wind and industrial drone through a separate ambience control. A
ground-level listener follows the camera focus. Positional cues share the visual
effects timeline and fog visibility. The mixer uses a fixed pool of 20 voices
and favors explosions and cannon fire when the pool is busy.

The pause menu has separate Sound effects and Ambience sliders. The scene tree
pauses playback. Loading a match clears pending and playing effects from the old
timeline, and the sliders retain their current values. These are session-only
levels. The save format and deterministic simulation are unchanged. Benchmark
scenes skip the audio layer so their workloads remain comparable.

| Check | Observed result |
| --- | --- |
| Release build and xUnit | 0 warnings, 0 errors and all 176 tests passed. |
| `scripts/validate-godot.sh` | All 23 Godot 4.6.3 .NET headless scenarios passed on Linux. The audio scenario exercised camera-relative combat, fog, pause, volume controls at 960 × 540 and load cleanup. Combat, infantry and repair scenarios also verified explosion, rifle, footstep and welding cues. |
| Godot mixer capture | Combat with ambience muted produced a 0.0704 linear peak and a 0.0250 peak difference between the stereo channels using the Dummy output driver in real time. |
| Windows x64 playtest | Built and archive-verified from `437f3f91598e3302346ee080ce01b973877d712e`, which adds this audio pass to the previous combined playtest. The integrated headless audio scenario passed. Both the full HTTP download and the nine-block fallback matched SHA-256. Native Windows launch and speaker playback remain unverified. |
| [GitHub Actions](https://github.com/Reddevil1919/Iron-dominion/actions/runs/47588983746) | A billing lock stopped the jobs before execution. |

Godot intermittently reported a retained WAV and playback reference at exit
during accelerated headless runs. The audio and save/load scenarios completed.

## Rifle and cannon reports

Rifle bursts cycle three short 48 kHz samples with a fast transient and
short depot reflections. The cannon has three separate 48 kHz reports
with a lower body, a brief recoil texture and a longer reflection tail.
Both report levels increased by 6 dB at the source. The existing stereo
positioning, visibility gates, impact timing and master limiter still
apply. The waveforms are synthesized at scene setup from source code.

The comparison plays a three-round burst and one cannon shot using the
streams Godot played before and after the change, with their respective
in-game source gains. They are auditioned without spatial attenuation.
The first 15 ms of the saved samples gained approximately 6.8 dB RMS for
the rifle and 4.7 dB RMS for the cannon. This measures the report attack.

| Check | Observed result |
| --- | --- |
| Release build and xUnit | 0 warnings, 0 errors and all 177 tests passed. |
| `scripts/validate-godot.sh` | All 24 headless scenarios passed. Combat exercised both weapons, the infantry scenario observed distinct rifle samples, and the audio scenario verified the cannon report and positional playback. Existing intermittent audio cleanup warnings remained at exit. |
| Godot mixer | A real-time capture confirmed stereo combat output with the ambience muted and no clipping in that run. Listening on Windows remains to be verified. |
| Windows x64 export | Built from `811195824dddfa0468c818d9decab706fc1957aa` on Linux. The ZIP, PE architecture, direct download and nine-block fallback were verified. |
| [GitHub Actions](https://github.com/Reddevil1919/Iron-dominion/actions/runs/47590705216) | An account billing lock stopped the workflow before the tests could run. |

## RTS-003 fixed ticks and command scheduling

The simulation processes due commands every 50 ms in the order of their
scheduled tick, player ID and sequence. `GameSession.Commands` assigns a
sequence per player. Replaying the same pre-sequenced orders in reverse
arrival order produces the same processing events. Stale ticks and duplicate
sequences are rejected before enqueueing. Each processing event records the
initial validation result, including ownership and whether the actors are alive.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` | Restored all eight projects in an isolated checkout. |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | 52 xUnit cases passed, including 13 new scheduling cases. Covered replay order, tick boundaries, duplicate rejection, ownership, actor health and immutable selections. VSTest used a private temporary artifacts directory. |
| `scripts/validate-godot.sh` | Debug build, headless editor import and main-scene startup passed with Godot 4.6.3 .NET on Linux. |

Godot drives the fixed tick from the existing battlefield scene. Gameplay
input and order effects arrive in the subsequent selection, movement, combat
and production milestones. The runtime check was headless on Linux.

## RTS-002 domain and configuration

The domain defines players, units, buildings and sectors. Entity IDs are
positive and the entity index rejects duplicates across entity kinds. Units
and buildings require an owner. Sectors can start neutral. Positions and
configuration data are independent of Godot.

The Godot scene loads the embedded, versioned JSON at startup and uses its
validated 20 Hz tick rate. The configuration contains the MVP balance
values. Match initialization and gameplay systems will consume the remaining
settings when those features are implemented.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` | All eight projects restored or up to date. |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | 39 xUnit cases passed, including 36 new domain and configuration cases. VSTest used a private temporary artifacts directory. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported the project and started the main scene headlessly on Linux. |
| Headless launch with a deliberately invalid embedded configuration | In an isolated copy, changing `tickRate` to 60 logged the offending setting and stopped Godot with exit code 1. |
| Godot headless Windows x64 release export | Passed from Linux. The published Infrastructure assembly contains the schema-1 JSON. Native Windows execution and graphical rendering were outside this check. |

## RTS-004 map and camera

The orthographic camera pans with the arrow keys, physical WASD positions
or the inside edges of the focused game window. Its ground focus stays
within the 128 m × 128 m terrain collider. The mouse wheel changes the
camera size between 32 m and 136 m around the current focus.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 39 xUnit cases on this branch passed. VSTest used a private temporary artifacts directory. |
| `scripts/validate-godot.sh` | Debug build, headless import and scene startup passed. The camera smoke test sent key and wheel events and verified movement direction, terrain bounds, both zoom limits, and a stable focus and viewing angle. |
| Graphical Linux smoke test | Launched the game in Godot .NET and observed the view change with an arrow key, the mouse wheel and the pointer at the left edge. |
| Headless Windows x64 export | Generated the executable and PCK from Linux and verified that the published game assembly contains `RtsCamera`. Native Windows execution remains to be tested. |

### Camera drag and combat aim

Hold the right mouse button and drag to pull the ground under the
pointer. A short click still issues the usual order on release. Drags
keep the selection and respect the existing terrain bounds.

Infantry keeps its travel heading while moving and turns gradually to
aim at a stop. A tank tracks its visible target between shots, with
recoil handled independently. A destroyed or hidden target releases
the visual lock. Focused attacks continue to use the existing saved
orders.

The Release build, 176 xUnit tests and 22 Godot headless scenarios
passed locally. The drag was also exercised under Linux X11 with
Compatibility. The combat scenario checks the turret during cooldown,
and the cover scenario samples infantry heading during combat and
departure. GitHub Actions reported a billing lock before the .NET,
Godot and Windows jobs started on PR #51.

## RTS-005 unit selection and control groups

The battlefield starts with two infantry squads and one tank per side.
The local player can select living blue units with a click or a rectangle.
Shift toggles the matching units. Selection rings identify the active
selection, and Ctrl+1 through Ctrl+9 save groups that the corresponding
number keys recall. The selection model lives in the Application project.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 46 xUnit cases passed. The 7 new cases cover ownership, living units, toggling and control groups. |
| `scripts/validate-godot.sh` | Debug build, headless import, scene launch and camera checks passed. The selection check sent clicks, Shift-clicks, drags and group keys to the main scene and verified which rings were visible. |
| Graphical Linux smoke test | Clicked a blue squad, dragged a rectangle over both sides and observed rings on the three blue units. Clicking an orange squad cleared the rings. After Ctrl+9 had saved the group, pressing 9 brought the three rings back. |

## RTS-006 movement and navigation

Right-click ground to move the selection. RTS-006 brings the RTS-003
scheduler into this branch from the commit reviewed in PR #5. An order
checks ownership and reachability, computes the routes once and advances the
units at their configured speeds every 50 ms. Godot renders the positions
from the read-only snapshots. The navigation region keeps a 5 m clearance
from the terrain edges, both HQs and the central obstacle. Group destinations
use 9 m spacing. Navigation currently accounts for the static map.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` | Restored all nine projects. |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 65 xUnit cases passed, including six movement cases. Covered tick speeds, cached routes, inaccessible destinations, ownership and a ten-unit order with distinct destinations. |
| `scripts/validate-godot.sh` | Headless import, scene launch, camera, selection and movement passed. A right-click sent the blue tank around the roadblock at its configured speed, while blocked targets left it stationary. |
| Graphical Linux smoke test | Selected the blue tank in the game window and sent it to ground on the opposite side of the central block. Observed the tank arrive at the clicked destination. |

## RTS-007 combat, health and destruction

Right-click an orange unit or HQ to focus fire. The simulation checks
ownership, visibility, weapon range and cooldowns. It resolves each tick's
damage simultaneously in entity ID order and reports destruction once.
Godot shows health bars, removes destroyed units and leaves HQ ruins as
solid terrain obstacles. The roadblock and HQs block fire.

Visibility uses line of sight from living allies. See [Focused attack
approach](#focused-attack-approach) for current movement on attack orders.
Cover and match outcomes are tracked in RTS-010 and RTS-013.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 76 xUnit cases passed, including 11 new cases for cooldown, range, sight, targeting, simultaneous damage and destroyed actors. |
| `scripts/validate-godot.sh` | Import, camera, selection, movement and combat checks passed. The focused attack destroyed the clicked squad while the closer tank survived. The navigation checks use synchronous map initialization in the test harness. |
| Graphical Linux smoke test | Observed both tanks lose health, then disappear with their bars during the exchange. |

## RTS-008 headquarters, barracks and production

Each side starts with 500 credits, one HQ and one barracks. The player's
production panel lists the balance, cost, queue length and time remaining.
Barracks train infantry for 100 credits in 8 seconds. HQs train tanks for
500 credits in 20 seconds.

Orders reserve their cost when accepted and advance in FIFO order per
building. A finished order waits for a free, walkable exit. Each unit
spawns once with a new entity ID and can be selected, moved and used in
combat. Both building types obstruct movement and line of sight. A
destroyed producer discards its queue and leaves reserved credits spent.

### Verification on 20 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 84 xUnit cases passed, including eight new cases for BR-009, BR-010, T-002 and T-011. They verify reservation, ownership, FIFO, spawn IDs, blocked exits and producer destruction. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the scene headlessly. Camera, selection, movement, combat and production checks passed. Clicks queued two squads and a tank across two matches. Moving the first squad cleared the second order to spawn. |
| Graphical Linux smoke test | Clicked the infantry button, saw the credits fall and the first squad spawn. Observed the next order wait at the occupied exit, then spawn after moving the first squad away. |

The graphical cloud driver reported that changing VSync is unsupported.
The graphical test ran on Linux. Windows runtime verification remains
under RTS-015.

## RTS-009 passive income and sector capture

A living HQ earns 5 credits per second and each owned sector adds 2.
Income accrues on simulation ticks and carries fractional credits forward.
The production panel shows the current balance and combined rate.

The battlefield has three initially neutral sectors. Living infantry captures
within a 6 m radius after 200 uncontested ticks. Opposing infantry freeze
progress. When only the rival remains, it removes prior progress one tick at
a time before it can capture. An empty sector resets unfinished progress.
Ownership and income transfer at completion. Colored rings and the sector
panel show ownership, progress and contested states.

### Verification on 21 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 91 xUnit cases passed. Seven new cases cover BR-011 through BR-013 and T-003 through T-005, including an opponent contesting on the last tick and income transferring on recapture. |
| `scripts/validate-godot.sh` | Debug build, import, startup and all six smoke checks passed. The new check sends infantry to sector A, observes its progress and verifies the map marker and the balance after income rises from 5 to 7 credits per second. |
| Graphical Linux smoke test | Sent a blue squad into sector A and observed the blue marker, ownership change and the displayed rate rising to 7 credits per second. |

The graphical check ran in the Linux cloud environment. Windows runtime
verification remains under RTS-015.

## RTS-010 static infantry cover

Two traversable ochre rectangles mark cover on the battlefield. A living
infantry squad inside either zone shows **COVER** above its health bar.
The simulation applies the configured 0.7 multiplier to each incoming
hit after movement and rounds halves away from zero before aggregating
damage. A 10-damage hit deals 7 HP, and a 45-damage hit deals 32 HP. Tanks
and buildings take full damage.

### Verification on 21 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 99 xUnit cases passed. Eight new cases cover BR-008 and T-006, including inclusive borders, overlapping zones, per-hit rounding, moving into and out of cover, and full damage to tanks and buildings. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the scene headlessly. All seven smoke checks passed. The cover check moved an infantry squad into the east zone and out again, and verified the indicator in both positions. |
| Graphical Linux smoke test | Moved a blue infantry squad into and out of the west rectangle and observed the **COVER** label appear and disappear. |

The headless renderer returned transparent pixels when reading the health
texture, so the xUnit suite verifies exact damage. The rendered smoke test
ran on Linux. Windows runtime verification remains under RTS-015.

## RTS-011 enemy AI

The orange commander makes decisions every 40 ticks. It uses the same
production, move and attack commands as the player. It trains
reinforcements, sends its nearest infantry to neutral sectors and
defends its HQ from visible nearby units. With at least four living
units and a tank, it advances on a visible enemy HQ. It scouts via public
sector locations when the HQ is hidden.

The commander receives an immutable player observation. Opponent
positions and IDs are available only for contacts seen by a living ally.
The source of visibility is the same line-of-sight check that validates
attack orders. On-screen fog rendering follows in RTS-016.

### Verification on 21 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 108 xUnit cases passed. Nine new cases verify scheduling, affordable production, capture, defense, assault, path retry and hidden contacts for T-014. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the scene headlessly. All eight smoke checks passed. The default AI trained an orange tank, took sector C and destroyed the blue HQ without human orders. The seven focused gameplay checks use a passive opponent in Debug. |
| Graphical Linux smoke test | Saw the orange infantry capture C and B, and saw orange reinforcements advance toward the blue side. |

The rendered check ran on Linux. Windows runtime verification remains
under RTS-015. Match outcomes and restart follow in RTS-013.

## RTS-012 battlefield HUD and feedback

The production panel shows the balance, income, time remaining and a
progress bar for each queue. A completed order waiting for a free exit
shows a full amber bar. The sector panel shows each flag's owner and
capture progress, including contested states. The bottom-right panel
shows selected units, exact hit points and cover. World health bars
change color at 60% and 25% health.

Firing displays temporary combat effects. Failed local orders display a brief
reason. The HUD reads the existing snapshot and command events.

### Verification on 21 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 108 xUnit cases passed. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the scene headlessly. All nine smoke checks passed. The HUD test covered single and group hit points, panel separation at 960 × 540, rejected orders, combat damage and shot-trace expiry. The production and capture tests also checked the new progress bars. |
| Graphical Linux smoke test | Checked credits and the tank queue, selected a mixed group, saw a blocked-order message and watched the selected tank lose health in combat. |

The Linux graphics driver reported that changing VSync is unsupported.
Windows runtime verification remains under RTS-015.

## RTS-013 match lifecycle

Destroying the opponent's HQ ends the match. The simulation resolves
simultaneous damage before choosing the result, so both HQs falling
on the same tick produces a draw. The final snapshot is frozen and
later commands are ignored.

The Pause button and Escape open a menu for resume, restart and quit.
The result screen shows victory, defeat or a draw. Restart loads a
fresh battlefield and resets the session, units, credits, sectors,
selection, queued commands and AI.

### Verification on 21 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 114 xUnit cases passed. Six new cases cover wins for both sides, a simultaneous draw, the final snapshot, barracks destruction and pause with a pending command. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the scene headlessly. All ten smoke checks passed. Player input paused and resumed the match, moved a tank into range of the orange HQ, won against the passive opponent and restarted. The active AI scenario ended on the defeat screen. |
| Graphical Linux smoke test | Paused and resumed from the menu, watched the active AI destroy the blue HQ, then used the result screen to start a new match. |

The Linux graphics driver reported that changing VSync is unsupported.
Windows runtime verification remains under RTS-015.

## RTS-014 golden match and deterministic replay

The xUnit integration project runs a complete match through
`GameSession` and the orange AI with deterministic navigation and line
of sight. It checks selection and order validation, an obstacle detour,
income from captured sectors, a blocked production exit and its
recovery, combat and a frozen victory result.

The recorded configuration schema, seed and processed orders round-trip
through JSON. Two fresh simulations replay the orders in recorded and
reverse arrival order. Both match the original per-tick snapshots and
event order. The golden result is a blue victory at tick 855 after 34
processed orders, with timeline SHA-256
`DD3E9A65A582A55322AEFA4A0B3C58E9EEF2B7F0A1FC2C5B03B5EF899B37819F`.

### Verification on 21 November 2026

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 116 xUnit cases passed, including the golden scenario and both replay orders. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the game headlessly. All ten smoke checks passed, including AI and match lifecycle. |

The replay guarantee applies to the test adapters. Godot navigation is
covered by the separate Linux headless checks. Windows export and
runtime profiling are tracked in RTS-015.

## RTS-001 bootstrap

RTS-001 adds the Godot 4.6.3 .NET project, the .NET SDK 10.0.404 solution and
the first automated build and validation jobs. The main scene contains a
128 m × 128 m terrain with collision, an orthographic camera, lighting and
two HQs made from Godot primitives. The C# scene advances the pure C#
simulation at 20 Hz. Each simulation step produces a new read-only tick
snapshot.

## Verification

These commands ran in Codex Cloud on Debian 13, Linux x86-64, on
19 November 2026.

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` | Restored all seven projects. |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | 3 xUnit cases passed, 0 failed, 0 skipped. Covered tick advancement, snapshot stability and the absence of Godot assembly references in Domain and Simulation. |
| `scripts/validate-godot.sh` | Debug game build, Godot headless editor import and a 10-iteration headless main scene launch all passed. The final import and launch logs contained no missing resource errors. |
| Godot headless Windows Desktop release export | Passed from Linux with the pinned .NET export templates. Produced an x86-64 PE executable, a PCK and the managed assemblies. |
| Staged file review | Scene uses only project source and Godot primitives. All tracked files in the candidate were text. No credentials or third-party art were added. |

The `dotnet` and `validate` jobs run the bootstrap acceptance checks on GitHub
Actions. The Windows export and its template installation are documented in
[Development setup](docs/08-SETUP.md).

## Environment details

The cloud image supplied the standard, non-.NET Godot editor and had no
.NET SDK. The pinned .NET editor, SDK and export templates were downloaded
and checksum-verified in the workspace. The first .NET CLI operation needed
sandbox escalation for the NuGet migration mutex. Subsequent builds and
tests ran in the regular sandbox. VSTest reported using a user-private
temporary directory for its artifacts and returned success.

Rendering and Windows execution were outside the headless validation.
The Linux cloud run verified the Windows package contents. Windows
playtesting remains under RTS-015.

## RTS-015 Windows x64 package and performance

The Windows release ZIP includes the executable, PCK, self-contained .NET
runtime, launch instructions, license notices and the source commit. CI
checks the ZIP checksum and runs the packaged executable twice on a native
Windows Server 2025 x64 runner. First it loads the default battlefield.
Then it runs a 50-unit benchmark for eight seconds after warm-up.

The Release benchmark measures frame and fixed-tick times, navigation and
memory at 50, 100 and 200 active units. The complete results, workload,
cloud hardware and launch commands are in the [performance report](docs/09-PERFORMANCE.md).

### Verification

| Check | Observed result |
| --- | --- |
| `dotnet restore IronDominion.sln` and `dotnet build IronDominion.sln --configuration Release --no-restore` | Restore and Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 116 xUnit cases passed. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the Linux project headlessly. All ten smoke scenarios passed. |
| Windows x64 build and native headless check | Exported, checksum-verified and launched the ZIP. The runner loaded the exported battlefield with the bundled runtime. The 50-unit check processed 160 simulation ticks and 100 path requests with zero rejected moves. |
| T-015 on the Linux cloud desktop | The 50-unit graphical Release profile completed 300.06 seconds at 12.3 FPS with 6,002 simulation ticks and 3,800 path requests. The p95 simulation tick took 0.59 ms. |

The first Windows CI attempt loaded the scene but the validator expected
the editor scene path. The corrected check verifies Godot's exported scene
path. The runner verified Windows execution headlessly. Graphical metrics
come from Mesa llvmpipe software rendering on Linux. Desktop FPS on Windows
and the 60 FPS target on Windows hardware remain unmeasured.

## RTS-016 fog of war

Battlefield vision comes from living units within 42 m and respects the
roadblock and buildings. Both sides use the same query for hostile contacts
and attack order validation. The local view hides enemy actors, health bars
and firing effects when a contact is lost. Hidden buildings remain solid obstacles.
The map distinguishes visible, explored and unexplored terrain. Sector
ownership is public and capture progress requires visibility of the sector.

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 116 xUnit cases passed, including AI visibility and deterministic replay. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and launched the scene. All eleven headless scenarios passed. The new smoke checked obstacle occlusion, scouting, attack picking and lost contacts. |

The Linux desktop displayed the fog with Mesa softpipe. Its default
llvmpipe driver hit an illegal instruction in both the MVP and RTS-016.
Windows graphical performance remains unmeasured.

The 42 m sight radius is an initial gameplay value. The terrain uses a
48 × 48 grid that refreshes up to five times per second. Unit and building
visibility follows the authoritative contact query every tick.

## RTS-017 tactical orders

Attack-move reuses ordinary movement routes and group slots. Each unit pauses
when it can fire on an enemy in weapon range. The unit stays through its weapon
cooldown and resumes its route when contact ends. Hold position cancels
movement and focused attacks. Automatic fire continues from the held spot.

The selection HUD offers both orders. Shift+A arms a ground click for
attack-move, leaving the ordinary WASD camera keys available. H issues hold
position to the current selection.

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 123 xUnit cases passed. The tests covered both orders and deterministic replay, including preservation of the golden match hash. |
| `scripts/validate-godot.sh` | Godot 4.6.3 .NET imported and started the game. The tactical scenario checked the shortcuts and HUD buttons, engagement on an attack-move route and cancelling movement with hold position. |

The cloud desktop uses Mesa softpipe for graphical checks. Windows graphical
performance remains unmeasured.

## RTS-018 versioned save and load

The Pause menu saves to a single local JSON slot. Loading restores the saved
tick and leaves the match paused. The checkpoint includes units, building
health, cached paths, targets, cooldowns, pending orders, sectors, credits,
production, AI objectives and explored ground. Loading resets selection
and control groups.

The game checks the save version, battlefield and configuration before
replacing the current session. Saving writes the complete file before
replacing the slot. The UI reports incompatible and corrupt saves.

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 131 xUnit cases passed. Restoring the golden match at ticks 213, 331 and 795 preserved every subsequent tick and the original victory at tick 855. |
| `scripts/validate-godot.sh` | All 13 Godot headless scenarios passed. The save scenario restored movement, balance and production and preserved the active match when a load was rejected. |

The cloud desktop uses Mesa softpipe for graphical checks. Windows graphical
performance remains unmeasured.

## RTS-019 directional cover and suppression

The dark stripe on a cover zone marks the protected side. Infantry inside
takes 30% less damage from shots within 45° of that direction. Flank shots
deal full damage. A damaging hit slows surviving infantry to 65% of normal
movement speed for 24 ticks and refreshes the timer on further hits.
The unit marker and selection HUD show suppression. These values are the
initial balance for the feature.

New saves use format 2 and store active suppression timers. Format 1 saves
with the prior balance remain loadable. They resume under the current
battlefield rules.

| Check | Observed result |
| --- | --- |
| `dotnet build IronDominion.sln --configuration Release --no-restore` | Release build passed with 0 warnings and 0 errors. |
| `dotnet test IronDominion.sln --configuration Release --no-build` | All 145 xUnit cases passed. New cases cover protected and exposed angles, suppression timing and refresh, and restoration of both save formats. |
| Godot infantry cover scenario | The scenario found the marked edge, moved a squad into cover, checked suppression in the unit marker and selection HUD, and moved the squad out. |

The desktop verification uses Mesa softpipe. Windows graphical performance
remains unmeasured.

## Contemporary battlefield art

The first art pass depicts a contemporary logistics depot. The battlefield
adds asphalt, concrete yards, freight containers and perimeter vegetation.
Both fictional forces use muted equipment colors with the existing blue
and orange identification. Infantry gait follows rendered travel and lowers
under suppression. Tanks have separate hull and turret motion with recoil
from visible shot events. The battlefield keeps the same navigation,
picking, line-of-sight shapes and save identity.

The art uses original procedural meshes and shaders. See
[Contemporary art direction](docs/10-ART-DIRECTION.md) for the palette,
silhouettes, motion and remaining close-up production work.

| Check | Observed result |
| --- | --- |
| Release build and xUnit | Build passed with zero warnings and errors. All 145 tests passed. |
| Godot headless | All 13 scenarios passed for the art pass. The combat scenario now checks independent turret rotation, gun recoil and recovery through normal combat. |
| Linux desktop | Inspected the overview and tactical close-up in Godot on Mesa softpipe and checked that the infantry foot transforms change during a real movement order. Native hardware frame rates still need measurement. |

## Reference infantry

Both fictional forces now render four weighted soldiers using one skinned
mesh and one skeleton for each squad. The uniform has distinct fabric,
equipment and metal shader responses. The original colors and outline
remain readable at the tactical camera scale.

The presentation samples separate run, braking, aiming and suppression
poses. Leg placement uses two-segment inverse kinematics and a grounded
stance phase. Hands track the equipment while it rises and recovers.
See [Contemporary art direction](docs/10-ART-DIRECTION.md).

| Check | Observed result |
| --- | --- |
| Release build and xUnit | Zero build warnings and errors. All 145 tests passed. |
| Godot headless | All 13 scenarios passed. The updated cover scenario checks skin binds, alternating stance and swing, gear raised during combat and a lowered torso under suppression. |
| Linux desktop | Checked the weighted model in the playable depot at tactical zoom and in close-up, with Mesa softpipe. Native hardware presentation performance still needs measurement. |

## Tracked armor and combat effects

The two track belts advance by distance and turn. The suspended armor
rocks on starts and stops, and retains independent turret traverse and
barrel recoil. Armor panels use a weathered paint finish. Visible shots
add short muzzle and impact bursts. A moving tank leaves brief ground
dust. The effects are limited in count and exist in the presentation.

| Check | Observed result |
| --- | --- |
| Release build and xUnit | Zero build warnings and errors. All 145 tests passed. |
| Godot headless | All 13 scenarios passed. Movement checks track phases, suspension and dust expiry. Combat checks recoil and the burst lifetime. |
| Linux desktop | Rendered the moving tank with dust and the tank firing at an opposing squad in the playable depot. The cloud rendered with Mesa softpipe. Graphical frame rates on Windows hardware remain unmeasured. |

## Focused attack approach

With a visible enemy squad about 29 m away, a right-click previously
accepted the attack and left the tank stationary outside its 16 m range.
An attack click now sends units toward viable firing positions and keeps
the clicked target as their focus. Units stop once they can fire, and a
moving target can trigger a new route. Losing team line of sight or
destroying the target ends the approach. If the entire selection is
unable to reach a firing position, the HUD shows the rejection.

The Release build completed with zero warnings and errors, and all 148
xUnit tests passed. The Godot headless fog scenario uses one right-click
from outside weapon range and checks the approach, cannon recoil and
stationary firing position. It also passed with the localized firing effects.

## Depot landmarks and wayfinding

The freight loading frame, relay mast and perimeter gates give the depot
specific landmarks. Asphalt approaches have arrows and stop markings.
Relay, Service and Checkpoint use painted ground names and segmented
capture outlines. The floating letter shrinks at close zoom. Cover uses
gravel, with ochre markings on the protective edge and a dashed opposite
boundary. The map layout for navigation, line of sight and saves is the
same.

| Check | Observed result |
| --- | --- |
| Release build and xUnit | Zero build warnings and errors. All 145 tests passed. |
| Godot headless | All 13 scenarios passed. The sector scenario checks outline dimensions, ground labels and close-zoom scaling. The cover scenario checks paint inside both parcels and below the fog plane. |
| Linux desktop | Rendered the playable depot at overview and tactical zoom on Mesa softpipe. Graphical frame rates on Windows hardware remain unmeasured. |

## Local firing and impact effects

Infantry and tanks fire with a directional muzzle flash, drifting smoke
and a local impact. A brief tracer moves toward the target on tank shots
and some infantry shots. Tank impacts add sparks. These effects use the
existing combat events and do not change damage timing or line of sight.
A lethal shot can finish its effect at the last visible position of its
target. The fog mask shader bindings release their temporary texture
reference during setup so Godot can free the mask when closing the scene.

| Check | Observed result |
| --- | --- |
| Release build and xUnit | Zero build warnings and errors. All 145 tests passed. |
| Godot headless | All 13 scenarios passed. Combat checks a moving tracer and localized bursts. The HUD check verifies tracer expiry and the absence of the old beam node. |
| Linux desktop | Captured a tank shot from muzzle flash to impact in the playable depot. The cloud rendered with Mesa softpipe. Graphical frame rates on Windows hardware remain unmeasured. |

## Targeting cursor, tank clearance and weapon effects

The world pointer changes to a crosshair using the attack order's picking
rules. Ground, friendly units and fogged contacts use the ordinary
pointer. HUD controls retain their own cursors. Tanks keep 6.6 m between hull centers and
find a detour through the existing navigation mesh when there is room.
Blocked destinations wait for clearance. This movement uses entity order
and the existing saved waypoints.

Infantry shots use staggered recoil and flashes at two rifle muzzles, with
small impact puffs. Cannon fire has a larger flash, muzzle smoke and
ground dust, a compact shell and a heavier impact. The effects follow the existing
combat events and visibility rules.

The Release build completed with zero warnings and errors. All 151 xUnit
tests passed, including stationary, head-on and blocked-destination tank
cases. All 13 Godot headless scenarios passed. The focused checks verify
the cursor, rifle and cannon effects, and a detour around the opposing tank
in the depot. Graphical frame rates on Windows hardware remain unmeasured.

## Unit destruction effects

A visible tank loss produces a blast with dust, sparks and rising smoke.
The turret and smaller fragments tumble, land, and remain for three
seconds after landing. The squad's four existing soldier rigs buckle and
fall with different poses and a three-second hold on the ground. Their
uniforms show localized blood marks. Ground stains stay red for three
seconds from contact, turn brown by ten seconds, and finish fading by
thirteen seconds. Temporary effects use match time and clear on load.

The combat smoke checks these timelines during normal attacks, including
the moving debris and the infantry rig's final pose. The Linux desktop
capture shows real gameplay effects with Mesa software rendering.

## Surface-dependent impacts

The depot uses its authored pavement bounds to choose impact effects on
dirt, gravel, concrete and asphalt. Hits on tank armor produce sparks and
leave a temporary soot mark that moves with the hull. Rifle impacts use
smaller particles and marks than cannon impacts.

The combat smoke checks the dirt and armor effects during a real engagement.
The match lifecycle smoke checks concrete impacts on the orange headquarters.

## Progressive tank damage

At 65% of starting health or below, the hull and turret show paint loss
and exposed metal. At 30% or below, scorch marks darken the armor and
smoke rises from the rear grille. The smoke batch follows match time
and actor visibility. A destroyed tank switches to the existing blast
and debris. Loading restores the armor from health in the checkpoint
and clears the previous smoke. The simulation and save schema are unchanged.

The Release solution build passed with zero warnings and errors. All 151
xUnit tests passed, and `scripts/validate-godot.sh` passed all 13 headless
scenarios. The combat smoke observes both damage stages before destruction.
The save smoke checks the critical threshold at load and verifies that an
enemy outside sight contributes no smoke. The Linux desktop capture used
Mesa llvmpipe and compares all three stages in the depot, including a
critical tank at tactical zoom. Windows graphical performance remains
unmeasured.

## Infantry cover animations

The squad shortens its steps and lowers its silhouette inside marked
cover. At a halt, the front pair kneel on opposite knees and the rear
pair hold a higher crouch and watch the flanks. They arrive in their poses
at staggered times. Fire and suppression still drive the rifle and upper
body, while foot placement keeps the low stance grounded. A new order
brings soldiers up into motion and they return to their ordinary stance
after leaving cover. Godot reads the existing simulation state.

The Release build passed with zero warnings and errors. All 151 xUnit
tests and all 13 Godot headless scenarios passed. The cover smoke checks
quiet entry, staggered settling, planted boots, the rise into movement,
and aiming low under fire. The close-up capture runs the original
battlefield on Linux with Mesa llvmpipe. Windows graphical performance
remains unmeasured.

## Tread marks and footstep dust

Tanks stamp two parallel tread marks and lift dust from the rear of the
belts. Turf shows compressed tracks and warm dust. Gravel shows a weaker
imprint and paler dust. Paved areas stay clean. Infantry lifts small
puffs from the leading soldier's footfalls on loose ground. The terrain
classifier uses the same authored parcels and paving as the impact
effects. Marks stay on the ground and fade away within twelve match
seconds. A bounded pool keeps the rendering cost predictable. Enemy
marks respect ground visibility, and loading clears old trails.

The Release build passed with zero warnings and errors. The 151 xUnit
tests and all 13 Godot headless scenarios passed. Movement crosses both
pavement types and checks tread expiry. The cover and save scenarios check
footstep dust and trail reset. The Linux desktop capture uses Mesa
llvmpipe. Graphical performance on Windows remains unmeasured.

## Contemporary depot details

The freight yard contains a forklift, strapped pallets, a marked aisle
and container doors with lock bars. Weathering adds streaks and settled
dust to the painted scenery. The barracks have shuttered maintenance bays,
protective bollards and rooftop ventilation. The western relay roof adds
photovoltaic panels beside the mast. Glazed guard booths frame the two
perimeter gates. Cargo equipment fits inside the existing roadblock and
the gate details stand outside the navigable edge. The scenery shader
uses the visible ground around the freight yard to light its interior.

The Release build passed with zero warnings and errors. All 151 xUnit
tests and all 13 Godot headless scenarios passed. The battlefield HUD
scenario checks the equipment footprint, the scenery material and the
perimeter boundary. The depot was captured from the playable scene on
Linux with Mesa llvmpipe. Graphical performance on Windows remains
unmeasured.

## Reference tank and PBR atlas

The original Blender model adds sloped armor, bevels, separate optics,
wheel hubs, cooling ribs and stowage. It mounts to the existing turret,
barrel and suspension pivots. Olive and ochre faction finishes share the
meshes and a 2K albedo, normal, occlusion, roughness and metallic atlas.
The damage stages keep the faction markings readable. The combat smoke
checks the authored atlas tiles, shared surfaces and muzzle alignment
alongside the normal combat and casualty timeline.

The Release build passed with zero warnings and errors. All 151 xUnit
tests and all 13 Godot headless scenarios passed. Godot's desktop renderer
captured the old and new model from matching tactical and close cameras,
as well as movement, recoil and the two damage stages in combat. The
capture used Mesa llvmpipe on Linux. Windows graphical throughput
remains unmeasured.

## Depot lighting and atmosphere

The playable depot uses a warm, low lateral sun, cool ambient light and
fixed exposure. Soft ground shadows keep tank tracks, boots and pallets
anchored to the terrain. Unit shadows follow the animated model and
match its tactical visibility. Compatibility remains the default renderer.
The optional Forward+ profile adds ambient occlusion around surfaces and
low mist at the north apron and west treeline. The fog-of-war overlay and
its visibility rules remain independent of the atmosphere.

The Release build passed with zero warnings and errors. All 151 xUnit
tests and all 13 Godot headless scenarios passed. The HUD smoke checks
fixed exposure, shadows under visible units and pallets, and renderer-specific
effects. Desktop captures compare the previous version, Compatibility and
Forward+ with matching cameras in the playable depot. Both new modes drew
50 active units at an internal 1920 × 1080 on Linux software rendering.
The [performance report](docs/09-PERFORMANCE.md) records the test conditions
and the Windows test commands. The 60 FPS target remains unmeasured on
Windows with a dedicated GPU.

## Infantry turn animation

Movement orders turn the squad progressively. Each soldier's step pace and
direction account for their place in the formation. The boots take shorter
lateral steps to follow the turn. The hips lean and the heads look into
the new direction. After a hold order, soldiers can finish the turn with
short steps at the halt. The visual rig reads the existing movement data.

The Release build passed with zero warnings and errors. All 151 xUnit
tests and all 14 Godot headless scenarios passed. The new scenario issues
a right-angle move and a reversal, then checks lateral support, staggered
boot lifts and settling after a hold order. The before-and-after comparison
was captured in the playable depot using Linux Mesa llvmpipe. Graphical
frame rates on Windows hardware remain unmeasured.

## Infantry weight transfer and tank suspension

The lead soldiers leave a settled kneel by loading the forward boot at
knee height, pushing off it and entering the gait. An anchor in world
space keeps that boot on the ground during the weight transfer. The pair
lead with opposite feet and start a fraction of a second apart.

The tank hull loads the outside track in a turn. Speed and heading rate
drive the sideways tilt, and damping brings the hull back to level as the
turn ends. The track belts stay on the ground as the hull pitches under
braking and rolls over them. Both effects use the existing visual rig.

The Release build passed with zero warnings and errors. All 151 xUnit
tests and all 14 Godot headless scenarios passed. The cover test measures
the planted boot in world space. The movement test checks the outside
load in both turn directions, the dip at braking and a level stop.
The before-and-after footage comes from the playable depot under Linux
Mesa llvmpipe. Graphical frame rates on Windows hardware remain unmeasured.

## Building construction simulation

A living friendly headquarters can reserve credits and a footprint for
construction in a map-defined player zone. Five types share the rules
and the starting balance table in [Business Rules](docs/02-BUSINESS-RULES.md).
Completed structures become normal simulation actors. The barracks and
tank factory can train units. One live or pending reserve headquarters
per player supports the last-headquarters victory rule and single base
income rate.

Save format 4 carries pending build orders, site progress and completed
placements. The reader supports matching format 1 through 3 saves,
including queued repairs from the engineer update. The test map supplies construction
zones and obstacles. The Godot depot continues to use its preplaced
structures at this stage. The placement menu and dynamic navigation
are the next Godot work.

The Release build and all 164 xUnit tests passed. The construction tests
exercise rejected orders without a debit, same-tick reservation, training
from a completed factory, the reserve headquarters victory rule and a
disk round-trip across pending, active and completed construction.

## Engineers and compact health bars

The barracks trains a four-person engineer squad in its shared production
queue for 150 credits and ten seconds. With the squad selected, the pointer
becomes a wrench over a living friendly tank. Right-click orders a repair.
The squad approaches, follows the tank when needed, and restores up to
30 HP per second at working range. Move and hold orders interrupt repair.
The torch tracks the hull with a blue-white arc and falling sparks.

Overhead health bars are shorter and thinner. The selection health strip
is smaller, and the interface no longer prints the suppression status.
Cover and suppression continue to affect eligible squads. Save format 3
includes engineer queues and repair orders. Matching format 1 and 2 saves
remain compatible.

The Release build passed with zero warnings and errors. All 156 xUnit
tests and 15 Godot headless scenarios passed. The depot capture confirmed
the wrench cursor and the weld with OpenGL Compatibility on Linux Mesa llvmpipe.
Graphical frame rates on Windows hardware remain unmeasured.

## Construction and engineer merge validation

The combined Release build passed with zero warnings and errors, and all
169 xUnit tests passed. The save regression cases cover formats 1 and 2,
queued and active format 3 repairs, and format 4 repairs and construction.
The format 3 reader maps the historical repair ID on load.

## Construction placement in the depot

The Construction button and B open the five building choices with credits,
build time and availability. The ground preview shows the rotated footprint,
an outline and a placement message from the simulation's validation rules.
R rotates by 90 degrees, left-click submits the order and Escape cancels.
Each finished building has a distinct silhouette.

An accepted site reserves its footprint in navigation during the same tick.
Active routes are recalculated to their original destinations. Combat
destruction releases the footprint. The existing format 4 save restores
site progress, completed buildings and navigation without rewriting saved
routes.

The Release build passed without warnings or errors, and all 169 xUnit
tests passed. The Godot validation script imported and launched the depot,
and all 16 headless scenarios passed. GitHub Actions reported a billing
lock on the repository account before starting the .NET, Godot and
Windows export jobs for PR #42.

The depot scenario in `tests/godot/construction_menu_smoke.gd` covers
valid and refused placement, cancellation and rotation, a live tank detour,
reloading during and after construction, and crossing the released footprint.
The two placement captures use Godot 4.6.3 .NET in Compatibility mode on
Linux Mesa llvmpipe. Windows graphical performance remains unmeasured.

## Contextual building production

Left-click a living friendly building to see its health and production.
Each barracks has one FIFO for infantry and engineers. Each new base
starts with a tank factory, which trains tanks. The panel shows costs,
queue order, time remaining and a blocked exit. The airport shows its
aircraft availability in preparation for the aircraft milestone.

Depots saved with the original building roster keep their headquarters
tank production and previously paid orders. The save file remains format
4, and the starting buildings identify the roster on reload. The legacy
scenario completes an HQ tank, writes and reloads that match, and then
returns to a modern save with both starting factories.

The building selection scenario exercises separate queues for two
barracks, enemy selection and layout at 960 × 540. The production
scenario covers tank output, an occupied exit and resumption. The
960 × 540 capture was rendered in Godot 4.6.3 .NET Compatibility on
Linux with Mesa llvmpipe.

The Release build completed without warnings or errors. All 170 xUnit
tests and 18 Godot headless scenarios passed. GitHub Actions reported a
billing lock before starting the .NET, Godot and Windows build jobs for
PR #43.

## Recon helicopter

Both factions can train a recon helicopter at a completed airport. It
costs 180 credits, takes 12 seconds, has 250 HP, flies at 12 m/s and sees
within 55 m. The painted H marks the launch point. The helicopter climbs
to 12 m in two seconds, follows the regular move order along an aerial
route inside the map bounds, and updates fog and contacts from altitude.
The original airframe and animated rotors use each faction's accents.

Save format 5 keeps the launch tick with the existing position, route and
airport queue. Matching formats 1 through 4 still load. The Godot
scenario exercises construction, training, takeoff, an obstacle overflight,
terrain exploration and loading during training, takeoff and flight.
The AI keeps its ground production plan. This milestone covers observation.

The Release build passed with zero warnings and errors. All 171 xUnit
tests and 19 Godot headless scenarios passed locally. The takeoff clip
was recorded in Godot 4.6.3 .NET Compatibility on Linux using Mesa
llvmpipe. GitHub Actions reported a billing lock before starting the
.NET, Godot and Windows export jobs for PR #44.

## Workshop tooling research

A completed friendly research center shows Workshop tooling, its cost,
its repair bonus and its progress. The fixed-tick simulation charges 200
credits for the first accepted order and completes it after 15 seconds.
One technology state per player applies the bonus to every engineer,
including ongoing repairs, increasing the rate from 30 to 35 HP/s.

Combat resolves before research progress. Destroying the assigned center
pauses research and keeps the credits spent. The notification and the
panel explain the pause. A living friendly center resumes at no cost.
Format 6 preserves pending commands and active, paused and acquired
research. Matching older save formats remain loadable.

The Release build passed with zero warnings or errors. All 173 xUnit
tests and 20 Godot headless scenarios passed. The new scenario verifies
the panel at 960 × 540. GitHub Actions reported a billing lock before
starting the .NET, Godot and Windows export jobs for PR #45.

## Construction and production loop

The opponent maintains a usable barracks and tank factory, in that
order. It reserves its own credits through normal build and training
commands and moves friendly units clear of occupied production exits.
Ground producer placements check exit walkability and new footprints
preserve existing exit clearance. AI planning uses live sites, queues
and routes, so it needs no additional checkpoint fields.

The active AI scenario plays a new opening with both factions producing
and the player building and researching. The restored scenario stages
the factory loss, a blocked exit and the last engagement from saved
checkpoints. It exercises rebuilding, continued production after
reload and the last-completed-headquarters victory rule. The Windows
package includes a short player walkthrough in its README.

The Release build passed without warnings or errors. All 176 xUnit
tests and 21 Godot headless scenarios passed. The golden timeline digest
was updated for the new AI moves. Both replay arrival orders and all
three save points match the new timeline, including victory at tick 855.

The `f5bc5da` Windows x64 build was exported from Linux with Godot 4.6.3
.NET and the self-contained .NET 10.0.15 runtime. The ZIP integrity,
SHA-256, executable architecture and package contents passed verification.
GitHub Actions reported a billing lock before starting PR #46 checks,
including the native Windows run. The archive was verified on Linux.
The branch includes the research commits from the open PR #45.

## Depot building art

The five original depot models cover the headquarters, barracks, tank
factory, airport and research center. Each batches its surfaces into a
single mesh and uses the existing depot palette and weathering. Placed
buildings, starting buildings and placement previews share the kit.
Ground aprons mark the actual spawn positions and the helipad is
centered on the aircraft spawn. Decorative paving sits outside some
footprints without adding collision. Building dimensions, production
rules and the checkpoint format are unchanged.

Release restore, build, all 176 xUnit tests and all 22 headless Godot
scenarios passed locally. The building-art scenario checks the starting
roster and all five restored models, including their footprint and
rotated production markings. The before-and-after board was captured in
Godot 4.6.3 .NET on Linux with Compatibility and Mesa llvmpipe. Hardware
rendering and Windows graphics were outside this visual validation.
GitHub Actions reported a billing lock before the .NET and Godot jobs
could start on PR #47.

## Construction and production motion

Foundations, structure and partial cladding follow the real build
progress at 0, 35 and 75 percent. The completed actor takes over when
the simulation completes construction. Factory shutters animate only
after a tank spawns on its apron. A blocked exit keeps the shutter
closed and shows an amber lamp. The helipad also signals a waiting
launch. Helicopter lift follows the existing two-second trajectory
and rotor speed builds from the saved launch tick.

Format 7 adds the last successful factory dispatch tick. Matching
older saves load with the shutter closed. Tests exercise restoring
the structural phase, a blocked queue, a partially open shutter and
the rotor phase during takeoff. The Release build, 177 xUnit tests
and 23 Godot headless scenarios passed locally. The three-sequence
video uses Godot 4.6.3 .NET Compatibility on Linux with Mesa llvmpipe.
GitHub Actions reported a billing lock before the .NET, Godot and
Windows jobs could start on PR #48.

## Infantry uniforms and transitions

Both factions get cloth grain, double stitching on the weighted shells,
reinforced elbows and knees, and worn webbing and hardware. The shoulder
and helmet colors and the engineer's amber tool pack read at tactical
zoom. The close and tactical before-and-after views use fixed cameras.

Lead soldiers plant a boot before settling low and reuse the existing
weight transfer to move off under suppression. Engineers step into
their working pose and sparks wait for the tool to reach the hull on
a repair pulse. Loading a repair restores the pose from the saved order.
These changes add no checkpoint fields or gameplay rules.

The Release build, 176 xUnit tests and 22 headless Godot scenarios
passed locally. Targeted Godot checks cover movement, turning, cover,
suppression recovery, and repair including a paused restore. Captures
were rendered with Godot 4.6.3 .NET Compatibility and Mesa llvmpipe
on Linux. GitHub Actions reported a billing lock before the .NET,
Godot and Windows jobs could start on PR #49.

## Depot grounds and renderer comparison

Concrete skirts and soft contact bands anchor the five building
types. Gravel shoulders blend into the surrounding ground and
worn asphalt lanes follow production exits. The procedural detail
is distance-filtered. Decorative patches preserve navigation and
sit below the existing fog plane. They add no checkpoint state.

Compatibility and Forward+ rendered the same restored match in
two fixed cameras. The tactical image shows access paths and the
visibility boundary. The close image keeps the compact health
bars visible beside the surface detail. The comparison is a single
board. Both renderers use Mesa software rasterization in Linux.

The Release build, 176 xUnit tests and 22 Godot headless scenarios
passed. The depot scenario also checks the rotated lane and the
foundation against the fog plane. GitHub Actions reported a
billing lock before the .NET, Godot and Windows jobs started on
PR #50.

The Release benchmark measured two runs per renderer and unit count
at 960 × 540 on the cloud's two-CPU quota. Both 50- and 100-unit
scenarios recorded the three live production queues, an airborne scout
and an active repair for all 100 measured ticks. The eight samples
and their hardware and timing limits are recorded in the
[performance report](docs/09-PERFORMANCE.md#depot-ground-finishes-milestone).

The milestone Windows x64 ZIP was exported from `984b8dd` with
Godot 4.6.3 .NET and the self-contained .NET 10.0.15 runtime. The ZIP
CRC and SHA-256 passed. The PE architecture, PCK shader and runtime
DLLs were inspected on Linux. Native Windows execution remains
unverified in this environment.

## Next

RTS-020 remains in the backlog.
