# Desert Supply economy and logistics

Start a built Godot project from the repository root.

```bash
"$GODOT_BIN" --path game -- --profile economy
```

For a Windows x64 build that contains Sprint 6, extract the archive and
run the executable from PowerShell.

```powershell
.\IronDominion.exe -- --profile economy
```

Other launch profiles are `--profile legacy` (the unflagged default)
and `--profile combat` (equivalent to the existing `--advanced-combat`).
The economy profile includes advanced combat and formations. It uses
Desert Supply and a separate save slot. Sprint 7 writes format 11
and can load Sprint 6 format-10 saves in the same slot. The older profiles
still open compatible format-7 through format-9 saves.

## Playtest route

1. Open **Construction** and place a Supply Center between the HQ and
   western stockpile. The starting builder finds a work position and
   constructs the site. A site outside the build zone or overlapping a
   unit, reserve, or structure displays the rejection and costs nothing.
2. Select the center and queue a Supply Truck. Observe the **LOW** power
   indicator and build a Power Plant. The truck queue progresses at full
   speed once supply meets demand.
3. Select the truck and right-click a visible stockpile. Right-click a
   friendly Supply Center to prefer its dock. Cargo and loading or
   unloading status appear on the truck and in the selection readout.
   Select a visible stockpile to inspect available and reserved stock.
4. Save while the truck is carrying cargo and load that save. Confirm
   that the cargo reaches the depot and adds credits once. Move or hold
   the truck to suspend collection. **Resume collection** restarts it
   with any retained cargo.
5. Build a Barracks for early infantry pressure, a Tank Factory for
   armored development, or a Research Center for Workshop tooling.
   Contest the center and the two remote reserves once the opening is
   secure.

The corridor between a reserve and the nearest viable depot matters.
Leave the factory and depot exits clear and avoid positioning a parked
vehicle on a loading point. The Windows procedure remains a manual
playtest.

## Content and balance

[Desert Supply](../../src/IronDominion.Infrastructure/Scenarios/desert_supply.json)
uses the Desert Outpost terrain, its five sectors and mirrored zones.
Each camp starts with one HQ, builder and rifle squad, 2,000 credits,
2 credits/s from a living HQ and 2 credits/s per captured sector.
The builder starts about 24.2 m from its home stockpile center.
Each reserve holds 5,000 credits. The two home reserves and the
contested central and north/south reserves are authored in the scenario.

| Definition | Credits | HP | Duration | Other values |
| --- | ---: | ---: | ---: | --- |
| Supply Truck | 250 | 350 | 300 ticks | 6 m/s, light armor, unarmed |
| Construction Bulldozer | 200 | 350 | 240 ticks | 4 m/s, light armor, unarmed |
| Supply Center | 400 | 900 | 360 ticks | 12 × 10 m, draws 10 power |
| Power Plant | 300 | 800 | 300 ticks | 10 × 8 m, supplies 100 power |

[Catalog](../../src/IronDominion.Infrastructure/Content/EconomicContent.json),
[movement profiles](../../src/IronDominion.Infrastructure/Content/EconomicMovement.json),
and [economic rules](../../src/IronDominion.Infrastructure/Content/EconomicRules.json)
use stable IDs and independent fingerprints. Power values list
`[supply, demand]`. HQ draws 0. Barracks draws 15, the Tank Factory 30,
the Airport 40, and the Research Center 25. New infrastructure changes
power on its completion tick, after combat and before research and
production advance. Each consumer earns two half-tick units of work per
normal tick and one during a deficit. The unused half-tick persists in
a save. Bulldozer production and construction work run at full speed.

Author stockpile IDs and interaction radii in the scenario. Provide
space for a ground unit at one or more cardinal points just outside
the display stockpile. Place supply centers where the approach and
13 m service ring stay accessible. Stockpile art is a picking and
visibility surface. Terrain and authored obstacles govern movement.
Static geometry and loaded entity positions are shared between the
simulation and Godot adapters.

## Accounting, recovery and limits

On each tick, trucks try a discovered reserve or allied center by
preference, distance and stable ID. At most one truck reserves a
source or one depot at a time. The source quantity is held on dispatch
and committed at the end of 60 loading ticks. A moving truck retains
cargo until it completes 60 unloading ticks at a living allied center.
Cancellation releases uncommitted quantities. Destroying a loaded truck
loses the load. If a depot falls the truck keeps its cargo and tries
another center. A full credit balance delays delivery.

Initial stock equals available stock plus reserved stock plus cargo
aboard living trucks plus total delivered plus cargo lost. Passive HQ
and sector income sit outside this invariant. Per-player income,
deliveries, work intervals, and cargo loss are tracked independently.
Only stocks surveyed by friendly vision enter the observed logistics
state. The HUD shows selected stock only while its reserve is visible.

A valid site reserves its price once and blocks its footprint immediately.
One builder works at a time. Idle builders automatically try the oldest
site, or can be assigned by right-clicking a friendly site. A builder
that dies or leaves pauses the work. A replacement continues from the
saved progress. Click a site and choose **Cancel construction** to
receive half its remaining work value, rounded down. A living HQ can
train a replacement throughout a brownout. A destroyed last HQ still
ends the match. Enemy control can deny workers access to a site or finish
off a replacement before it arrives.

Trucks and builders use the existing formation path budget and
separation logic. One reservation per dock bounds loading contention.
The Sprint 5 single-lane opposing-flow deadlock remains. Keep the
initial loading areas open and stage the second direction outside very
narrow passages. [Traffic follow-up #60](https://github.com/Reddevil1919/Iron-dominion/issues/60).
