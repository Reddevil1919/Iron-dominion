# Test Strategy and Scenarios

## Levels
Unit tests (xUnit): command validation, income, capture, cooldown, damage, production. Integration tests: 20Hz tick ordering, AI decision pipeline, victory. Godot smoke tests: camera, selection, navmesh, export. Performance tests: 50/100/200 units; capture hardware, frame-time percentiles and simulation tick latency.

## Executable acceptance scenarios
| Test | Given | When | Then |
|---|---|---|---|
| T-001 | P1 owns U1 | P2 moves U1 | command rejected |
| T-002 | 0 credits | queue tank | no queue, no negative credits |
| T-003 | HQ income 5/s | 20 ticks | credits +5 |
| T-004 | neutral sector, P1 infantry inside | 200 uncontested ticks | sector belongs to P1 |
| T-005 | P1 and P2 infantry in sector | 200 ticks | no capture progress |
| T-006 | infantry in cover | 10 base damage from the protected side | 7 HP lost |
| T-007 | tank fires | before cooldown expires | no extra shot |
| T-008 | target behind LOS obstacle | attack issued | no damage |
| T-009 | target not visible | attack command issued | rejected |
| T-010 | 2 simultaneous lethal HQ hits | combat tick | draw |
| T-011 | blocked spawn | production completes | unit waits without duplication |
| T-012 | paused session | 10 render frames | world tick unchanged |
| T-013 | same seed, commands, fake nav | 2 headless replays | same canonical world hash |
| T-014 | enemy AI with fog | hidden enemy units | no target selected |
| T-015 | 50 active units | 5-min run | measure FPS/tick; record results |
| T-016 | hidden enemy unit and HQ | scout around the roadblock and withdraw | models, bars and picking follow contact visibility |
| T-017 | tank on an attack-move route | a hostile enters weapon range, then contact ends | pause to engage and resume the same route |
| T-018 | selected unit moving or focusing fire | issue hold position | the route and focus clear, and automatic fire continues |

## Example xUnit skeleton
```csharp
[Fact]
public void HeadquartersIncome_AfterTwentyTicks_AddsFiveCredits()
{
    var simulation = TestWorldFactory.CreateWithHeadquarters(initialCredits: 0);
    for (int i = 0; i < 20; i++) simulation.Tick();
    Assert.Equal(5, simulation.World.Credits(new PlayerId(1)));
}
```
`TestWorldFactory` is to be implemented; this is illustrative test code, not a runnable file yet.

## Deterministic replay protocol
RTS-014 runs a golden match through `GameSession`, including the shared
command scheduler and the orange AI. A fixture supplies two HQs,
production exits, neutral sectors, cover and a wall. Its seed chooses
one of two navigation detours. The orange HQ starts damaged so the
scenario reaches a result quickly.

The integration suite records the configuration schema version, seed
and processed orders as JSON, including rejected orders. It replays
them in fresh simulations with deterministic navigation and line of
sight, once in the recorded order and once in reverse arrival order.
Every simulation tick is hashed with SHA-256 using ID-sorted actors
and sectors, positions rounded to centimeters, balance, income,
health, training, capture state, result and the ordered events. The
golden match also checks a fixed timeline hash. When a gameplay
change affects the replay, review the scenario's checkpoints and
update the reference hash only after reviewing the new outcome.

Run the integration suite by itself with the following command.

```bash
dotnet test tests/IronDominion.Integration.Tests --configuration Release
```

The replay checks simulation behavior against the deterministic adapters.
Godot scene import, input and navigation have separate smoke tests.
Cross-platform bitwise equivalence with Godot navigation is outside this
test's guarantee.

## Performance scenario T-015

The Release benchmark runs 50 active units for five minutes after a five-second
warm-up. It sends move orders, records fire and reports frame and simulation
tick percentiles, process memory and path requests as JSON. The [performance
report](09-PERFORMANCE.md) gives the launch commands, workload and observed
results at 50, 100 and 200 units.

## Fog of war scenario T-016

The Godot smoke checks that a roadblock conceals an enemy tank within
sight range and that distant contacts are hidden. It uses normal mouse
input to distinguish a ground move from a targeted attack, reveal an
opposing squad and HQ, show the targeting cursor, approach and fire on
the squad with one attack click from outside weapon range, and conceal
the contacts again by withdrawing. The movement smoke follows a live
detour around a stationary tank and checks hull clearance. The roadblock
detour checks outside-track loading in both turn directions. The stop checks
the nose dip and that the chassis settles level over grounded tracks.
The xUnit AI visibility test covers scouting for a hidden enemy HQ.

## Tactical order scenarios

The simulation tests cover attack-move across a cooldown, resumption after
loss of sight or destruction, route rejection, hold during an engagement and
ownership validation. The integration test saves both order modes in a replay
recording and verifies the timeline after loading them in reverse order. The
Godot smoke sends keyboard and mouse input to confirm the same order modes
through the HUD and input shortcuts.

