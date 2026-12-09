# Map and scenario system
ScenarioDefinition: id, version, bounds, terrain asset, navigation layers, spawn slots, roster templates, cover zones/directions, obstacles, resource nodes, sectors, victory rules and camera defaults. Store gameplay geometry in validated data; presentation reads same coordinates. Godot scene provides art/adapter, not authority. ScenarioLoader validates IDs, bounds, accessible spawn/exit and legal starting positions. Legacy depot is first converted fixture.
G1: 128m legacy and 256m prototype. G2: 256–512m standard maps. G3: desert, urban, bridge, snow, harbor, plains; 1024m experimental only after performance gate. Terrain height and bridge traversal require explicit navigation support; no arbitrary elevation assumptions.
## Editor pipeline
Author map in Godot/Blender, export scenario metadata, validate with headless tool, package original assets and licenses. Map preview, spawn count, faction restrictions and deterministic map hash. Skirmish setup selects map, faction, difficulty, seed.
## Acceptance
Load two maps without code changes; save identifies scenario version/hash; identical map state after reload; no unreachable starting supply or factory exits; comparable travel times for opposing spawns; fog and minimap align with world coordinates.

## Sprint 3 implementation

Logistics Depot and the 256 × 256 m Desert Outpost load through the same
scenario registry. Launch Desert Outpost with `-- --scenario desert_outpost`.
Both maps retain their own save slots and use the current flat ground
navigation, AI and victory rules. The full scenario editor, lobby selector
and elevation support remain future work.

See the [scenario authoring guide](18-SCENARIO-AUTHORING.md) and
[ADR-008](../03-ARCHITECTURE.md#adr-008-versioned-battlefields-and-deterministic-spatial-candidates).
