# Implementation roadmap
Two-week sprint planning units, not a delivery guarantee. Re-estimate at gates; art, campaign and multiplayer likely need separate capacity. P0 first; each ticket requires tests and a reviewable PR.
| Sprint / epic | Work packages and acceptance | Dependencies |
|---|---|---|
| 1 Baseline | V2-001 reproduce build/test; V2-002 physical GPU benchmark; V2-003 reconcile docs; V2-004 audio cleanup repro; publish baseline and blockers | none |
| 2 Content | V2-005 schema/registry; V2-006 legacy enum adapter; V2-007 invalid config tests; same golden match | 1 |
| 3 Maps/spatial | V2-008 scenario loader; V2-009 depot migration; V2-010 second map; V2-011 spatial index parity | 2 |
| 4 Combat | V2-012 armor/weapons; V2-013 target domains; V2-014 AT/AA; V2-015 projectile/splash/save tests | 2–3 |
| 5 Movement | V2-016 centered slots; V2-017 partial orders; V2-018 avoidance and congestion; 20-unit choke test | 3 |
| 6 Economy | V2-019 supply/depot/truck; V2-020 conservation; V2-021 energy; V2-022 builder recovery | 2–5 |
| 7 UX/base | V2-023 minimap; V2-024 rally/queue/cancel; V2-025 orientation and HUD; G1 human playtest + competent baseline AI (V2-026) | 4–6 |
| 7.1 G1 stabilization | Passage, firing approach, rally and builder access regression fixtures | 7 |
| 7.2 Graphics foundation | ART-001–014 audit, direction bible, reference tank/rifle/HQ, Desert Supply slice, quality presets and performance baseline | 7.1, explicitly approved |
| 8 Coalition | V2-027 faction schema/content; reference models, build orders | G1 |
| 9 Federation | V2-028 second faction and matchup tests | 8 |
| 10 Alliance | V2-029 third faction prototype; detection/counterplay | 9 |
| 11 Technology | V2-030 tech DAG; V2-031 advanced aviation/artillery; V2-032 abilities/veterancy | 4,8–10 |
| 12 AI strategy | V2-033 budgets/build planner/scouting | 6,11 |
| 13 AI tactics | V2-034 group goals, defense/retreat | 5,12 |
| 14 Balance | V2-035 profiles/difficulty; seeded simulations and human alpha gate | 12–13 |
| 15 Art pipeline | V2-036 industrialize and extend asset production, validation and LOD | 7.2 |
| 16 Roster art | V2-037 full faction roster and buildings, character and vehicle animation, destruction | 15 |
| 17 Presentation polish | V2-038 complete VFX, voice, alerts, music and mix | 15 |
| 18 Maps | V2-039 full environment production for six maps, validator and selection | 3, 7.2 |
| 19 Missions | V2-040 mission engine/tutorial | 18 |
| 20 Campaign | V2-041 short original solo campaign, beta gate | 19 |
| 21 Network research | V2-042 ADR and 1v1 feasibility | beta, explicit approval |
| 22 Network prototype | V2-043 latency/reconnect/security test; go/no-go | 21 |
| 23 Polish | V2-044 performance, balance, accessibility and bug triage | beta |
| 24 Release | V2-045 Windows packaging, license audit, release candidate | 23 |
## Sprint 1 detailed execution
V2-001 QA: clean checkout, record SHA, pinned SDK/Godot versions, dotnet restore/build/test Release, validate-godot.sh; attach logs and mark unavailable checks. V2-002 performance: Windows GPU Release, 1080p, same scenario at 50/100/200/400 actors, warmup, three runs, FPS/p95/p99/tick/memory and GPU/driver; baseline not target claim. V2-003 designer/architect: reconcile aircraft/research, V2 scope, legacy fixture and ADRs; reviewed diff. V2-004 audio: reproduce warnings with save/load and repeated match exit; fix only if reproducible, add regression; otherwise document.
Sprint 7.2 leaves the G1 human match and scoring requirements in force. Sprint 8 still depends on G1.

## Gate criteria
G1: enjoyable complete match, no blockers, eight+ roles, active supply, minimap, navigation and AI; playtest feedback. Alpha: asymmetric factions, balanced counters and profiles. Beta solo: six maps, tutorial, campaign, licensed assets. RC: 100 automated matches without crash, target 60 FPS at 200 actors on specified GPU and stable 20Hz at 400, no critical defect. Targets require measured evidence. If missed, reduce scope rather than waive gate.

## Traffic follow-up

Validate a shared directional clearance policy for opposing truck queues
in narrow passages. Use the Sprint 5 2.5 m opposing-flow fixture and
logistics docks at both ends. Require both groups to complete without
cargo loss or starvation, and verify restoration while queued.
