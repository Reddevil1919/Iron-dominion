# Combat system
WeaponDefinition: ID, damage type, base damage, min/max range, cooldown ticks, targeting domains, delivery mode, optional splash radius and falloff. ArmorDefinition: ID and per-damage-type rational multipliers. UnitDefinition references weapons; weapon state holds next ready tick and target. Initial types rifle, cannon, anti-armor, anti-air, indirect.
## Tick resolution
After movement, acquire visible compatible targets using spatial index, stable distance/ID tie-break. Validate line of sight (indirect weapon explicitly exempt), range and cooldown. Emit ShotFired; instant hits or deterministic projectile impact event at scheduled tick. Collect damage, apply armor then directional cover, round with specified existing rule; resolve simultaneously and publish destruction once. Apply suppression only to configured eligible squads. Splash uses stable target order and no friendly fire initially. Visual projectile is not authority.
Air recon targetable by AA, ground-only weapon cannot target air. Multiple weapons have independent cooldowns; no attack command for unarmed units. Last seen locations are not live target coordinates.
## Tests
Domain matrix, mixed weapon targeting, air/ground legality, minimum range, cover direction, simultaneous kills, splash boundaries, deterministic seed and save/load of pending impacts. Legacy rifle/tank numbers and golden replay remain compatible until explicit version transition.
## Balance
Tune time-to-kill and cost effectiveness by matchup. No arbitrary hidden bonuses. Expose tooltip strengths and weaknesses. Visual and audio signals follow events, gated by fog.
