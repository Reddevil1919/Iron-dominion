# Content authoring

Sprint 2 loads the [embedded depot catalog](../../src/IronDominion.Infrastructure/Content/DefaultContent.json)
through `ContentLoader.LoadDefault()`. Tools can load an authored catalog
from a stream with `ContentLoader.Load(Stream)`. Format 2 is independent
of the match checkpoint format. Distances are in metres, speeds are in
metres per second, currencies and health are integers, and durations
ending in `Ticks` are in simulation ticks at 20 Hz.

## Format 2

The root object requires `schemaVersion: 2`, `rules`, and the five catalog
arrays below. JSON property names are case-sensitive. All fields listed
are required unless marked optional. Empty arrays express empty sets.

| Section | Fields and constraints |
| --- | --- |
| `rules` | `tickRate` is 20. `startingCredits`, `headquartersIncomePerSecond`, `sectorIncomePerSecond`, `captureSeconds` and `captureRadiusMeters` are nonnegative. Capture time must fit the integer tick range. `infantryCoverMultiplier` is between 0 and 1 inclusive. Optional `suppression` uses positive `durationTicks` and `movementMultiplier` in (0, 1]. |
| `units` | `id`, positive `maxHp`, nonnegative `cost`, `buildTicks` and `speedMetersPerSecond`, and `weaponId` (a weapon ID, or null for an unarmed unit). Optional `visionRangeMeters` is nonnegative. |
| `buildings` | `id`, positive `maxHp` and `construction` with nonnegative `cost`, positive `buildTicks`, positive `width` and positive `depth`. |
| `factions` | `id` and the set-valued lists `unitIds`, `buildingIds` and `technologyIds`. |
| `weapons` | `id`, positive `attackRangeMeters`, `damagePerShot` and `cooldownTicks`. |
| `technologies` | `id`, building `producerId`, nonnegative `cost`, positive `durationTicks`, and the set `prerequisiteIds` of technology IDs. Optional `repairBonusPerPulse` is a nonnegative integer which must fit alongside the base repair amount. Prerequisite cycles are rejected. |

Use lowercase ASCII IDs that begin with a letter, with digits and single
underscores allowed within the ID, for example `tank_cannon`. Each
category has its own ID namespace. References are case-sensitive and
must resolve in their target category. Repeated IDs, repeated set
members, duplicate or unknown JSON properties, missing required fields
and invalid numbers produce `InvalidDataException`. JSON errors include
a property or parser location. Semantic errors name the failing rule or
definition field.

The immutable registry exposes ID-ordered arrays and read-only lookup
tables. Use the arrays for deterministic traversal. Its SHA-256 fingerprint
uses the typed format with ordinal ID ordering, sorted reference sets,
and normalized decimal formatting, so JSON whitespace, object member
order and source array order can vary. The fingerprint identifies the
full authored catalog, including entries outside the depot projection.

## Depot integration and extension points

The legacy adapter projects `rifle`, `tank`, `engineer`, and `recon_heli`
to their existing unit kinds, and maps `headquarters`, `barracks`,
`tank_factory`, `airport`, and `research_center` to their existing
building kinds. An equipped unit obtains range, damage, and cooldown
from its weapon record. The Workshop tooling record supplies the
current research cost, duration and repair bonus. The adapter requires
the nine legacy definitions and Workshop tooling with its existing
producer, compatible weapon roles, and positive aircraft speed and
vision. The depot still selects entities through the legacy enum and
uses its existing production rules, scene, and starting roster.

Add weapon, technology, faction, unit or building records through their
category and reference them by ID. The registry validates additional
records without adding enum members. Making them playable requires a
consumer for their IDs. Faction lists and technology prerequisites are
extension points for later systems. Sprint 2 keeps the current two
mirrored sides and single workshop effect. Map selection, assets, armor,
new targeting combinations and additional technology effects require
their own consumers and schema changes where necessary.

A checkpoint continues to validate the effective depot configuration.
Additional registry records and faction metadata affect the catalog
fingerprint. Checkpoint format 7 keeps the existing hash when Workshop
rules have their legacy values. A custom workshop effect participates
in the effective configuration hash and requires a matching save.
Legacy format 1 configuration input remains supported by
`GameConfigurationLoader.Load(Stream)`.

## Format 3 advanced combat

The [advanced catalog](../../src/IronDominion.Infrastructure/Content/AdvancedContent.json)
is selected with `--advanced-combat`. Each unit assigns an `armorId`,
a `producerId`, and an ordered `weaponIds` list. Use an empty list
for an unarmed unit and set the legacy `weaponId` field to null. Weapon
order defines evaluation order and is part of the catalog fingerprint.
Every building also assigns an `armorId`.

The `armors` array defines stable IDs with five required decimal
coefficients, `rifle`, `cannon`, `antiTank`, `antiAir`, and
`explosive`. Each coefficient is in [0, 10]. Every format-3 weapon has a
`combat` object with these fields.

| Field | Allowed values |
| --- | --- |
| `damageType` | One of the five armor coefficient names |
| `minimumRange` | 0 through `attackRangeMeters`, inclusive in meters |
| `targets` | `ground`, `air`, or `ground, air` |
| `delivery` and `flightTicks` | `instant` with 0 ticks or `delayed` with 1–1,200 ticks |
| `impactPolicy` | `fixedPoint` or `trackTarget`. Instant weapons use `fixedPoint`. |
| `splashRadius`, `edgeMultiplier` | Radius in meters from 0 to 4,096. Edge multiplier in [0, 1]. |

Weapon maximum range is positive and capped at 4,096 m. The loader checks
IDs and references and rejects mixed formats. The simulation continues
to use the existing kind-based unit and command contracts. The adapter
appends `AntiTankSquad` and `MobileAirDefense` to the existing enum to
serve these contracts. Authored weapons, armor, and the new units'
producer selections use stable IDs. Adding another playable unit still
requires a runtime kind and a Godot view. Format 2 remains the default.

See the [combat rules and balance](05-COMBAT-SYSTEM.md#sprint-4-advanced-combat)
and the [format and tick decision](../03-ARCHITECTURE.md#adr-009-opt-in-weapon-profiles-and-scheduled-impacts).

Movement profiles for the advanced combat catalog live in a versioned
sidecar keyed by the same stable unit IDs. See the
[movement authoring guide](19-MOVEMENT-AUTHORING.md#profiles-and-spacing).
