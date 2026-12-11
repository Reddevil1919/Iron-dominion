# G1 core gameplay stabilization

The human acceptance gate is pending. A complete human match, a
weighted score of at least 75/100, and review of critical and blocking
defects are still required. Use the existing
[playtest guide and evaluation form](21-G1-CORE-GAMEPLAY-PLAYTEST.md).

## Opposing traffic

The Sprint 7 baseline reproduced 1/20 infantry and 2/20 trucks
completing by tick 1,400. The same 10 m long corridor fixtures now
produce the results below. Waiting is the sum across all queued actors.
Separation is the smallest measured center-to-center distance.

| Fixture | Width (m) | Actor radius (m) | Completed | Ticks / seconds | Separation (m) | Paths / replans | Wait actor-ticks | Direction switches |
| --- | ---: | ---: | ---: | --- | ---: | ---: | ---: | ---: |
| Opposing infantry | 2.5 | 0.85 | 20/20 | 744 / 37.20 | 1.70896 | 20 / 0 | 4954 | 5 |
| Opposing trucks | 4.8 | 1.50 | 20/20 | 639 / 31.95 | 3.00069 | 24 / 12 | 4452 | 5 |
| Opposing supply routes | 4.8 | 1.50 | 4/4 delivery actors | 1176 / 58.80 | 3.00589 | 12 / 0 | 493 | 3 |

Total queued time per participating actor averaged 12.39 seconds for
infantry, 11.13 seconds for manually ordered trucks and 6.16 seconds
for the supply-route trucks.

The two supply reserves contained 300 credits each. Two trucks
belonged to each camp. Both camps delivered 300, with no reserve
stock or cargo left in transit and zero cargo lost. A format-12 file
was restored while trucks were queued. Positions and subsequent
resource transactions matched. The movement runs also matched
after restoration during congestion. Stopping a unit in the passage
allowed it to clear and park off the lane. Replacing a waiting
unit's route took it to the new destination. The other 19 actors
finished by tick 736. In the casualty fixture 19 survivors finished
by tick 743 after a unit was destroyed during its reservation.
The wider opposing corridor and the one-way corridor are retained
in the Godot formation smoke.

The passage detector uses rectangular navigation faces and needs
room to stage on at least one side of each mouth. Narrow approaches
walled in all directions or parked across the only exit can still
require manual traffic management.

## Focused attacks and rallies

The Sprint 7 Godot duel reported 52 immediate `no_firing_position`
rejections. A fixed near-maximum radius could leave no useful sample
when buildings blocked the visible approach. Repeated AI focus orders
then reused the same geometry. The revised search tests three range
bands and a deterministic angular fan. It shares the existing path
budget and continues across ticks when deferred. The AI waits for a
material change in the observed actor or target position before
issuing another identical focus. The Godot rectangle-navigation
fixture starts with a wall between shooter and target, uses a
friendly spotter, and fires at tick 73 after one path request.
Line of sight is clear at the actual shot.

Rally retries use the same route budget. A failed rally reports expiry
and attempts to clear the exit where terrain and occupants permit.
Regression scenarios cover resumed route availability, checkpoint
restore, Stop, rally clearing and producer destruction.
Patrol and shift-queued waypoints are deferred.

## Builder access during an armor opening

The first armor seed-28 run exposed a second build blocking the
factory's reserved builder position. At tick 799 the factory still
had its original 400 ticks of work remaining and its bulldozer had
been blocked for 708 consecutive ticks. The camp finished with
zero new units or supply deliveries. The builder diagnosis used the
real Godot save, including the site at (-99, 37), the reserve approach
at (-85, 37), and the second site at (-87, 37).

The placement check now protects active work positions. A blocked
builder in an existing layout can select a different interaction face
with the same site, cost and remaining work. The regression tests
cover refusal without spending and a resumed builder on an alternate
route. The same Godot opening completed its factory by tick 799 after
the fix.

## Fresh-match procedure

Build and import the Debug project, then run the native Godot suite
with isolated save directories. Each run starts on Desert Supply.
An opening script gives the local commander its first project or
order through the normal command API, then the standard economic
commanders play both camps. Seeds change the first project placement
and orientation. The map, factions, rules and credits remain the
authored defaults. The runner stops at 18,000 ticks if no match result
occurs. It round-trips the live session through the pause menu
near tick 1,800 and compares the authoritative JSON before and after.
The per-match JSON covers rejections, production and losses by camp
and kind, logistics and power, infrastructure recovery, and traffic.
A stall is counted when an active route is blocked for at least
100 ticks. The report distinguishes these delays from the
controlled passage checks, which require every eligible actor to
complete.

```bash
dotnet build game/IronDominion.Game.csproj -c Debug
"$GODOT_BIN" --headless --path game --editor --import
scripts/validate-g1.sh /tmp/iron-g1
```

## Measured Godot matches

All ten matches reached a result. Blue recorded five victories and
five defeats. There were zero timeouts or crashes. Every pause-menu
save matched the authoritative state after restoration. Paired camp
quantities are Blue / Orange. A blockage is an active route with at
least 100 consecutive blocked ticks. The last column gives the maximum
number of such routes observed at once and the number still blocked
when the match ended.

