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
