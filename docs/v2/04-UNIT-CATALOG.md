# Unit and building catalog
The proposed catalog below lists initial balance hypotheses. The shipped depot uses the existing balance in the [format-2 content catalog](17-CONTENT-AUTHORING.md), with durations authored as ticks. G1 roles are shared by both teams.
| ID | Role | Credits | HP | Train s | Counter / limitation |
|---|---|---:|---:|---:|---|
| rifle | infantry | 100 | 400 | 8 | anti-infantry; weak armor |
| engineer | repair | 150 | 300 | 10 | no attack |
| builder | construction | 200 | 350 | 12 | no attack |
| supply_truck | collection | 250 | 350 | 15 | no attack |
| at_squad | anti-armor | 200 | 320 | 12 | vulnerable rifle |
| scout_car | recon | 300 | 400 | 15 | light armor |
| tank | armor | 500 | 600 | 20 | anti-armor vulnerable |
| aa_vehicle | anti-air | 350 | 450 | 18 | weak vs tank |
| recon_heli | air recon | 180 | 250 | 12 | no attack; targetable by AA |
| mortar | indirect | 350 | 300 | 18 | minimum range and fragile |
G2 candidates: transport, heavy tank, attack helicopter, drone, machine-gun squad, self-propelled artillery. G3 target 12–15 roles per faction including support; unique roster size contingent on art budget.
Buildings: HQ, barracks, factory, airport, research center (existing); supply depot, power plant, radar, bunker, AA emplacement, workshop (new). Definitions include footprint, build time/cost, armor, energy, production list, prerequisites, asset and rally metadata.
## Schema
Stable string ID, faction eligibility, category, target domain, movement profile/radius, cost, HP, build ticks, vision, weapon IDs, ability IDs, prerequisites, asset key. IDs unique; reject invalid references, negative costs and missing fallback assets. Preserve old UnitKind mapping for migration until legacy fixture is retired. Verify every producer has valid exit and every unit a counter.
