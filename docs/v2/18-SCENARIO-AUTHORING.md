# Scenario authoring

Create scenario JSON in `src/IronDominion.Infrastructure/Scenarios`.
The infrastructure assembly embeds the JSON and `ScenarioLoader`
validates it with the Sprint 2 content registry. The two shipped examples
are [Logistics Depot](../../src/IronDominion.Infrastructure/Scenarios/logistics_depot.json)
and [Desert Outpost](../../src/IronDominion.Infrastructure/Scenarios/desert_outpost.json).

| Field | Format and rules |
| --- | --- |
| `schemaVersion`, `id`, `version`, `name` | Schema `1`. Choose a stable lower-case ID with digits and underscores, a positive map version, and a display name. |
| `bounds`, `terrainAsset` | A rectangle with `minX`, `minZ`, `maxX`, `maxZ` in meters. Use one of the shipped `res://Shaders/depot_ground.gdshader` and `res://Shaders/desert_ground.gdshader` terrain resources. Adding a new terrain asset requires registering it with the validator. |
| `players` | Player IDs `1` and `2`, stable `factionId` from the content catalog, a walkable `spawn` anchor, and separate `constructionZone` rectangles. The roster gives each individual entity's position. |
| `units`, `buildings` | Positive entity IDs, `owner`, stable `contentId`, and a position in meters as `{ "x": 0, "z": 0 }`. Buildings also have a `nodeName`, `quarterTurns` of `0` or `2`, the content footprint `width` and `depth`, and `colliderHeight`. Each player needs a starting HQ. Author a walkable `exit` for a barracks or other production building. A starting tank factory uses `isStartingFactory` and the standard exit for its construction plan and orientation. |
| `obstacles` | Distinct stable IDs and node names. Add a rectangle and positive height for each solid obstruction. |
| `coverZones` | Distinct stable IDs and node names, a rectangle, and `facing` of `north` (−Z), `south` (+Z), `east` (+X), `west` (−X) or `allDirections`. The direction indicates the side that protects infantry from incoming fire. Leave cover traversable. |
| `sectors` | Give each sector an entity ID, a node name, a distinct short `code`, a `label` and a walkable position. Allow room around each sector for the capture radius defined by the content catalog. |
| `navigation`, `victoryRule` | `clearance` expands solid footprints for ground routes. `spatialCellSize` configures the entity query grid in meters. The current victory rule is `last_headquarters`. |
| `camera` | In-bounds `focus`, offsets `offsetX`, `offsetY`, `offsetZ`, `pitch` and `yaw` in radians, and orthogonal `zoom`, `minimumZoom`, `maximumZoom` in meters. |
| `resourceNodes` | Optional stable IDs, positions and nonnegative integer `stock`. This is metadata for future authoring. There is no resource node gameplay in Sprint 3. |

Use distinct entity IDs across units, buildings and sectors. Ground
spawns and production exits must fit the navigation clearance. Leave
several routes between bases and space for armor to maneuver. Use
matching production exits on opposing sides and play-test that an
occupied exit can clear. Desert Outpost arranges equivalent starts and
cover 180 degrees apart, with routes north and south of the obstacles
and five contested sectors. Terrain is flat. Bridges, elevation layers,
new victory rules and arbitrary new factions are outside schema 1's
runtime support.

From the repository root after a Debug build and Godot import, pass the
scenario ID after Godot's argument separator:

```bash
"$GODOT_BIN" --path game -- --scenario desert_outpost
scripts/validate-godot.sh
dotnet test tests/IronDominion.Integration.Tests -c Release --filter FullyQualifiedName~ScenarioTests
```

An unknown `--scenario` ID fails startup with the known IDs in the log.
Launch without the argument to use Logistics Depot. Restart keeps the
selected map. Save slots are per map. New format-7 saves carry the
scenario version and SHA-256. Authoring list order and JSON formatting
have no effect on the fingerprint. Changes to the definition affect the
fingerprint, so bump the map version when changing a shipped definition
and retain the older data if you need to support its saves. Pre-scenario
format-7 saves and supported earlier depot saves lack this metadata and
remain eligible for the version-1 Logistics Depot compatibility path.
They still require the historical battlefield and configuration checks.

See [ADR-008](../03-ARCHITECTURE.md#adr-008-versioned-battlefields-and-deterministic-spatial-candidates)
and the [content authoring guide](17-CONTENT-AUTHORING.md).

An opt-in advanced combat profile uses the same scenario definitions.
Pass `--advanced-combat` to default to Desert Outpost or combine it
with `--scenario logistics_depot`. Advanced matches use a separate
`match-<scenario-id>-advanced.json` slot and write format 9. Existing format-8 saves in that slot still load.
The map alone does not select the profile.
