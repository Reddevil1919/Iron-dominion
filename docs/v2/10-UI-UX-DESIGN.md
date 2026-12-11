# UI/UX
HUD: top bar credits/income, energy, timer, alerts; bottom left interactive minimap; center selection cards/health/rank; right contextual grid with hotkeys, costs, requirements, queues and progress. Minimap displays explored terrain, own units, visible enemy contacts and sectors only; click pan, contextual right-click order. No hidden information. Camera drag and existing controls preserved; configurable keyboard bindings, UI scaling and colorblind-friendly identifiers.
Commands: select, additive, group recall, attack move, stop, hold, queue, rally, patrol, repair, construct, cancel. Mixed selections show compatible subset with explicit feedback for rejected actors. Tooltips explain locked items and counter role. Alerts link to camera focus and are rate-limited. Menus: main, skirmish setup, options, pause, results; settings persist independently of match.
## Acceptance
960x540 minimum smoke, 1080p and 1440p real display checks; no clipping or inaccessible controls. Minimap click transforms tested at map edges and camera zoom. No mouse orders through UI. Keyboard-only common orders, remapping conflict feedback, audio settings persistence. Tutorial completion under 15 min is a playtest target, not claim.

The advanced-match formation dropdown and destination feedback are
documented in the [movement guide](19-MOVEMENT-AUTHORING.md#controls-and-windows-playtest).

## Sprint 7 controls

The tactical map is available on every battlefield. Its scale follows
the scenario bounds, with letterboxing for rectangular maps. Left-click
or drag to pan. Right-click to issue the same contextual order as on
the battlefield. With Attack Move armed, click the map to issue the
order. Dots show squads and vehicles, squares show friendly buildings,
crosses show visible enemies or allied rally points, and rings mark
sectors and alerts. The camera outline follows zoom. Surveyed reserves
stay marked and disclose stock only while visible. Tactical markers
come from the local player's observation.

Desert Supply displays credits, passive income, recent deliveries,
power and the match timer at the top. The selection card shows group
composition, health and orders. Move, Attack and Repair arm a pointer
order. Stop / Hold clears the current order. Units still defend
themselves with existing automatic fire. Compatible members of a mixed
selection can focus a visible target. Unarmed units keep their orders.
Use the existing Construction button or **B**, and **R** to turn the
preview in 90° steps. Select a Supply Truck to resume collection or use
a contextual click on a surveyed source or an allied depot.

A producer can accept up to eight orders. Select a queue row to cancel
it, or use Set rally and choose terrain on either map. A completed unit
dispatches only after its exit clears. A brownout slows training and
research, with the existing HQ builder exception. The lower-left
alert stack links to visible local events and friendly actors.
Persistent alerts repeat at most once every 12 simulation seconds for
each alert type or exhausted reserve.

Match setup is available from the battlefield and the pause or result
menu. Desert Supply selects Active economy. Logistics Depot and Desert
Outpost offer Legacy or Advanced combat and formations. The original
direct launch and arguments remain supported. Restart keeps the chosen
map and rules. Resume selects that map and profile's existing save slot.
Volume, UI scale and the Hold shortcut persist in a separate user
configuration file. Camera, build and Attack Move bindings remain fixed.
UI scaling is capped when the window is small. Patrol, shift-queued
waypoints and rebinding every command are deferred.


## Sprint 7.1 feedback

A focused attack can wait briefly for the shared path budget. If the
simulation cannot find a valid firing position, it reports the
failure. A newly trained unit can wait briefly at the production exit
for a rally route. The HUD reports expiry if the rally cannot be
reached. Stop and manual replacement orders cancel an outstanding
rally. An actor stopped inside a reserved passage first clears its
mouth so that opposing traffic can proceed.
