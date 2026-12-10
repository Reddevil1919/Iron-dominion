# Economy and logistics
Retain integer credits and sector capture. Introduce supply nodes with finite stock, depots and autonomous trucks. State machine: Idle -> ToSource -> Loading -> ToDepot -> Unloading -> Idle. Reserve available source capacity at load; release on cancellation/destruction. Deposit credits only on successful unload at living allied depot; no negative stock or double credit. Reassign on depot destruction or blocked route, expose idle alert.
Initial hypothesis: truck capacity 100, load/unload 3s, node stock 5000, sector +2/s, reduced HQ safety income 2/s; tune travel and prices together. Starting resource access must be symmetric in travel time. No individual fuel/ammo simulation.
Power is capacity: completed generators add supply; buildings consume. Deficit slows production/research deterministically (proposed 50% progress) and disables designated advanced capabilities, never traps the player without recovery. Construction consumes credits once; cancellation policy explicit; blocked placement costs nothing. Builder recovery from HQ.
## Tests
Conservation across loading, unloading, destruction and save/load; depleted node, contested route, blocked exit, energy changes during production, refunds, insufficient funds. Metrics: credit sources, idle trucks, wasted income, time to first expansion, comeback rate. Keep legacy passive-only mode.

## Sprint 6 implementation

Desert Supply is the playable economy profile. Choose an investment in
logistics, infantry, armor or research using the same credits. Brownouts
halve production and research. HQ builder recovery and on-site
construction continue during a power deficit. The original profiles
retain their passive economies. See the
[authoring and playtest guide](20-ECONOMY-AUTHORING.md).
