# Game vision V2
Status: proposed design baseline, 2026-12-09. Review before implementation.
Iron Dominion is an original contemporary military RTS for Windows PC. Combine base-building and active economic expansion with readable squad tactics, directional cover and combined arms. Generals and Company of Heroes are quality references, not asset or IP sources.
## Pillars
- Responsive orders: the player commands an army, not the UI.
- Strategic tradeoffs: economy versus army versus technology; every investment has an opportunity cost.
- Counterplay: scouting, composition, terrain and timing matter more than raw unit count.
- Distinct factions: different economic and military rhythms, without unavoidable matchups.
- Spectacle with clarity: impacts and audio communicate simulation events without hiding tactical information.
## Release gates
G1: one excellent symmetric skirmish with 8–10 roles, active economy, formations, minimap and competent AI. G2: two asymmetric factions and three maps. G3: three factions, six maps, tutorial and solo campaign. Multiplayer is a separate feasibility gate, not required for G1–G3.
Target standard match 15–35 minutes. Targets are hypotheses; verify with players. Preserve offline play, original assets and the existing pure C# simulation. No backend, paid assets or network dependencies in G1.
## Non-goals
Photorealism at the expense of readability, LLM opponents, individual fuel/ammunition logistics, naval warfare and copying another game's content. Do not promise parity with a commercial RTS on a fixed schedule.
## Governance
This folder extends the MVP dossier. Existing AGENTS.md remains binding; conflicts require a reviewed ADR and updated root documentation before implementation. Roadmap estimates and faction names are provisional.
