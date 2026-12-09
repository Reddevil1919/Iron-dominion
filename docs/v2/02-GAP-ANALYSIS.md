# Gap analysis — static audit
Baseline tree/commit 9fd2d73fa50ada52a87136ce8f9de7450ff8d984. No fresh runtime or test execution in this review. See ../IMPLEMENTATION_STATUS.md via repository root IMPLEMENTATION_STATUS.md for historical verification (177 xUnit, 24 headless scenarios in rifle/cannon milestone; billing blocked CI).
| Finding | Evidence | Priority / action |
|---|---|---|
| Hardcoded two-player roster/map | game/Scripts/Battlefield.cs SetUpUnits | P0 scenario loader, preserve legacy |
| AI fixed cap 2 tanks/4 infantry, attack threshold 4 | src/IronDominion.AI/EnemyCommander.cs | P0 configurable budgets, G1 opponent |
| Limited combat attributes | Domain/Configuration/UnitDefinition.cs | P0 data-driven weapons/armor |
| Air targets rejected | Simulation/UnitCombat.cs OrderAttack | P0 domain targeting |
| Group move all-or-nothing, 9m grid | Simulation/UnitMovement.cs Plan | P0 partial success and formations |
| HQ/sector passive economy | Simulation/PlayerEconomy.cs | P0 active supply |
| Four unit kinds, five building kinds | Infrastructure/Configuration/DefaultGameConfiguration.json | P1 content expansion |
| Godot-dependent navigation | docs/03-ARCHITECTURE.md | P0 preserve adapter, document determinism limits |
| Software-rendered FPS not representative | docs/09-PERFORMANCE.md | P0 physical GPU baseline |
| Synthesized audio and exit warnings | IMPLEMENTATION_STATUS.md | P1 reproduce cleanup, improve sound |
| GDD excludes aircraft/research now present | docs/01-GDD.md | P0 reconcile docs |
| Multiplayer/campaign not implemented | repository tree and GDD | P2 separate design |
## Strengths
Pure C# simulation, ordered 20 Hz ticks, integer credits, checkpointing, golden match replay tests, coverage of construction/repair/fog/production. Keep these intact.
## Exit
Each P0 finding has a ticket, reproducible baseline, owner, acceptance test and regression comparison. Do not treat static audit as graphical verification.
