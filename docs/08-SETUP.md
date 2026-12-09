# Development setup

RTS-001 uses the **Godot 4.6.3 stable .NET editor**, **.NET SDK 10.0.404** and
`net10.0`. `global.json` requires the exact SDK, and the game uses the matching
`Godot.NET.Sdk/4.6.3` package. The Godot C# documentation specifies .NET 8 or
later for desktop. This project uses the .NET 10 LTS line.

- [Godot C# requirements](https://docs.godotengine.org/en/4.6/tutorials/scripting/c_sharp/c_sharp_basics.html)
- [Godot 4.6.3 stable release and checksums](https://github.com/godotengine/godot-builds/releases/tag/4.6.3-stable)
- [.NET SDK 10.0.404 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/10.0)

## Linux x86-64 cloud setup

Run these commands in Bash from the repository root. The environment needs Git,
`curl`, `unzip`, `tar`, GNU coreutils, access to GitHub releases, Microsoft SDK
downloads and NuGet, and the usual Linux Godot runtime libraries. The Codex
cloud image already provided the required system libraries. Use a writable
directory alongside the checkout for tools, caches and export templates.

```bash
set -euo pipefail

toolchain_dir="$(cd .. && pwd)/iron-dominion-toolchain"
mkdir -p "$toolchain_dir"/{dotnet,cache,config,data,dotnet-cli,nuget}
export DOTNET_ROOT="$toolchain_dir/dotnet"
export DOTNET_CLI_HOME="$toolchain_dir/dotnet-cli"
export NUGET_PACKAGES="$toolchain_dir/nuget"
export XDG_CACHE_HOME="$toolchain_dir/cache"
export XDG_CONFIG_HOME="$toolchain_dir/config"
export XDG_DATA_HOME="$toolchain_dir/data"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_GENERATE_ASPNET_CERTIFICATE=false

sdk_version=10.0.404
sdk_archive="dotnet-sdk-$sdk_version-linux-x64.tar.gz"
sdk_sha512=577d0eb17fec33d029104c5c63a1ab0accc3e28776274abef2218dbac5af18d2109b5406d26b31d76f5c245215e3ba0926a94c20246c672c41847c9e1eb1dc50
curl -fLsS --retry 3 \
  "https://builds.dotnet.microsoft.com/dotnet/Sdk/$sdk_version/$sdk_archive" \
  -o "$toolchain_dir/$sdk_archive"
printf '%s  %s\n' "$sdk_sha512" "$toolchain_dir/$sdk_archive" | sha512sum -c -
tar -xzf "$toolchain_dir/$sdk_archive" -C "$DOTNET_ROOT"
export PATH="$DOTNET_ROOT:$PATH"

GODOT_BIN="$(scripts/install-godot-linux.sh "$toolchain_dir/godot")"
export GODOT_BIN
dotnet --version
"$GODOT_BIN" --version
```

The expected versions are `10.0.404` and `4.6.3.stable.mono.official.7d41c59c4`.
The SDK compiler and test runner can launch child processes and use OS-level
synchronization. If the first `dotnet` command reports an error creating the
`NuGet-Migrations` mutex in Codex, run that command with the cloud command
tool's approved sandbox escalation and retry.

## Build, test and validate

```bash
dotnet restore IronDominion.sln
dotnet build IronDominion.sln --configuration Release --no-restore
dotnet test IronDominion.sln --configuration Release --no-build
scripts/validate-godot.sh
```

The Godot script builds the Debug game assembly, imports the project with
`--headless --editor --import`, then runs the configured main scene with
`--headless --fixed-fps 20 --quit-after 10`. The script fails on a nonzero
exit code or a Godot error in the output. GitHub Actions runs the same commands
across the `dotnet` and `validate` jobs.

The script also runs headless camera, selection, movement, combat,
production, sector capture, infantry cover, enemy AI, HUD and match lifecycle checks against the main scene. They send keyboard and mouse
events to verify camera bounds, selection ownership, control groups,
obstacle navigation, a focused attack, a tank spawning at the HQ and
a blocked barracks queue resuming after a trained squad moves away. The
sector check moves infantry into a zone and verifies the HUD, map marker
and increased balance. The cover check moves a squad in and out of a
cover rectangle and verifies its indicator. The xUnit combat cases verify
the exact damage per hit. The focused checks launch a passive opponent
with `-- --passive-opponent` in the Debug game. The enemy AI smoke runs
the default scene and observes the orange side train a tank, capture
a sector and advance on the blue HQ. The HUD check verifies selection
health, compact window layout, rejected orders and the cannon shell lifetime.
The tactical-order check uses the keyboard and HUD to engage along an
attack-move route and cancel a route with hold position.
The fog check scouts around the roadblock, verifies the cursor on a revealed
enemy and hides the contacts again on withdrawal. The lifecycle checks pause and resume
through the UI, win by destroying
the enemy HQ, restart from the result screen and confirm defeat against
the active opponent.

For a graphical launch on Linux, run `"$GODOT_BIN" --path game` after the
Debug build. On Windows, install the pinned .NET SDK and Godot .NET editor,
then import `game/project.godot` in the project manager and run the main scene.

## Windows x64 package

Download the `windows-x64-package` artifact from the **Windows x64 Build**
GitHub Actions workflow. Open the artifact and extract all of
`IronDominion-Windows-x64.zip`, then double-click `IronDominion.exe` inside
`IronDominion`. Keep the PCK and `data_IronDominion.Game_windows_x86_64`
directory alongside the executable. The package includes the .NET runtime.
`BUILD.txt` identifies the source commit.

The default launch uses Compatibility. To preview the Forward+ lighting
on a Windows system with a Vulkan-capable GPU and driver, run this from
the extracted package directory:

```powershell
.\IronDominion.exe --rendering-method forward_plus --rendering-driver vulkan
```

To create the same package from Linux, set up the pinned editor and SDK above
and run `scripts/export-windows.sh`. The script installs the matching Windows
export templates with a checksum check if needed, imports the Godot project,
exports in Release and records the archive SHA-256 in `dist/windows/`.
Pass an output directory as the first argument to choose another location.

The Windows CI job verifies the archive's checksum and source commit before
launching the default battlefield and a 50-unit headless load check on native
Windows x64. See the [performance report](09-PERFORMANCE.md) for the graphical
profile and commands to reproduce it.

## First playable milestone

The prototype runs a 128 m × 128 m battlefield with two bases and a 20 Hz
simulation clock. Each base starts with a headquarters, a barracks and a tank
factory. Use the arrow
keys, the physical WASD positions (ZQSD on AZERTY), or the 24 pixels
inside the window edges to pan. Hold the right mouse button and drag
to pull the map under the pointer. A short right-click still issues the
normal unit order. The wheel zooms between the 32 m close
view and the 136 m overview while keeping the same ground focus. The
terrain bounds limit how far the focus can move.

The scene has two infantry squads and one tank per side. Left-click a blue
unit or drag a rectangle to select several. Hold Shift when releasing the
mouse to toggle the blue units under the click or rectangle. Clicking empty
ground clears the selection. Selected units show a yellow-green ring.

Use Ctrl+1 through Ctrl+9 to assign the current selection to a group. Press
the number by itself to recall it. Assign an empty selection to clear a
group. Unassigned number keys leave the selection as it is.

Right-click clear ground to move the selected blue units. Units route around
the central roadblock and the buildings. For groups, the first unit goes to the
clicked point and the others use adjacent 9 m slots in entity ID order. Pick
open ground with room for the group. A blocked destination leaves existing
orders in effect. Tanks keep clear of other tank hulls and take a detour
when there is room. They wait for an occupied destination to clear.

Use **Shift+A** or the **Attack move** button, then left-click open ground.
The selected units advance, pause to fire on visible enemies within weapon
range and resume their route when contact ends. Right-click cancels the
awaiting ground click and gives the usual move or attack order. Press **H**
or click **Hold position** to stop the selected units. They keep firing at
visible enemies within range.

The pointer becomes a crosshair over a visible orange unit or building.
Right-click the enemy to focus fire. Selected units
approach a reachable position if needed and stop once they can
fire. A tank keeps tracking its visible target through the reload.
Units also fire automatically at visible enemies in range.
The roadblock and buildings block line of sight. Infantry fire shows
staggered flashes at the rifles and small impact puffs. Cannon fire has
a larger flash, a compact shell and a heavier impact. Dirt and gravel
throw warm dust, concrete scatters pale chips and armor gives off sparks.
Health bars shrink and change from green to amber at 60% health, then
red at 25%. The bottom-right panel shows exact hit
points, group composition and cover for the current selection. Rejected
orders briefly display a reason at the top right. Destroyed units leave
the battlefield and destroyed buildings leave solid ruins. An eliminated
tank explodes and its fragments stay for three seconds after landing.
Members of a defeated squad collapse and stay on the ground for three
seconds. Ground bloodstains stay red for the first three seconds, turn
brown by ten seconds and then fade away over three seconds.

Left-click a friendly building to see its health and production panel.
Train infantry (100 credits, 8 seconds) and engineers (150 credits,
10 seconds) at a barracks or tanks (500 credits, 20 seconds) at a tank
factory. Each building has its own queue. The original headquarters
still trains tanks in resumed matches from the earlier depot roster.
You start with 500 credits. Costs are deducted when orders enter the
queue. The bar shows progress for the first order. A full amber bar and
**Exit blocked** mean training is complete. Move units away from the
producer's exit to let the finished unit spawn. Select a completed airport
to train a recon helicopter for 180 credits. It lifts from the painted H.
Select it and right-click to fly over ground obstacles and reveal terrain.
Move it away from the pad to clear the next takeoff.

Select a completed research center to start Workshop tooling. It costs
200 credits and raises engineer repair from 30 to 35 HP/s after 15 seconds.
If the center is destroyed, select another and use Resume to continue
from the saved progress without paying again.

Each player earns 5 base credits per second while at least one completed HQ is alive. To capture one of the three
marked sectors, move an infantry squad inside its ring and hold it for
10 seconds uncontested. Tanks can fight in the area. Living infantry
determines capture. The top-left panel shows ownership, the progress bar
for each sector and contested sectors. Each owned sector adds 2 credits per second to the
rate shown next to your balance.

The two ochre rectangles provide directional cover. Move infantry inside
one and keep threats on the side with the dark stripe for damage reduction. Incoming
shots within 45° of that side deal reduced damage, so a 10-damage hit
deals 7 HP and a 45-damage hit deals 32 HP. Flank shots deal full damage.
A damaging hit suppresses surviving infantry, slowing them to 65%
speed for 1.2 seconds. Further hits refresh the duration. Tanks and
buildings take full damage and are unaffected by suppression.

The orange commander trains reinforcements, claims neutral sectors
and launches an attack once it has enough units. It responds to visible
threats near its HQ.

Move infantry or tanks forward to scout. A living unit can see enemies
within 42 m along a clear line of sight. The map is darkest in unexplored
areas and dims again once the scouts leave. Visible enemies can be targeted
with a right-click. Sector ownership stays on the HUD.

Destroy the last completed orange HQ to win. You lose when your last
completed HQ is destroyed. If both players lose their last completed HQ
on the same simulation tick, the match is a draw. Press
**Esc** or click **Pause** to freeze the match. The pause menu lets you
resume, save, load, restart or quit. **Save match** replaces the local
slot. **Load saved match** restores the saved tick and leaves the game
paused so you can inspect it before clicking **Resume**. Loading resets
selection and control groups. The result screen can load the slot, start
a new match or quit. Format 7 saves preserve factory dispatch timing
alongside construction, research and aircraft flight. Matching saves
in formats 1 through 6 can still be loaded. A factory from an older
save stays closed until its next successful dispatch.

The local slot is `user://match-save.json`. Godot resolves this path in the
application data directory for the signed-in system user. On Windows it is
typically `%APPDATA%\Godot\app_userdata\Iron Dominion\match-save.json`.
