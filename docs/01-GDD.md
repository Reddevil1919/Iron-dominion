# Game Design Document — current depot skirmish

The [V2 design](v2/01-GAME-DESIGN-V2.md) describes a future skirmish, including different starts and victory rules. This document describes the existing depot and its compatibility fixture.

## Vision and pillars
Iron Dominion is an original contemporary military RTS. **Pillars:** (1) meaningful base/economic choices, (2) squad-level tactical positioning, (3) clear counterplay and readable information, (4) responsive controls.

## Audience, platform, camera
PC Windows, keyboard/mouse, single-player. Isometric 3D camera with edge/WASD pan, right-button drag and wheel zoom. 15–25 minute match aspiration.

## Core loop
Scout → capture sectors → gain credits → build/produce → maneuver behind cover → contest territory → assault HQ.

## Match setup and victory
Two symmetric factions; 128×128m arena, three neutral sectors, each player has one HQ, one barracks, one tank factory, two infantry squads and one tank. Starting credits: 500. A player loses when their last completed HQ is destroyed. If both players lose their last completed HQ in the same tick, the match is a draw. Pause/restart supported.

## Player interactions
Left click selects entity; drag selects units; Shift adds/removes; Ctrl+1–9 assigns control groups; right-click ground moves; right-click visible enemy attacks; Shift+A then a ground click gives attack-move; H holds position; B opens construction menu. With engineers selected, the pointer becomes a wrench over a friendly tank. Right-clicking a damaged friendly tank orders the repair. Shift order queues are planned for V2.

## Units
- Infantry squad: 4 soldiers rendered together, **one gameplay entity** with shared HP (400), speed 4m/s, range 12m, 10 damage/shot, 1 shot/s, 100 credits, 8s training. Benefits from cover.
- Tank: 600 HP, speed 3m/s, range 16m, 45 damage/shot, 0.5 shots/s, 500 credits, 20s training. Ignores infantry cover bonus only if attack has an explicit anti-cover tag (not in MVP).
- Engineer squad: four specialists, 300 shared HP, speed 4 m/s, 150 credits, 10 seconds to train. Their role is tank repair. They approach a friendly tank and restore 30 HP per second in range and line of sight, up to maximum health.
- Recon helicopter: unarmed scout with 250 HP, speed 12 m/s, 55 m vision, 180-credit cost and 12-second training. It uses the airport exit and takeoff sequence. Ground combat currently cannot target it.
- Combat units auto-acquire visible enemies in range. An eligible ordered target takes priority.

## Buildings
The HQ has 1,500 HP and supplies the base income of five credits per second. A barracks has 700 HP and one shared queue for infantry and engineers. A tank factory has 1,000 HP and trains tanks. New depot matches start with all three buildings for each faction. Players can add buildings in their construction zones, including one reserve HQ. An airport trains recon helicopters. A completed research center offers Workshop tooling for 200 credits and 15 seconds, raising repair from 30 to 35 HP/s after completion. If its assigned center is destroyed, the player may resume the paused research at another center without paying again.

## Economy and territory
Three capturable sectors. Infantry captures an uncontested sector by standing within 6m for 10s; enemy presence pauses capture and can reverse progress. Captured sector grants +2 credits/s. Income accrues in integer credits using fixed-point accumulator; no floating-point currency. The HUD shows sector ownership. The minimap is planned for V2.

## Cover and combat
Marked cover zones apply a 0.7 incoming-damage multiplier to infantry inside
when the attacker lies within 45° of the protected side. A damaging hit
slows surviving infantry to 65% speed for 1.2 seconds. Repeated hits
refresh the timer. Engineers use the same cover and suppression rules.
Additional flanking bonuses and destructible cover
are future work. Line of sight blocked by marked solid obstacles; shots require visibility and line of sight. No friendly fire in MVP. Cooldown is tick-based. Damage rounded using an explicit deterministic rule (round half away from zero).

## AI
Rules/utility hybrid: produce units when affordable, capture nearest neutral sector, defend HQ when threatened, attack enemy HQ when force threshold met. Decision every 40 ticks. AI must respect fog-of-war visibility.

## Presentation
The first art pass depicts a contemporary logistics depot and fictional forces. The [art direction](10-ART-DIRECTION.md) describes the battlefield, unit silhouettes and movement. Feedback: selection ring, health bars, attack effects, capture progress, build queue, economy, end-game overlay. Synthesized positional combat and repair sounds and depot ambience have separate volume controls.

## Explicit exclusions
Online multiplayer, armed aircraft, anti-air combat, naval units, a general tech tree, hero abilities, physics destruction, realistic ballistics, advanced formations, procedural campaigns, monetization and historical factions.

## Balance and analytics
Track match length, income by source, units produced/lost, sector control duration, damage dealt, AI victory rate. Tune from telemetry rather than assumptions.
