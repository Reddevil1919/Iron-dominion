# Game design V2
## Match loop
Scout -> secure supply -> choose build order -> produce complementary units -> contest sectors -> tech up -> attack or defend -> victory. The proposed V2 default skirmish starts with HQ, builder, scout infantry, initial credits and accessible supply. Retain the authored depot as the legacy regression fixture described in [ADR-006](../03-ARCHITECTURE.md#adr-006-depot-and-replay-compatibility). Test alternative starts.
Opening (0–5 min): establish economy and scout. Midgame (5–15): expand, counter and contest. Late game: advanced units and decisive engagements; avoid infinite stalemate.
## Rules
Credits are integer; energy is capacity, not currency. Commands are accepted only by authoritative simulation. All actors respect ownership, visibility, prerequisites and cooldown. Friendly fire off in initial skirmish. Infantry remains one gameplay squad with visual members. Ground units respect obstacles; aircraft use explicit target domains. HQ destruction remains legacy victory; new standard victory eliminates designated command structures after configurable grace period. Simultaneous elimination is a draw. Define surrender, restart and match summary.
## Controls
Click/drag select, shift toggle/queue, control groups, contextual right click, attack move, stop, hold position, patrol, rally point, camera bookmarks, minimap. Queue cancellation refunds unspent fraction only (initial hypothesis 100% for waiting, 50% for active); no duplication. Mixed selection exposes compatible commands.
## Validation
Test openings (rush, expand, tech), comeback options and no dominant build. Record match length, resources, idle production, unit losses, surrender and player feedback. Tutorial teaches orders, economy and counters. Playtest gates before adding content.

## Desert Supply opening

The economy profile adds finite reserves and makes the opening build
order a choice between securing supply, creating military pressure and
investing in research. Both camps start with a builder, rifle squad
and HQ. Use a Supply Center and trucks to fund expansion, then protect
their approaches. Electrical power and worker availability are
independent constraints. See [Desert Supply](20-ECONOMY-AUTHORING.md).
