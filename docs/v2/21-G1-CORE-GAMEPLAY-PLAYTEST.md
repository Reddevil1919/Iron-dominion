# G1 core gameplay playtest

Human review is pending. Automated matches and archive checks cannot
supply human ratings. G1 requires at least **75/100**, no critical defects
and no unresolved gameplay blockers. Sprint 7.1 adds passing opposing
traffic and save/load fixtures. The scripted results and residual
limitations are in the [stabilization report](22-G1-STABILIZATION-REPORT.md).
The target standard duration of 15–35 minutes is a
playtest hypothesis.

## Launch on Windows

Extract the complete Windows x64 archive, leaving the executable, its
PCK and the companion .NET files together. Run
`Play-Desert-Supply.cmd` to enter the economy profile directly. You can
also run `IronDominion.exe` and choose **Match setup → Desert Supply →
Active economy → Start match**.
Double-clicking the executable opens the original Logistics Depot.
The equivalent command from the package directory in PowerShell is below.

```powershell
.\IronDominion.exe -- --profile economy
```

For a compatibility run, keep the default rules. For the combat and
formation profile without logistics, choose Desert Outpost and Advanced
combat and formations. Each map and profile has its own save slot.

## Playtest checklist

1. Start a fresh match. Build a Supply Center near your first reserve,
   train two trucks, leave room at the exit, and send them to collect.
   Confirm repeated deliveries. Move a truck manually and use Resume
   collection. Deplete a reserve and confirm reassignment or a clear
   message. Check that unexplored reserves and unseen hostiles stay hidden.
2. Open with a barracks in a fresh match. Contest a sector with infantry
   and observe the opponent's response. Look for attack alerts and use
   them to pan the camera. Check tactical-map click, drag, move, Attack
   Move and control-group recall.
3. Build a factory and rotate it with **R** so the exit faces an open
   route. Queue several units, cancel a waiting order and then the head
   and check the credit changes. Set the rally beyond the exit and
   watch it clear. Try a blocked exit, then move the blocking unit.
4. Build an airport and research center. Compare training and research
   speed while power is short and after adding power. Research Workshop
   Tooling and verify that an engineer repairs a tank. Build replacement
   infrastructure after an attack.
5. Use a mixed force against observed armor, infantry and aircraft.
   Try a mixed-selection attack on a helicopter. Verify that air
   defense engages, ground-only weapons keep their existing orders, and
   published alerts avoid hidden enemy positions.
6. Save during a truck delivery, an oriented construction site or an
   active production queue. Load it with the same profile and verify
   credit balance, progress, rotation and rally. Restart to verify the
   same map and profile start fresh.
7. Finish one match by destroying the enemy's last completed HQ. In
   another match let the AI destroy yours. Check both summary screens
   and record actual match duration, openings, rejected commands and
   any deadlock. Try 960×540, 1280×720, 1920×1080 and 2560×1440.
8. Reproduce opposing movement through a narrow passage separately.
   Record any stall, direction changes and whether both groups
   resume after saving and loading.

## Human evaluation form

Record build commit, Windows version, CPU/GPU, renderer, resolution,
UI scale, map/profile, match duration, result and first opening.
For each dimension use 0–5, where 0 is unusable, 3 is acceptable and
5 is excellent. Multiply the rating by its weight and divide by 5.

| Dimension | Weight | Score (0–5) | Observation |
| --- | ---: | --- | --- |
| Command responsiveness | 15 | | |
| Movement fluidity | 15 | | |
| Combat depth | 15 | | |
| Economic depth | 15 | | |
| UI usability | 15 | | |
| AI competence | 10 | | |
| Visual and audio readability | 10 | | |
| Enjoyment | 5 | | |
| **Weighted total** | **100** | | |

For each defect, record severity, reproduction steps, save when
available, expected behavior and observed behavior. A repeatable deadlock,
match-ending crash, corrupted save or inability to reach a result is a
blocker for review even if the score exceeds the threshold.
