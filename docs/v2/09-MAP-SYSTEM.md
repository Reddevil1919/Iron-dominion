# Map and scenario system
ScenarioDefinition: id, version, bounds, terrain asset, navigation layers, spawn slots, roster templates, cover zones/directions, obstacles, resource nodes, sectors, victory rules and camera defaults. Store gameplay geometry in validated data; presentation reads same coordinates. Godot scene provides art/adapter, not authority. ScenarioLoader validates IDs, bounds, accessible spawn/exit and legal starting positions. Legacy depot is first converted fixture.
G1: 128m legacy and 256m prototype. G2: 256–512m standard maps. G3: desert, urban, bridge, snow, harbor, plains; 1024m experimental only after performance gate. Terrain height and bridge traversal require explicit navigation support; no arbitrary elevation assumptions.
## Editor pipeline
Author map in Godot/Blender, export scenario metadata, validate with headless tool, package original assets and licenses. Map preview, spawn count, faction restrictions and deterministic map hash. Skirmish setup selects map, faction, difficulty, seed.
## Acceptance
Load two maps without code changes; save identifies scenario version/hash; identical map state after reload; no unreachable starting supply or factory exits; comparable travel times for opposing spawns; fog and minimap align with world coordinates.
