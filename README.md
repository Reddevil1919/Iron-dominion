# Iron Dominion — Technical dossier

Hybrid RTS combining base building and resource economy with squad tactics, cover, and territory control. Original game design with credited third-party environment assets. [Asset manifest](assets/ASSET_MANIFEST.md)

## Current depot skirmish
Windows desktop, Godot 4 .NET and a pure C# simulation. Two symmetric factions play against each other on a 128 m × 128 m depot, with one human player and one AI opponent. The depot has construction, ground units, recon helicopters, Workshop tooling research, passive credits and capturable sectors. Defeat follows the loss of the last completed HQ.

The [V2 vision](docs/v2/00-GAME-VISION-V2.md) and [roadmap](docs/v2/14-IMPLEMENTATION-ROADMAP.md) describe planned work. The existing depot and its regression tests are the compatibility baseline. See [implementation status](IMPLEMENTATION_STATUS.md) for verified results and pending hardware checks.

## Desert Supply graphical slice

On Windows, extract the complete package and open
`Play-Desert-Supply.cmd`. From the editor or command line, run the
existing battlefield with `-- --profile economy`. During play,
press Escape to change Low, Medium or High, fullscreen and VSync.
A separate Forward+ launcher requests Vulkan and High on supported
machines. Desert Supply includes the military infrastructure kit, a
continuous desert landscape and a graphite command interface.
See the [matched capture procedure](docs/v2/26-VISUAL-TRANSFORMATION.md),
[art bible](docs/v2/24-ART-DIRECTION-BIBLE.md) and
[verified results](IMPLEMENTATION_STATUS.md).

## Documents
- [Game design](docs/01-GDD.md)
- [Business rules](docs/02-BUSINESS-RULES.md)
- [Architecture](docs/03-ARCHITECTURE.md)
- [V2 content authoring](docs/v2/17-CONTENT-AUTHORING.md)
- [C# contracts](docs/04-CSHARP-CONTRACTS.md)
- [Backlog](docs/05-BACKLOG.md)
- [Test plan](docs/06-TESTS.md)
- [Copilot agent playbook](docs/07-COPILOT-AGENTS.md)
- [Development setup](docs/08-SETUP.md)
- [Performance report](docs/09-PERFORMANCE.md)

## Key architectural decisions
Simulation is pure C# and never references Godot. Godot presents world state and supplies user commands and pathfinding through an adapter. Single authoritative simulation tick; all state mutation happens inside the tick. MVP pathfinding need not be bitwise deterministic across platforms; reproducibility testing must use a deterministic fake navigation adapter. Networked lockstep is out of scope.

## Definition of done
Runnable Windows build; one full match from start to win/loss; unit, integration and smoke tests passing; no critical crash; performance baseline recorded; all required assets licensed and credited.
