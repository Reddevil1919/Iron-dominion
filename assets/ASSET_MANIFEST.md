# Sprint 7.2 asset manifest

All visual changes in this sprint are original Git-tracked source.
The fictional team panels and three-bar command service mark were
drawn for Iron Dominion. No external model, texture, footage, logo,
font or audio was acquired for this sprint.

| Asset | Source and author | Runtime representation | Provenance |
| --- | --- | --- | --- |
| Reference tank, optic insert and service mark | Iron Dominion contributors, `scripts/author-reference-tank.py` | Nine text OBJ pieces including three authored detail tiers, three SVG atlases and procedural track belts | Existing original rig and atlas extended with armor, equipment, roof weapon and simplified variants |
| Rifle squad | Iron Dominion contributors, `InfantryArt.cs`, `InfantryRig.cs`, `InfantryMotion*.cs` | Shared skinned procedural surfaces, two geometry densities, bind-space textile and equipment materials | Original squad retained and extended with webbing and contrasting gear |
| Command headquarters and utility architecture | Iron Dominion contributors, `DepotBuildingArt.cs` | Original procedural geometry and shared construction, concrete and steel finishes | Resource and communications silhouettes authored for this project |
| Desert terrain, stockpiles and scenery | Iron Dominion contributors, `DesertPresentation.cs`, `desert_ground.gdshader`, `desert-survey.tres` | Procedural terrain shader, instanced rocks and plants, faceted ledges and pooled dressing | Seeded original geometry, no source photos or map extracts |
| Effects and interface | Iron Dominion contributors, `BattlefieldEffects*.cs`, `MatchMenu.cs` | Existing Godot mesh batches, local shaders and built-in theme font | Original effects and controls extended in place |

Project assets retain the repository's existing distribution terms.
The Windows package includes this manifest and the Godot and .NET
runtime license and attribution files. Blender, Godot's text import
cache and generated comparison images are build tools or artifacts
outside the tracked project source.

## Sprint 7.3 Desert Supply

The seven base profiles, four support vehicles and command glyphs are
original Iron Dominion work. The source is
`scripts/author-desert-structures.py` and the text files under
`game/Assets/DesertKit` and `game/Assets/Command`.
The terrain, road grading, landscape elevations and surface normals
are authored in the game renderer.

| Asset | Author | Source | License | Attribution | Modification |
| --- | --- | --- | --- | --- | --- |
| Namaqualand Rocks 01 | Greg Zaal (photography), Jenelle van Heerden (modeling) | [Poly Haven](https://polyhaven.com/a/namaqualand_rocks_01), acquired 2026-12-11 UTC | [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/) under the [Poly Haven asset license](https://polyhaven.com/license) | None required. Credit retained here. | Imported the published glTF by verified hash, combined the scan, centered and scaled it, decimated the source, removed its textures and exported text OBJ. Applied Iron Dominion's dry-stone finish and instanced it as decorative rock. |

The [Poly Haven model catalog](https://polyhaven.com/models) also
provided military crate and compressor references. The
[Quaternius modular characters](https://quaternius.com/packs/ultimatemodularcharacters.html)
offer CC0 character assets and animation. Their stylized proportions
would require replacing or substantially retargeting our squad rig, so
the infantry keeps the original game mesh and animation with an updated
equipment finish. The Kenney vehicle-kit page returned HTTP 403 from
the build host. No model from those character or vehicle candidates
was imported.

## Sprint 7.4A · review only

Iron Dominion contributors extended the original tank in
`scripts/vehicle-review/desert.py` for a temporary Blender and GLB
inspection fixture. Existing project terms apply. No runtime asset changed.
The [Abrams comparison](../docs/v2/28-ABRAMS-REVIEW.md) links unmodified
Sketchfab thumbnails with author, source and declared model license.
No external mesh or texture was imported, committed or approved.

## Optional M1 Abrams study (7.4B)

[M1 Abrams](https://sketchfab.com/3d-models/m1-abrams-2577a4eccbc74b2da6dba5bfd09b7511)
by [Artem Goyko](https://sketchfab.com/Artem.Goyko), licensed under
[Creative Commons Attribution 4.0 International](https://creativecommons.org/licenses/by/4.0/).
User-supplied GLB received 2027-01-02 UTC. The embedded attribution matches
the listing. Source SHA-256
`b6d0b9c75dcaa4ff0aa2f85cc207a0def4d6d4b0ce47378979288cccfe835c3b`.
Iron Dominion modifications include rescaling, reorientation, separation
of rigid parts, pivot adjustment, distance meshes, team stripes, track
shading and damage rendering. Retain this credit, source, license and
change notice in any build containing the model. No endorsement implied.
The source and generated kit are excluded from Git. Independent chain of
title for the embedded textures has not been established.
