# Advanced movement and formations

Launch Iron Dominion with `-- --advanced-combat` to enable advanced
combat and movement on Desert Outpost. Add `--scenario logistics_depot`
to use the same profile on Logistics Depot. The unflagged game uses
the original movement and combat. The benchmark switch keeps the older
workloads comparable by using their original movement rules.

## Controls and Windows playtest

From an extracted Windows x64 build containing Sprint 5, open the
folder in PowerShell and launch the executable.

```powershell
.\IronDominion.exe -- --advanced-combat
```

Select a group, pick **Line**, **Column**, **Wedge**, **Box** or **Spread**
from the formation dropdown under the profile label, and right-click
terrain. The arrow shows the travel direction. Green marks show
assigned destinations and gold marks show requests waiting on the
path budget. The notice gives moving, blocked and pending counts.
Hold and Attack Move retain their existing controls.

Try a tank and infantry together around a ridge, then order them near
a map edge. Build an airport and add a recon helicopter to the
selection. Ground and air plan separate destinations. Next, save
during a crossing, resume and load, then compare where the group
finishes. A historical advanced-format save appears in the same
advanced slot and upgrades when saved. The Windows procedure is
provided for a manual check.

## Profiles and spacing

[MovementContent.json](../../src/IronDominion.Infrastructure/Content/MovementContent.json)
uses schema 1 and stable unit IDs from the combat content catalog. Each
entry supplies a positive footprint radius in meters and a formation
role. Vanguard shifts forward in the assignment ordering, support
shifts back and line units use the neutral bias. The loader checks that
every playable catalog ID has one movement profile. Unit speeds and
suppression multipliers still come from the existing catalog.

| Unit | Radius in meters | Formation role |
| --- | ---: | --- |
| Rifle squad | 0.85 | Line |
| Engineer squad | 0.85 | Support |
| Anti-tank squad | 0.90 | Line |
| Tank | 3.30 | Vanguard |
| Mobile air defense | 2.50 | Support |
| Recon helicopter | 2.30 | Line |

Each shape has a nonnegative space between its largest unit diameters.
The defaults use a 1 m gap for Line, Column, Wedge and Box, and 3 m for
Spread. Spread staggers alternate rows. Slots are centered around the
clicked destination before boundary correction and reachability fallback.
A single-unit move uses the destination directly. The multi-unit
assignment uses projected travel distance, role, lateral order and ID.
It uses sorting and a band sweep with O(n log n) cost.

## Routing, congestion and persistence

An unauthorized or invalid selection fails before any actor is queued.
For an eligible actor the planner tests its slot and up to 12 nearby
alternatives in a fixed order. Reservations check ground and air
independently. Ground actors can follow routes with shared choke points
and reserve separate endpoints. Individually rejected or pending
actors keep their previous orders. Accepted moves replace focus and
repair state. Hold, accepted focus or repair commands, a replacement
move, or destruction discard the affected superseded requests.

The movement path budget defaults to 24 requests per simulation tick.
It covers player and AI formation route assignment and ground formation
recovery routes. Existing focus and repair approaches, AI walkability
probes, production exits and the unchanged legacy system use their
existing query schedules. When geometry blocks a route, the existing
navigation adapter validates each step and the recovery work uses the
same budget. After a path attempt, that actor waits at least 20 ticks
before its next recovery attempt.

Ground traffic uses swept-radius checks against spatial candidates.
Waiting actors get earlier turns and ties rotate with the simulation
tick. Followers wait behind actors traveling in the same direction.
The coordinator tries lateral yielding and a bounded detour around
blocking ground actors. Formation width contracts as independently
routed units queue through a narrow passage, and units recover the
original slots once they leave it. The coordinator can still stall
when opposing groups fill both ends of a single-lane passage. It has
no corridor-wide reservation or retreat order, so players may need
to stagger entry or back one group out. Air traffic is separate and
uses direct in-bounds paths.

Format 9 stores pending slot requests, per-actor retry progress and
accepted destination, wait and recovery state alongside the existing
waypoints and combat checkpoint. The game rebuilds the spatial index
and reservations on load. Format 8 keeps its existing routes and
begins with empty formation state. Format 7 continues to open in the
legacy profile. See [ADR-010](../03-ARCHITECTURE.md#adr-010-formation-routing-and-format-9).


## Sprint 7.1 narrow routes

Author a straight walkable opening between parallel obstacle faces and
keep a wider approach at each end. The adapter recognizes face gaps
from 1.5 through 7 m with at least 2 m of longitudinal overlap.
Coordination starts when opposite routes cross the opening and the
gap cannot accommodate two actors of the relevant width. Off-axis
staging queues require room outside the passage. Ground
actors retain separation and route clearance; aircraft are unaffected.
A permanently occupied passage or blocked staging area can still need
manual traffic management. See [ADR-013](../03-ARCHITECTURE.md#adr-013-directional-passages-and-bounded-route-retries).