| Opening and seed | Result | Tick / simulation time | Units trained | Units lost | Structures lost | Cargo delivered | Supply collected | Truck idle ticks | Low-power seconds | Blocked routes peak / final |
| --- | --- | --- | --- | --- | ---: | --- | ---: | --- | --- | --- |
| Economy 11 | Blue defeat | 10982 / 9:09.10 | 24 / 14 | 16 / 7 | 3 | 3600 / 4600 | 8400 | 2635 / 2486 | 27 / 29 | 2 / 0 |
| Economy 28 | Blue defeat | 5967 / 4:58.35 | 10 / 14 | 2 / 6 | 1 | 1000 / 2100 | 3300 | 1131 / 1163 | 30 / 29 | 1 / 0 |
| Infantry 11 | Blue victory | 6497 / 5:24.85 | 14 / 9 | 6 / 1 | 1 | 1600 / 2200 | 3900 | 1041 / 1301 | 52 / 29 | 4 / 1 |
| Infantry 73 | Blue victory | 6497 / 5:24.85 | 14 / 9 | 6 / 1 | 1 | 1600 / 2200 | 3900 | 1041 / 1301 | 52 / 29 | 4 / 1 |
| Armor 11 | Blue defeat | 5353 / 4:27.65 | 8 / 12 | 1 / 4 | 1 | 800 / 1900 | 2900 | 680 / 934 | 75 / 29 | 2 / 0 |
| Armor 28 | Blue victory | 7379 / 6:08.95 | 12 / 12 | 4 / 4 | 2 | 2400 / 2800 | 5500 | 1225 / 1560 | 54 / 29 | 3 / 0 |
| Defense 11 | Blue defeat | 6845 / 5:42.25 | 13 / 8 | 6 / 0 | 1 | 1200 / 2400 | 3800 | 1239 / 1544 | 77 / 29 | 3 / 1 |
| Defense 73 | Blue defeat | 15163 / 12:38.15 | 11 / 42 | 3 / 35 | 3 | 3100 / 6200 | 9500 | 3441 / 3187 | 52 / 29 | 5 / 0 |
| Research 11 | Blue victory | 13693 / 11:24.65 | 20 / 12 | 13 / 4 | 2 | 800 / 5400 | 6600 | 8167 / 3691 | 81 / 29 | 4 / 2 |
| Research 28 | Blue victory | 13693 / 11:24.65 | 20 / 12 | 13 / 4 | 2 | 800 / 5400 | 6600 | 8167 / 3691 | 81 / 29 | 4 / 2 |

The matrix recorded zero immediate command rejections and 195 delayed
failures after an accepted attack exhausted its firing search. The
failure totals include both camps and both sides of the save/load.
After reloading, there were 8,980 path probes, 878 deferrals and 140
successful firing approach recoveries. Trucks delivered 52,100 credits
and recorded 21 failed dock assignments across the full matches.
In five runs, one or two routes were still blocked when the match ended.

| Opening and seed | Unreachable firing searches | Path probes / deferrals / recoveries | Idle trucks at finish | Failed dock assignments | Cargo lost | Rebuilt military facilities |
| --- | ---: | --- | ---: | ---: | ---: | --- |
| Economy 11 | 22 | 1198 / 112 / 18 | 0 | 0 | 0 | Orange Barracks ×2 |
| Economy 28 | 12 | 630 / 73 / 20 | 0 | 0 | 0 | — |
| Infantry 11 | 7 | 323 / 28 / 9 | 0 | 0 | 0 | — |
| Infantry 73 | 7 | 323 / 28 / 9 | 0 | 0 | 0 | — |
| Armor 11 | 3 | 256 / 29 / 7 | 0 | 0 | 0 | — |
| Armor 28 | 6 | 579 / 32 / 3 | 0 | 7 | 0 | Orange Barracks ×1 |
| Defense 11 | 25 | 529 / 66 / 7 | 0 | 1 | 0 | — |
| Defense 73 | 37 | 2278 / 194 / 25 | 0 | 1 | 0 | Blue TankFactory ×2 |
| Research 11 | 38 | 1432 / 158 / 21 | 0 | 6 | 0 | Orange Barracks ×1 |
| Research 28 | 38 | 1432 / 158 / 21 | 0 | 6 | 0 | Orange Barracks ×1 |

Match durations ranged from 4:27.65 to 12:38.15
in simulated time. The commanders choose production and issue
scouting or assault orders every 40 ticks. An economy force can push
as soon as three ground attackers are available, and the last HQ
ends the match immediately. Uncontested attacks can therefore finish
far earlier than a human playtest. The scripted results leave the
15–35 minute human target open. No match timer or balance change
was added to extend these runs.

## G1 checklist

- Release build, xUnit, Godot suite and legacy Golden Match verified.
- Windows x64 archive, license files, runtime, source revision and
  checksum verified on the cloud host.
- Opposing infantry and trucks, conservation, restore and passage
  cleanup verified in the controlled fixtures.
- Native Windows execution, physical GPU timing and a complete human
  match remain pending.
- Weighted human score and gameplay blocker review remain pending.