## Casualty effects scenario

The combat smoke follows an eliminated tank fragment from launch through
landing and its three-second hold. It also checks the infantry skeleton's
ground pose, three-second body hold and paint lifetime through the
thirteen-second disappearance. The combat and match lifecycle checks
distinguish impacts on dirt, armor and a concrete headquarters wall.

## Save and load scenario

The golden match saves and loads at three ticks covering active orders,
blocked production and combat cooldowns. The loaded matches finish at
the original tick and match the original per-tick digest. Additional
cases exercise invalid forms, incompatible versions and malformed
session state. The Godot scenario uses an isolated user directory and
checks the pause menu, resumed movement and production, and rejection
of an incompatible file without replacing the live session.

## Directional cover and suppression

The balance tests check protected and exposed angles, diagonal boundaries,
same-tick shots from different sides, the 24 reduced movement steps,
refresh and recovery. Integration checks restore active suppression
and read a format 1 save. The Godot cover scenario checks the map's
marked edge, a low walk and staggered halt in quiet cover, grounded
foot and knee positions, and a low firing pose while under suppression.
On the next move it samples the boot in world space after animation and
interpolation. The test checks that the hips move over the planted boot
at knee height, rise over the same boot and then release it into a step.
It checks that cover stays visible during combat while suppression is
communicated through movement and posture.

## Terrain trails

The movement smoke checks that driving on loose ground generates two
tracks and dust, the marks outlast the airborne dust, and an asphalt to
concrete run stays clean after the marks expire. The cover smoke checks
that dust appears on footfalls and clears at a halt. The save smoke
checks that loading clears the old trail.

## Infantry turns

The movement test selects a live squad and issues a right-angle move. It
then reverses direction and uses the hold-position key before reaching the
next destination. It checks the gradual facing change, lateral steps,
asymmetric foot lifts, and the return to a grounded stance after the halt.

## Engineer production and repair

The engineer smoke uses the barracks button, selects the trained squad,
checks the wrench over a living friendly tank and sends the normal repair
order. It verifies the thinner overhead bar, the approach, the arc at the
hull, healing, interruption by hold and the return to full tank health.
The simulation tests check shared queue ordering, invalid roles and targets,
and deterministic repair pulses. The integration tests read older saves
and resume both queued and active repairs from formats 3 and 4.

The construction menu smoke checks all five entries, rotation, cancellation,
and rejection over an occupied footprint. It places a barracks in the path
of a moving tank and follows the detour to its destination. The scenario
reloads the site and the completed building, then verifies that a tank can
cross the footprint after combat destroys the building.

## Contextual production

The building selection scenario orders a second barracks, checks both
independent FIFO queues at 960 × 540, and verifies that an enemy barracks
exposes no controls. The production scenario verifies both factory
spawning and the wait at a blocked exit. The legacy scenario restores and
finishes a paid HQ tank order using the former depot roster, saves it again,
and switches back to a checkpoint with both starting factories.

## Recon helicopter

The Godot scenario builds the airport, queues a scout and reloads its
training, takeoff and an active flight. It selects and flies the helicopter
over the roadblock with the regular move order, then checks that the fog
records a newly explored cell. The simulation test covers production by
both factions, a blocked pad, a rejected out-of-bounds order, elevated
contacts and the continuation of a saved flight and queue.

## Workshop research

The simulation tests cover simultaneous starts at two centers, ownership,
a repair already underway, and destruction on the final research tick.
Checkpoints cover pending, active, paused and acquired research. The
Godot scenario builds a research center, reloads its progress, destroys
it in combat, checks the pause message, and resumes at a second center.
It reloads the acquired upgrade and checks the completed panel at 960 × 540.

## Construction and production loop

The active AI Godot scenario first plays a new match through human
infantry production, research center construction and Workshop tooling,
while the orange factory produces a tank. The restored portion uses
saved fixtures to stage a vulnerable factory, an occupied barracks
exit and the last engagement with two completed enemy headquarters.
It verifies an actual combat loss, a single AI replacement, the queued
squad leaving the blocked exit, a tank from the rebuilt factory after
reload, and victory only after the surviving HQ falls.

## Manual smoke checklist
Launch match; camera pan/zoom; select single/group; move around obstacle; fight; capture sector; produce infantry and tank; AI captures/attacks; destroy HQ; pause/restart; exit without errors.

The battlefield HUD scenario also checks that cargo equipment fits
inside the roadblock collider, gate details stay outside the navigation
edge, and both use the existing scenery visibility material.

## CI gates
GitHub Actions runs `dotnet restore`, `dotnet build --configuration Release` and `dotnet test --configuration Release`. The solution includes the golden match and replay suite.
A second job imports the project and launches the main scene headlessly with the pinned Godot .NET editor. The Windows x64 workflow exports the distributable ZIP and verifies the packaged game on a native Windows runner. Asset licenses are reviewed with the PR. See [Development setup](08-SETUP.md) for the Windows package.
