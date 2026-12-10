# Combat system
WeaponDefinition: ID, damage type, base damage, min/max range, cooldown ticks, targeting domains, delivery mode, optional splash radius and falloff. ArmorDefinition: ID and per-damage-type rational multipliers. UnitDefinition references weapons; weapon state holds next ready tick and target. Initial types rifle, cannon, anti-armor, anti-air, indirect.
## Tick resolution
After movement, acquire visible compatible targets using spatial index, stable distance/ID tie-break. Validate line of sight (indirect weapon explicitly exempt), range and cooldown. Emit ShotFired; instant hits or deterministic projectile impact event at scheduled tick. Collect damage, apply armor then directional cover, round with specified existing rule; resolve simultaneously and publish destruction once. Apply suppression only to configured eligible squads. Splash uses stable target order and no friendly fire initially. Visual projectile is not authority.
Air recon targetable by AA, ground-only weapon cannot target air. Multiple weapons have independent cooldowns; no attack command for unarmed units. Last seen locations are not live target coordinates.
## Tests
Domain matrix, mixed weapon targeting, air/ground legality, minimum range, cover direction, simultaneous kills, splash boundaries, deterministic seed and save/load of pending impacts. Legacy rifle/tank numbers and golden replay remain compatible until explicit version transition.
## Balance
Tune time-to-kill and cost effectiveness by matchup. No arbitrary hidden bonuses. Expose tooltip strengths and weaknesses. Visual and audio signals follow events, gated by fog.

## Sprint 4 advanced combat

From a built Godot project, launch the advanced profile with the command
below. Desert Outpost is its default map. Add `--scenario logistics_depot`
to play the same rules on the depot. Launch without `--advanced-combat`
to play the original rules. The HUD labels the advanced profile and
each map has a dedicated advanced save slot.

```bash
"$GODOT_BIN" --path game -- --advanced-combat
```

Select your barracks for the Anti-Tank Squad. Select your tank factory
for Mobile Air Defense. Use the standard selection and movement orders
and right-click a visible compatible enemy to focus fire. Build an
airport to produce reconnaissance helicopters. A mixed selection with
an incompatible weapon or an unarmed unit rejects the focus order
without changing existing orders. Air defense can fire on recon
helicopters. The ground-only weapons in this profile engage ground
targets. Observation, ownership and line of sight apply to both player
and AI targeting.

| Unit | Producer | Credits | HP | Training | Ground speed |
| --- | --- | ---: | ---: | ---: | ---: |
| Anti-Tank Squad | Barracks | 200 | 320 | 240 ticks / 12 s | 3.6 m/s |
| Mobile Air Defense | Tank factory | 350 | 450 | 360 ticks / 18 s | 3.8 m/s |

| Weapon | Damage before modifiers | Range (m) | Cooldown (ticks) | Delivery and target |
| --- | ---: | --- | ---: | --- |
| Rifle burst | 10 | 0–12 | 20 | Instant, ground |
| Tank cannon | 45 | 0–16 | 40 | Instant, ground |
| Tank coaxial burst | 8 | 0–11 | 15 | Instant, ground |
| Anti-tank rocket | 50 | 4–20 | 55 | Ground, 12 ticks in flight, fixed point |
| Guided air-defense shot | 45 | 3–30 | 35 | Air, 10 ticks in flight, tracks living target |

| Armor | Rifle | Cannon | Anti-tank | Anti-air | Explosive |
| --- | ---: | ---: | ---: | ---: | ---: |
| Infantry | 1 | 0.55 | 0.12 | 0.15 | 1 |
| Light armor | 0.2 | 1.4 | 1.65 | 0.4 | 1 |
| Heavy armor | 0.1 | 1 | 2 | 0.2 | 0.75 |
| Aircraft | 0 | 0 | 0 | 2 | 0.25 |
| Structure | 0.3 | 1 | 0.65 | 0 | 1.15 |

These are provisional gameplay values. At 15 m on open terrain the
anti-tank squad can defeat a lone tank. At 8 m rifle infantry counters
the anti-tank squad. Cover, initial distance, numbers, manual movement
and available firing arcs can change the outcomes. The original tank
has one cannon and retains the original neutral damage behavior.

Ranges and splash are checked in the ground plane. Line of sight uses
the entities' altitudes where relevant. Splash affects compatible
enemy entities within 2.5 m of the rocket's locked aim point, with
linear falloff to 30% at the inclusive boundary. Allies never take
splash damage. Multiply base damage by armor, eligible directional
cover, and falloff, then round once to nearest with midpoint away from
zero. Positive damage to surviving cover-capable squads triggers the
existing suppression timer. A delayed projectile survives its
shooter. A fixed aim point remains valid after target death. A tracked
shot against a destroyed target has no direct damage and uses the
original aim point for any authored splash.

The enemy can queue one counter at a decision when it observes armor
or an aircraft, has the credits, and has the matching idle producer.
It uses normal queued commands and visible contacts. The advanced
profile uses original procedural models and existing shot/impact
audio. Its weapon and impact events drive presentation independently
of the authoritative damage state.
