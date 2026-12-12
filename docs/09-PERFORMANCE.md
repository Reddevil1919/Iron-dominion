# RTS-015 performance report

## Workload

The T-015 profile measures a five-minute Release run with 50 active units.
The 100- and 200-unit profiles run for 45 seconds each. Each configuration
uses the release battlefield at the starting camera position and warms up
for five seconds before recording. Both sides start with an 80/20 mix of
infantry squads and tanks. Increased hit points keep the roster stable.
Scripted orders alternate advances and returns every 80 simulation ticks in
place of the orange AI. Orders use normal navigation, while automatic fire,
line of sight, capture, HUD and rendering follow normal gameplay. The benchmark
starts only when given the `--benchmark` argument.

Frame times are intervals between rendered process frames. Simulation times
cover `GameSession.AdvanceOneTick`, including command processing and navigation.
Godot visual updates count toward frame time. The process working set is
sampled once per second and at the start and end. The reported peak includes
managed and native resident memory. The JSON also includes the managed heap
at the end, accepted and rejected move orders, and shots fired.

## Reproduce

After the [pinned toolchain setup](08-SETUP.md), use the matching Godot .NET
export templates with `linux_release.x86_64` installed for the Linux example.

```bash
mkdir -p "$PWD/dist/linux-benchmark"
dotnet build game/IronDominion.Game.csproj --configuration Debug
"$GODOT_BIN" --headless --path game --editor --import
"$GODOT_BIN" --headless --path game --export-release "Linux Benchmark" \
  "$PWD/dist/linux-benchmark/IronDominion.x86_64"
cd dist/linux-benchmark
./IronDominion.x86_64 --resolution 1280x720 --disable-vsync --audio-driver Dummy -- --benchmark 50 300 "$PWD/linux-50.json"
./IronDominion.x86_64 --resolution 1280x720 --disable-vsync --audio-driver Dummy -- --benchmark 100 45 "$PWD/linux-100.json"
./IronDominion.x86_64 --resolution 1280x720 --disable-vsync --audio-driver Dummy -- --benchmark 200 45 "$PWD/linux-200.json"
```

For a graphical Windows profile, extract the Windows x64 package and run this
from that directory in PowerShell. Wait for the window to close and read the
JSON. The 100- and 200-unit profiles use the same arguments as on Linux.

```powershell
Start-Process -FilePath .\IronDominion.exe -Wait -ArgumentList @(
    '--resolution', '1280x720', '--disable-vsync', '--', '--benchmark', '50', '300', 'windows-50.json'
)
```

The Windows workflow runs a shorter headless check. Its JSON leaves rendered
FPS empty because headless execution has no framebuffer to render.

## Graphical Release measurements

The cloud desktop ran Debian 13 x64 with three logical processors visible to
the process on an Intel Xeon Platinum 8573C host. Godot 4.6.3 used X11 and
OpenGL 4.5 Compatibility with Mesa 25.0.7 llvmpipe (LLVM 19.1.7). The
window manager gave the game a 1180 × 812 window after a 1280 × 720 request.
The driver reported that switching VSync mode was unsupported.

| Units | Seconds | Avg. FPS | Frame p50 / p95 / p99 (ms) | Tick p50 / p95 / p99 (ms) | Peak working set (MiB) |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 50 | 300.06 | 12.3 | 78.38 / 119.11 / 177.26 | 0.26 / 0.59 / 1.69 | 446.9 |
| 100 | 45.08 | 10.4 | 92.54 / 123.55 / 184.66 | 0.72 / 1.24 / 2.83 | 374.7 |
| 200 | 45.01 | 8.0 | 121.37 / 155.24 / 179.54 | 2.68 / 3.61 / 7.23 | 397.9 |

| Units | Frames | Ticks | Path requests | Move orders accepted / rejected | Shots | Final managed heap (MiB) |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 50 | 3696 | 6002 | 3800 | 3800 / 0 | 1900 | 59.7 |
| 100 | 471 | 902 | 1100 | 1100 / 0 | 708 | 16.1 |
| 200 | 358 | 901 | 2200 | 2200 / 0 | 1308 | 23.6 |

All three profiles sustained 20 simulation ticks per second. The 50-unit
run averaged 12.3 FPS on software rendering. The 60 FPS target on Windows
hardware remains unmeasured. Peak memory was sampled over different test
lengths, so the three peaks cannot establish memory scaling by themselves.

## Native Windows x64 startup and load check

GitHub Actions validated SHA-256 and the packaged commit on a Windows Server
2025 runner. The packaged executable initialized its bundled .NET runtime,
loaded the Release battlefield and returned exit code 0. Its 50-unit headless
load check processed 160 ticks and 100 path requests over eight seconds with
zero rejected moves and 50 shots. This verifies the distributed runtime and
scene on Windows. Graphical performance was measured separately on Linux.

## Depot lighting at 1080p

The desktop probe ran the playable depot in Godot 4.6.3 Debug on Debian 13
with three CPU threads and Mesa 25.0.7 llvmpipe. Both profiles drew 50 active
units into a verified 1920 × 1080 render target inside a 1180 × 812 window.
Each profile warmed up for five seconds and recorded approximately eight
seconds. The OpenGL driver could not disable VSync.

| Renderer | API | Frames | Avg. FPS | Frame p95 (ms) | Ticks |
| --- | --- | ---: | ---: | ---: | ---: |
| Compatibility | OpenGL | 19 | 2.37 | 632.8 | 145 |
| Forward+ | Vulkan (Lavapipe) | 8 | 0.99 | 1239.5 | 64 |

Forward+ reached 64 ticks over the sampling window. The orders and shots
counters stayed at zero after warmup, so the two samples cover different
amounts of combat. These figures describe software rendering on this host.
Validate the 60 FPS target using a Windows PC with a GPU and a 1080p display.
From the extracted Release package, run each profile in PowerShell and wait
for it to finish before starting the next. Check `viewport`, `renderer` and
`driver` in each JSON and verify that the window was granted 1920 × 1080.

```powershell
Start-Process -FilePath .\IronDominion.exe -Wait -ArgumentList @(
    '--rendering-method', 'gl_compatibility', '--resolution', '1920x1080',
    '--disable-vsync', '--', '--benchmark', '50', '30', 'compat-50.json'
)
Start-Process -FilePath .\IronDominion.exe -Wait -ArgumentList @(
    '--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan',
    '--resolution', '1920x1080', '--disable-vsync', '--', '--benchmark',
    '50', '30', 'forward-50.json'
)
```

## Depot ground finishes milestone

The Release export runs the same depot workload in both renderers.
The fixed tactical camera looks at (-9, 0, 1) from an offset of
(36, 74, 64) with an orthographic size of 89 m. The benchmark runs
on Debian 13 in X11 with an Intel Xeon Platinum 8573C and a quota of
two logical CPUs. Both renderers use Mesa software rasterization
with two worker threads and no hardware GPU. Compatibility uses
OpenGL llvmpipe and Forward+ uses Vulkan Lavapipe. Godot is 4.6.3
.NET and the viewport is 960 × 540.

Each run warms up for 40 ticks and measures ticks 41 through 140.
The scenario counts 50 or 100 selectable units including the support
units. The depot includes the additional completed buildings and
three active queues at the barracks, factory and airport. The scout
flies and the engineer repairs the same damaged tank throughout the
sample. The scenario uses normal orders. The existing benchmark
reports the wall interval between drawn frames and the CPU time
spent inside each fixed simulation tick.

The same commands can be run from the Linux Release export directory.
Use `gl_compatibility` with `opengl3` or `forward_plus` with `vulkan`
and use a distinct report path for each run.

```sh
./IronDominion.x86_64 --resolution 960x540 --disable-vsync --audio-driver Dummy \
  --rendering-method gl_compatibility --rendering-driver opengl3 \
  -- --benchmark 50 5 "$PWD/depot-compatibility-50-1.json" --depot-milestone
```

| Units | Renderer | Run | Frames | FPS | Frame p95 (ms) | Simulation p50 (ms) | Simulation p95 (ms) |
|---:|---|---:|---:|---:|---:|---:|---:|
| 50 | Compatibility | 1 | 17 | 3.50 | 407.2 | 0.36 | 0.99 |
| 50 | Compatibility | 2 | 16 | 3.27 | 445.7 | 0.32 | 0.90 |
| 50 | Forward+ | 1 | 13 | 0.73 | 4210.5 | 0.39 | 0.82 |
| 50 | Forward+ | 2 | 13 | 1.63 | 1096.4 | 0.40 | 1.09 |
| 100 | Compatibility | 1 | 13 | 1.47 | 1133.7 | 0.89 | 2.02 |
| 100 | Compatibility | 2 | 13 | 1.59 | 1078.2 | 0.86 | 2.06 |
| 100 | Forward+ | 1 | 13 | 1.12 | 1374.9 | 0.88 | 2.38 |
| 100 | Forward+ | 2 | 13 | 1.23 | 1188.5 | 0.95 | 1.77 |

The measured FPS and frame duration describe the cloud software
renderer. They do not represent native Windows or GPU performance.
Forward+ has few frame samples in this fixed-tick window and its p95
is sensitive to individual slow frames. The matched board used
1000 × 562 captures from the same paused checkpoint.

## V2-002 Windows physical GPU baseline

Use a Windows x64 Release export from the Sprint 1 branch, following
[the pinned export instructions](08-SETUP.md#windows-x64-package).
Record the archived build hash, Windows version, processor and GPU
driver. Use the same GPU, driver, export, power mode and renderer for
the entire series. Set the display to 1920 × 1080 at 100% scale and
leave the starting camera alone. Run each renderer as its own series.

The V2 profile reuses the scripted depot workload above at 50, 100,
200 and 400 initial mobile actors. A squad counts as one actor. The
roster is 80% infantry squads and 20% tanks. It uses high HP to keep the
workload stable. Audio and AI planning are disabled in this benchmark;
scripted movement and automatic combat are active. This is a scaling
fixture. The older `--depot-milestone` exercises a different workload.

The following Windows PowerShell commands run a Compatibility series
with three independent processes per size. In a second run, set
`$renderer` to `'forward_plus'` and `$driver` to `'vulkan'` to run a
separate series. Use a fresh report directory for each series.

```powershell
Set-Location 'C:\Games\IronDominion'
$game = (Get-Location).Path
$renderer = 'gl_compatibility'
$driver = 'opengl3'
$reports = Join-Path $game ('benchmark-' + $renderer + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $reports -ErrorAction Stop | Out-Null
[ordered]@{
    build = Get-Content .\BUILD.txt
    os = Get-CimInstance Win32_OperatingSystem | Select-Object Caption, Version, BuildNumber
    cpu = Get-CimInstance Win32_Processor | Select-Object Name, NumberOfLogicalProcessors
    gpu = Get-CimInstance Win32_VideoController | Select-Object Name, DriverVersion
} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $reports 'machine.json')

foreach ($actors in 50, 100, 200, 400) {
    foreach ($run in 1..3) {
        $prefix = Join-Path $reports ("{0}-{1}" -f $actors, $run)
        $json = "$prefix.json"
        $log = "$prefix.log"
        $arguments = @('--rendering-method', $renderer, '--rendering-driver', $driver,
            '--fullscreen', '--resolution', '1920x1080', '--disable-vsync',
            '--log-file', ('"{0}"' -f $log), '--',
            '--benchmark', "$actors", '30', ('"{0}"' -f $json), '--v2-baseline')
        $process = Start-Process -FilePath .\IronDominion.exe -WorkingDirectory $game -ArgumentList $arguments -PassThru
        if (-not $process.WaitForExit(900000)) {
            $process.Kill()
            throw "Benchmark timed out. See $log"
        }
        if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $json) -or
            !(Test-Path -LiteralPath $log) -or (Select-String -LiteralPath $log -Pattern '(^|\s)(ERROR|Error):' -Quiet)) {
            throw "Benchmark failed. See $log"
        }
        $sample = Get-Content -LiteralPath $json -Raw | ConvertFrom-Json
        if ($sample.profile -ne 'v2-sprint-1' -or $sample.display -eq 'headless' -or
            $sample.viewport -ne '(1920, 1080)' -or $sample.renderer -ne $renderer -or
            $sample.driver -ne $driver -or $sample.activeUnits -ne $actors -or
            $sample.simulationSamples -ne 600 -or $sample.renderedFps -le 0) {
            throw "Unexpected benchmark conditions. Inspect $json"
        }
    }
}
```

Confirm the Godot adapter matches the physical GPU in `machine.json`.
Keep all 12 logs and JSON reports. For each size, report median
`renderedFps`, per-run frame and simulation p95/p99, sustained
`simulationTicksPerSecond`, peak sampled working set, path requests,
rejected orders and errors. The window warms up through tick 100, then
samples simulation ticks 101–700. Frame timings span the rendered
frames that bracket this window. Wall-clock throughput drops if the
machine cannot process the workload at 20 Hz.

In an accelerated headless run, `renderedFps` is null and frame pacing
is synthetic. Use those runs to verify workload and report generation.
Physical GPU measurements are pending for Sprint 1.

To check the same workload and JSON fields on Linux, build and import the
project as in [development setup](08-SETUP.md#build-test-and-validate), then
run from the repository root.

```bash
mkdir -p /tmp/iron-v2-benchmark
for actors in 50 100 200 400; do
    "$GODOT_BIN" --headless --fixed-fps 20 --quit-after 850 --path game -- \
        --benchmark "$actors" 30 "/tmp/iron-v2-benchmark/$actors.json" --v2-baseline
done
```

Check that each report has the requested number of active units, 600
simulation samples and a null FPS field. On a constrained runner, use
`4` instead of `30` for a shorter workload check with 80 measured ticks. `--quit-after` caps a failed
run, so also require that its report exists.

## V2-011 Sprint 3 spatial index comparison

Sprint 2 and Sprint 3 used the Logistics Depot `--v2-baseline` Debug
profile on Debian 13 x86-64, Godot 4.6.3 .NET, Compatibility
(`gl_compatibility` / `opengl3`), headless, and a fixed step of 20 FPS.
The Sprint 3 host reports an Intel Xeon Platinum 8573C with two logical
processors available to Godot. The viewport is `(0, 0)`, adapter
information is empty and rendered FPS is null. The comparisons use a single
sample per size on a shared cloud runner. Use the Windows commands above
for native and physical GPU testing.

| Actors | Measured ticks | Tick p50 / p95 / p99 (ms), S2 → S3 | Peak working set (MiB), S2 → S3 | Final managed heap (MiB), S2 → S3 | Path requests, both | Shots fired, both | S3 damage events / destroyed entities |
| ---: | ---: | --- | --- | --- | ---: | ---: | --- |
| 50 | 600 | 0.27 / 0.80 / 1.14 → 0.22 / 0.85 / 1.56 | 488.7 → 490.8 | 124.8 → 124.9 | 350 | 200 | 200 / 0 |
| 100 | 600 | 0.81 / 1.16 / 1.68 → 0.47 / 1.13 / 2.01 | 506.4 → 508.4 | 134.8 → 134.5 | 700 | 472 | 472 / 0 |
| 200 | 600 | 3.20 / 4.33 / 6.10 → 1.45 / 2.66 / 3.74 | 519.5 → 521.8 | 47.5 → 47.9 | 1616 | 840 | 838 / 0 |
| 400 | 80 | 10.35 / 13.97 / 31.85 → 4.90 / 7.93 / 17.13 | 535.1 → 537.1 | 110.6 → 111.1 | 1138 | 368 | 366 / 0 |

Both sprints measured ticks 101–700 at 50, 100 and 200 actors and ticks
101–180 for the 400-actor comparison. Accepted moves and rejected moves
also match at every size. Damage and destruction counters were first
recorded in Sprint 3. The reported memory figures are sampled process
working set and final managed heap. They do not measure allocations per
tick. Tick median improved at all four sizes in these samples. At 50
actors both tail percentiles increased, and at 100 actors p99 increased.
The 200- and 400-actor p95 and p99 decreased.

The full 400-actor Sprint 3 profile reached the 180-second wall-clock
limit and exited with code 124 before writing a report. That attempt shared
the runner with the final headless validation suite. Sprint 1 also timed
out on the full profile, and Sprint 2 repeated the short profile. The
80-tick sample above is the direct 400-actor comparison.

The seeded C# query fixture compared 8, 16 and 32 m cells after insertions,
moves and removals. Each configuration returned 261,734 matches from
20,000 timed radius queries, after the parity checks against brute force.
Elapsed times were 186.39 ms at 8 m, 160.47 ms at 16 m and 226.53 ms at 32 m.
Both scenarios use 16 m based on that fixture. The setting is authored per
scenario and can be remeasured for a different entity distribution.

```bash
IRON_MEASURE_SPATIAL=1 dotnet test tests/IronDominion.Simulation.Tests -c Release --no-build \
    --filter FullyQualifiedName~SeededQueriesMatchBruteForce --logger 'console;verbosity=detailed'

mkdir -p /tmp/iron-v2-benchmark
"$GODOT_BIN" --headless --fixed-fps 20 --quit-after 220 --path game -- \
    --benchmark 400 4 /tmp/iron-v2-benchmark/400-short.json --v2-baseline
timeout 180s "$GODOT_BIN" --headless --fixed-fps 20 --quit-after 850 --path game -- \
    --benchmark 400 30 /tmp/iron-v2-benchmark/400-full.json --v2-baseline
```

## V2-015 Sprint 4 combat comparison

The Godot 4.6.3 .NET Debug runs used Logistics Depot on Debian 13.6
x86-64, with two logical CPUs visible to Godot on a shared Intel Xeon
Platinum 8573C cloud host. Godot ran headless in Compatibility with
`--fixed-fps 20`. Headless rendered FPS and physical GPU data are
unavailable. One sample per profile is reported, so timing changes
do not establish a hardware performance trend.

| Profile | Ticks | Sprint 3 p95 (ms) | Sprint 4 tick p50 / p95 / p99 (ms) | Peak working set / final managed heap (MiB) | Path requests | Weapon evaluations | Spatial candidates | Projectiles launched / impacted | Shots / damage events / destroyed |
| --- | ---: | ---: | --- | --- | ---: | ---: | ---: | --- | --- |
| 50 legacy | 600 | 0.85 | 0.17 / 0.54 / 0.71 | 498.5 / 125.6 | 350 | 25240 | 107142 | 0 / 0 | 200 / 200 / 0 |
| 100 legacy | 600 | 1.13 | 0.45 / 0.96 / 1.46 | 500.5 / 136.0 | 700 | 49272 | 570367 | 0 / 0 | 472 / 472 / 0 |
| 200 legacy | 600 | 2.66 | 1.28 / 1.98 / 3.45 | 513.6 / 48.9 | 1616 | 101488 | 2262442 | 0 / 0 | 840 / 838 / 0 |
| 400 legacy | 80 | 7.93 | 4.28 / 7.44 / 14.49 | 536.8 / 111.8 | 1138 | 24708 | 1140538 | 0 / 0 | 368 / 366 / 0 |
| 100 advanced | 600 | — | 0.53 / 0.89 / 1.89 | 508.7 / 106.0 | 645 | 46498 | 501094 | 328 / 336 | 562 / 690 / 0 |

The equivalent legacy workload used ticks 101–700 for 50–200 actors and
ticks 101–180 for 400. Path requests, accepted and rejected moves, shots,
and damage events matched Sprint 3 at each size. The 400-actor result uses
the same 80-tick comparison as Sprint 3.

The advanced workload ran separately with 100 actors and a mixed roster
of rifle infantry, tanks, anti-tank infantry, air defense and recon
helicopters. It includes both weapon systems on tanks and tracks launches
and impacts within the measurement window. Impacts can outnumber
launches when shots from warmup land inside the window. Weapon
evaluations count target acquisition checks, including attack-move
checks. Spatial candidates count the IDs returned for acquisition and
splash before the remaining combat filters.

From the repository root after a Debug build and Godot import, use the
Sprint 3 commands above for the legacy runs. Use `4` seconds and
`--quit-after 220` for the 400-actor comparison. Run the separate profile
with these arguments.

```bash
mkdir -p /tmp/iron-v2-benchmark
"$GODOT_BIN" --headless --fixed-fps 20 --quit-after 850 --path game -- \
    --advanced-combat --benchmark 100 30 /tmp/iron-v2-benchmark/advanced-100.json --v2-baseline
```

## V2-018 Sprint 5 movement comparison

The Godot comparison ran on Debian 13.6 x86-64 with Godot 4.6.3 .NET Debug
in headless Compatibility. Godot saw two logical CPUs. The benchmark
uses the original fixed-step roster, map, order timing, and movement
rules. This includes the separate Sprint 4 advanced combat workload.
Each row is one shared-cloud sample. The results give no physical GPU
or native Windows measurements.

| Profile | Actors | Ticks | Sprint 4 tick p95 (ms) | Sprint 5 p50 / p95 / p99 (ms) | Peak working set (MiB) | Paths | Shots / damage |
| --- | ---: | ---: | ---: | --- | ---: | ---: | --- |
| Legacy | 50 | 600 | 0.54 | 0.23 / 0.65 / 1.71 | 494.9 | 350 | 200 / 200 |
| Legacy | 100 | 600 | 0.96 | 0.44 / 0.81 / 1.44 | 505.4 | 700 | 472 / 472 |
| Legacy | 200 | 600 | 1.98 | 1.27 / 2.03 / 3.71 | 514.5 | 1616 | 840 / 838 |
| Legacy | 400 | 80 | 7.44 | 4.46 / 11.29 / 44.31 | 538.2 | 1138 | 368 / 366 |
| Advanced combat | 100 | 600 | 0.89 | 0.62 / 1.25 / 2.98 | 498.8 | 645 | 562 / 690 |

Path requests, accepted and rejected orders, damage events, spatial
candidates, weapon evaluations and projectile counts matched Sprint 4.
The 400-actor window remains 80 ticks. See the preceding commands for
the legacy and advanced combat workloads.

### Advanced movement workload

The Release xUnit workload sends each actor 85 m across a grid of
fixed parallel lanes. It submits all orders on tick 1 and measures
through the final completion. This synthetic workload uses no random
inputs and no rendering. Working set is the test host after each case
and includes earlier cases that used the same host. Mean travel time
starts at route acceptance. Congestion counts entries into a blocked
episode. Recovery counts progress after a run of at least 12 blocked
ticks. The logs include successful results for every size.

| Actors | Ticks | Tick p50 / p95 / p99 (ms) | Paths | Deferred | Replans | Spatial candidates | Congestion | Recoveries | Completed | Mean travel (s) | Working set (MiB) |
| ---: | ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 20 | 425 | 0.038 / 0.136 / 0.261 | 20 | 0 | 0 | 47646 | 0 | 0 | 20/20 | 21.25 | 113.8 |
| 50 | 427 | 0.120 / 0.256 / 0.387 | 50 | 26 | 0 | 180710 | 32 | 0 | 50/50 | 21.28 | 136.0 |
| 100 | 429 | 0.901 / 8.484 / 37.329 | 100 | 76 | 0 | 403484 | 180 | 0 | 100/100 | 21.34 | 111.2 |
| 200 | 433 | 1.097 / 2.683 / 23.570 | 200 | 176 | 0 | 852688 | 824 | 0 | 200/200 | 21.46 | 131.4 |

```bash
IRON_MOVEMENT_BENCH=1 dotnet test tests/IronDominion.Integration.Tests -c Release --no-build \
    --filter FullyQualifiedName~FixedMovementWorkload --logger 'console;verbosity=detailed'
```

### Controlled corridor geometry

The Godot headless smoke runs the production rectangle router with
20 rifle squads of radius 0.85 m and speed 4 m/s. The straight corridor
is 10 m long. Its widths below refer to walkable centerline space.
The two-way fixture uses ten squads from each side and restores a
checkpoint during congestion to check replay parity.

| Flow | Width (m) | Completion ticks / seconds | Minimum pair separation (m) | Paths | Replans | Stuck at finish |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| One way | 2.5 | 360 / 18.0 | 1.928 | 20 | 0 | 0 |
| Opposing | 10 | 310 / 15.5 | 1.700 | 25 | 5 | 0 |

An exploratory opposing-flow run in the 2.5 m corridor stalled with
17 actors blocked for at least 12 ticks when stopped at tick 1,400.
The tested coordinator resolves opposing traffic when there is room
to yield. Single-lane opposing groups may require the player to stage
one group outside the passage.

## V2-022 Sprint 6 economy and logistics comparison

The compatibility comparison used the same Logistics Depot workloads
as Sprint 5, including the separate advanced-combat profile. Samples
are headless Godot 4.6.3 .NET Debug on Debian 13.6, Compatibility,
fixed step at 20 FPS, two logical CPUs on a shared cloud host. FPS is
unavailable in headless mode.

| Profile | Actors | Ticks | Sprint 5 p95 (ms) | Sprint 6 tick p50 / p95 / p99 (ms) | Peak working set (MiB) | Paths | Shots / damage |
| --- | ---: | ---: | ---: | --- | ---: | ---: | --- |
| Legacy | 50 | 600 | 0.65 | 0.18 / 0.67 / 1.02 | 495.2 | 350 | 200 / 200 |
| Legacy | 100 | 600 | 0.81 | 0.46 / 1.06 / 1.76 | 505.4 | 700 | 472 / 472 |
| Legacy | 200 | 600 | 2.03 | 1.40 / 3.38 / 7.01 | 515.0 | 1616 | 840 / 838 |
| Legacy | 400 | 80 | 11.29 | 5.15 / 15.78 / 60.50 | 535.4 | 1138 | 368 / 366 |
| Advanced combat | 100 | 600 | 1.25 | 0.55 / 1.03 / 2.13 | 502.8 | 645 | 562 / 690 |

All baseline path requests, move outcomes, weapon evaluations, spatial
candidates, damage events and projectile counts matched Sprint 5.
The direct 400-actor comparison measures 80 ticks after warmup.
The first Sprint 6 sample's p99 rose from Sprint 5's 44.31 ms to
60.50 ms and exceeded the 50 ms tick interval. The repeat after the
full Godot suite measured 4.84 / 7.09 / 16.99 ms at p50/p95/p99 with the
same counters. Use the earlier commands to reproduce both profiles. Shared-runner samples do not establish a
hardware performance trend.

### Logistics workloads

The Release simulation benchmark runs 1,200 ticks on reproducible
parallel lanes, with five trucks per reserve/depot pair. All trucks
receive collection orders on tick 1. The 50-truck workload also
orders six infantry squads to move and queues another squad while
trucks operate. It uses the real movement, power, production and
accounting rules with a deterministic straight-path test adapter.
Working set is sampled at the end of each test and includes the test host.
Idle ticks sum time parked or waiting on a blocked logistics retry.
Cycle time is measured from dispatch through a successful delivery.
Failed attempts exclude routine dock contention. Congestion and
replans come from the movement coordinator.

| Trucks | Tick p50 / p95 / p99 (ms) | Transactions | Deliveries | Mean cycle (s) | Idle truck ticks | Failed attempts | Paths | Replans | Congestion | Logistics credits | Working set (MiB) |
| ---: | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 10 | 0.050 / 0.160 / 0.311 | 51 | 8 | 21.28 | 7251 | 0 | 25 | 0 | 21 | 800 | 118.1 |
| 20 | 0.098 / 0.294 / 0.688 | 88 | 15 | 24.54 | 14589 | 0 | 45 | 1 | 91 | 1500 | 110.6 |
| 50 | 0.330 / 0.747 / 4.673 | 148 | 27 | 26.99 | 38286 | 0 | 111 | 22 | 334 | 2700 | 136.0 |

```bash
IRON_LOGISTICS_BENCH=1 dotnet test tests/IronDominion.Integration.Tests -c Release --no-build \
    --filter FullyQualifiedName~LogisticsWorkload --logger 'console;verbosity=detailed'
```

The live Desert Supply smoke also sends two trucks through the same
working depot and verifies conservation, depletion and reassignment
after one shared reserve is exhausted. Narrow single-lane opposing
traffic remains [issue #60](https://github.com/Reddevil1919/Iron-dominion/issues/60).

## V2-026 Sprint 7 core gameplay measurement

Compatibility workloads use Logistics Depot, Godot 4.6.3 .NET Debug,
the unchanged `--v2-baseline` rules, and `--fixed-fps 20`. Measure
600 ticks after warmup at 50, 100 and 200 actors, and 80 ticks at 400
actors. The advanced 100-actor comparison uses advanced combat with
the same movement mode as the Sprint 6 benchmark. Run workloads
sequentially on an otherwise idle machine.

```bash
mkdir -p /tmp/iron-sprint7-bench
for repeat in 1 2 3; do
    for count in 50 100 200 400; do
        seconds=30
        frames=850
        if [ "$count" = 400 ]; then seconds=4; frames=220; fi
        "$GODOT_BIN" --headless --fixed-fps 20 --quit-after "$frames" --path game -- \
            --benchmark "$count" "$seconds" "/tmp/iron-sprint7-bench/legacy-$count-$repeat.json" --v2-baseline
    done
    "$GODOT_BIN" --headless --fixed-fps 20 --quit-after 850 --path game -- \
        --advanced-combat --benchmark 100 30 "/tmp/iron-sprint7-bench/advanced-$repeat.json" --v2-baseline
    "$GODOT_BIN" --headless --fixed-fps 20 --quit-after 240 --path game -- \
        --benchmark 200 6 "/tmp/iron-sprint7-bench/hud-$repeat.json" --depot-milestone --ui-heavy
    IRON_LOGISTICS_BENCH=1 dotnet test tests/IronDominion.Integration.Tests -c Release --no-build \
        --filter FullyQualifiedName~LogisticsWorkload --logger 'console;verbosity=detailed'
done
```

For a local Windows graphical run on a supported GPU, execute from the
unpacked Release archive. Keep the window in the foreground and record
the hardware and renderer. Repeat at the same resolution before making
comparisons.

```powershell
Start-Process -FilePath .\IronDominion.exe -Wait -ArgumentList @(
    '--resolution', '1920x1080', '--disable-vsync', '--', '--benchmark',
    '200', '6', 'windows-tactical-hud.json', '--depot-milestone', '--ui-heavy'
)
```

The headless minimap timer measures CPU marker and fog preparation. The
other HUD timers measure the alert/summary bookkeeping and selection
update. Graphics submission, frame latency and FPS require a graphical
run. The UI-heavy workload has a 200-actor depot roster, selected unit
cards, active production and repair. It issues a construction command
and reports active construction ticks. Passage-wide wait telemetry is
unavailable because issue #60 has no directional owner implementation.
Run the separate diagnostic for blocked-tick counts.

```bash
"$GODOT_BIN" --headless --fixed-fps 60 --quit-after 800 --path game \
    --script "$PWD/tests/godot/narrow_passage_regression.gd" -- --passive-opponent
```

### Narrow passages

The deterministic diagnostic uses a 10 m long crossing through two
rectangular obstacles. Ten actors on each side receive opposing
formation orders. The fixture stops at 1,400 ticks (70 simulation
seconds); the same positions replay after restoring mid-congestion.

| Probe | Walkable width (m) | Actor radius (m) | Reached destination | Minimum separation (m) | Path requests | Congestion events | Stuck at stop | Longest final continuous block |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Infantry | 2.5 | 0.85 | 1/20 | 1.70005 | 90 | 387 | 17 | 1,329 ticks (66.45 s) |
| Trucks | 4.8 | 1.50 | 2/20 | 3.00024 | 61 | 305 | 18 | 1,268 ticks (63.40 s) |

The truck fixture issues manual formation commands with the economic
movement profile. Dock reservations and cargo are covered by the
separate open-route logistics fixtures. The narrow run does not
establish dock-to-dock throughput or conservation under opposing
traffic. Directional ownership, waiting bays, fairness and congestion
cleanup remain unresolved for [issue #60](https://github.com/Reddevil1919/Iron-dominion/issues/60).

### Measured compatibility and logistics workloads

On the shared Debian 13 x64 host with two logical Intel Xeon Platinum
8573C CPUs available, all 15 compatibility runs completed. Godot ran in
headless Compatibility mode. The table gives medians across three runs,
except for the explicit p95 samples and workload counters.

| Profile | Ticks | Sprint 6 p95 (ms) | Sprint 7 p50 / p95 / p99 (ms) | Sprint 7 p95 samples (ms) | Peak working set (MiB) | Paths / shots / damage / spatial candidates |
| --- | ---: | ---: | --- | --- | ---: | --- |
| Legacy 50 | 600 | 0.67 | 0.191 / 0.579 / 0.873 | 0.573, 0.579, 0.592 | 492.9 | 350 / 200 / 200 / 107142 |
| Legacy 100 | 600 | 1.06 | 0.444 / 0.809 / 1.312 | 0.769, 0.847, 0.809 | 508.2 | 700 / 472 / 472 / 570367 |
| Legacy 200 | 600 | 3.38 | 1.276 / 1.839 / 2.856 | 2.040, 1.837, 1.839 | 515.0 | 1616 / 840 / 838 / 2262442 |
| Legacy 400 | 80 | 15.78, 7.09 | 4.266 / 7.308 / 15.512 | 7.572, 7.308, 5.718 | 539.1 | 1138 / 368 / 366 / 1140538 |
| Advanced combat 100 | 600 | 1.03 | 0.544 / 0.963 / 1.515 | 0.983, 0.963, 0.934 | 501.9 | 645 / 562 / 690 / 501094 |

Path requests and combat counts were stable across the repeats and
matched the Sprint 6 workloads. The 400-actor p99 samples were 12.90,
15.51 and 17.81 ms, compared with 60.50 ms and 16.99 ms in Sprint 6.
These 400-actor runs used the 80-tick comparison window. Shared-host
timings alone cannot establish a hardware performance trend.

The Release C# logistics workload used the same 1,200 ticks and
fixtures as Sprint 6. Across three runs per size, accounting and
movement counters matched the Sprint 6 fixtures. The table gives
timing and working-set medians, and observed simulation counters.

| Trucks | Sprint 6 p95 (ms) | Sprint 7 p50 / p95 / p99 (ms) | Transactions / deliveries | Mean cycle (s) | Idle truck ticks / failures | Paths / replans / congestion | Credits | Working set (MiB) |
| ---: | ---: | --- | --- | ---: | --- | --- | ---: | ---: |
| 10 | 0.160 | 0.032 / 0.078 / 0.146 | 51 / 8 | 21.28 | 7251 / 0 | 25 / 0 / 21 | 800 | 117.2 |
| 20 | 0.294 | 0.062 / 0.173 / 0.345 | 88 / 15 | 24.54 | 14589 / 0 | 45 / 1 / 91 | 1500 | 109.7 |
| 50 | 0.747 | 0.208 / 0.392 / 0.695 | 148 / 27 | 26.99 | 38286 / 0 | 111 / 22 / 334 | 2700 | 134.8 |

### Measured HUD workload

The three 200-actor runs had 201 mobile actors at the end, 40 initially
selected, 120 measured ticks with a research center under
construction, 119 ticks with all three production queues active and
120 with an airborne scout and a tank being repaired. All three runs
had 587 path requests, 180 shots and 178 damage events. Each run
recorded 40 minimap refreshes including warmup, of which 12 displayed
at least one alert. The HUD samples are CPU costs.

| Repeat | Tick p50 / p95 / p99 (ms) | Minimap p95 (ms) | Info and alerts p95 (ms) | Selection p95 (ms) | Peak working set (MiB) |
| ---: | --- | ---: | ---: | ---: | ---: |
| 1 | 1.389 / 3.743 / 9.589 | 0.534 | 0.168 | 0.216 | 523.9 |
| 2 | 1.387 / 3.457 / 9.242 | 0.416 | 0.113 | 0.138 | 514.5 |
| 3 | 1.395 / 2.238 / 9.100 | 0.599 | 0.216 | 0.165 | 514.2 |

The first UI workload rejected its construction order. Its samples
are excluded from this table. The corrected workload kept a valid site
active for the entire measurement window and reports the count so a
missing site can be detected. There are no native Windows timings or
rendered FPS measurements from this run.

## Sprint 7.1 physical GPU benchmark procedure on Windows

Use the unpacked x64 Release playtest package on a native Windows
machine, with the display set to 1920×1080. Record the CPU, GPU, driver,
Windows build, renderer, resolution and source commit from `BUILD.txt`.
Keep the window in the foreground and close unrelated intensive tasks.
The comparison uses 600 measured ticks for 200 actors and 80 ticks
for 400. Run each size three times. A 30-second measured 400-actor
workload can also be collected separately to check sustained load.

```powershell
foreach ($repeat in 1..3) {
    foreach ($count in 200, 400) {
        $seconds = if ($count -eq 400) { '4' } else { '30' }
        Start-Process -FilePath .\IronDominion.exe -Wait -ArgumentList @(
            '--resolution', '1920x1080', '--disable-vsync', '--',
            '--benchmark', "$count", $seconds,
            "windows-1080p-$count-$repeat.json", '--v2-baseline'
        )
    }
}
```

The JSON records rendered FPS, frame p95/p99, simulation p50/p95/p99,
and memory. Use the graphical Compatibility path above for a direct
comparison. Record Forward+ as a separate workload if it is tested.
The Linux headless results provide simulation and HUD CPU timing only.

## Sprint 7.1 measured stabilization workloads

Three runs per profile used the Sprint 7 scenario, workload and
measurement window. The Godot 4.6.3 .NET Debug runs used headless
Compatibility on Debian 13 x64. The shared Intel Xeon Platinum 8573C
host provided a two-CPU quota. The logistics fixture used the .NET
10.0.404 SDK and Release assemblies. No heavy validation ran alongside
these measurements. The results describe this shared host only.

| Workload | Measured ticks | Sprint 7 median p95 (ms) | Sprint 7.1 median p50 / p95 / p99 (ms) | Sprint 7.1 p95 samples (ms) | Peak working set median (MiB) | Paths / shots / damage / spatial candidates |
| --- | ---: | ---: | --- | --- | ---: | --- |
| Legacy 50 | 600 | 0.579 | 0.200 / 0.741 / 1.606 | 0.741, 0.707, 0.747 | 485.2 | 350 / 200 / 200 / 107142 |
| Legacy 100 | 600 | 0.809 | 0.474 / 0.997 / 1.886 | 0.997, 1.103, 0.922 | 501.1 | 700 / 472 / 472 / 570367 |
| Legacy 200 | 600 | 1.839 | 1.408 / 2.624 / 4.436 | 2.398, 2.624, 3.206 | 515.5 | 1616 / 840 / 838 / 2262442 |
| Legacy 400 | 80 | 7.308 | 4.748 / 7.987 / 14.353 | 7.097, 7.987, 8.106 | 539.9 | 1138 / 368 / 366 / 1140538 |
| Advanced combat 100 | 600 | 0.963 | 0.620 / 1.232 / 2.326 | 1.232, 1.128, 1.621 | 503.3 | 645 / 562 / 690 / 501094 |

The 400-actor p99 samples were 14.353, 14.245, 15.461 ms.
The 400-actor comparison uses the same 80-tick window as Sprint 7.
The path and combat counters matched Sprint 7. Median p95 was higher
in every compatibility workload on this host. The 400-actor median
p99 was 14.353 ms, compared with 15.512 ms in Sprint 7. A controlled
hardware comparison is pending.

### Logistics

| Trucks | Sprint 7 median p95 (ms) | Sprint 7.1 median p50 / p95 / p99 (ms) | Sprint 7.1 p95 samples (ms) | Transactions / deliveries | Cycle (s) | Idle truck ticks / failures | Paths / replans / congestion | Credits | Peak working set median (MiB) |
| ---: | ---: | --- | --- | --- | ---: | --- | --- | ---: | ---: |
| 10 | 0.078 | 0.055 / 0.168 / 0.715 | 0.137, 0.168, 1.249 | 51 / 8 | 21.28 | 7251 / 0 | 25 / 0 / 21 | 800 | 118.7 |
| 20 | 0.173 | 0.064 / 0.319 / 0.651 | 0.177, 0.319, 0.324 | 88 / 15 | 24.54 | 14589 / 0 | 45 / 1 / 91 | 1500 | 111.0 |
| 50 | 0.392 | 0.261 / 0.495 / 1.448 | 0.451, 0.495, 2.590 | 148 / 27 | 26.99 | 38286 / 0 | 111 / 22 / 334 | 2700 | 137.7 |

All truck workloads matched Sprint 7 delivery counts and path counts.

### Tactical HUD and navigation diagnostics

| Repeat | Tick p50 / p95 / p99 (ms) | Minimap / info and alerts / selection p95 (ms) | Active actors / construction ticks | HUD samples / alert samples | Peak working set (MiB) |
| ---: | --- | --- | --- | --- | ---: |
| 1 | 1.670 / 3.410 / 9.047 | 0.447 / 0.126 / 0.179 | 201 / 120 | 40 / 12 | 520.2 |
| 2 | 1.545 / 3.478 / 11.206 | 0.707 / 0.240 / 0.298 | 201 / 120 | 40 / 12 | 515.2 |
| 3 | 1.982 / 4.404 / 12.376 | 1.714 / 0.123 / 0.306 | 201 / 120 | 40 / 12 | 517.0 |

Each HUD run made 587 path requests, with 119 ticks of simultaneous
production and 120 ticks each of airborne scouting and active repair.
The HUD figures cover CPU preparation and updates. Native rendered FPS
and frame latency remain pending. The [stabilization
report](v2/22-G1-STABILIZATION-REPORT.md) records passage clearance,
waiting, minimum separation, path counts and combat approach probes
from real Godot navigation fixtures and matches.

## Sprint 7.2 graphical measurement on Windows

Use the extracted x64 Release package at 1920×1080. The reference
machine is a Core i5-11400, RTX 4060 and 16 GB RAM. Record the
actual hardware, driver, Windows version and `BUILD.txt` commit.
Keep the game in the foreground and workloads sequential. Run
50, 100, 200 and 400 actors three times for each configuration.
To compare equivalent CPU workloads, use the separate Sprint 7.1
headless loop and its original 80-tick window at 400 actors.

```powershell
foreach ($repeat in 1..3) {
    foreach ($preset in @('low', 'medium', 'high')) {
        $renderer = @('--rendering-method', 'gl_compatibility')
        if ($preset -eq 'high') {
            $renderer = @('--rendering-method', 'forward_plus', '--rendering-driver', 'vulkan')
        }
        foreach ($count in 50, 100, 200, 400) {
            Start-Process -FilePath .\IronDominion.exe -Wait -ArgumentList (
                $renderer + @('--resolution', '1920x1080', '--disable-vsync', '--',
                    '--benchmark', "$count", '30', "graphics-$preset-$count-$repeat.json",
                    '--v2-baseline', '--graphics', $preset)
            )
        }
    }
}
```

Check the report's actual renderer after each run for fallback.
Isolate preset cost by repeating High with Compatibility or Medium
with Forward+ on the same device. The JSON records frame and
simulation percentiles, FPS, peak working set, scene startup time,
and a final render sample with object, draw call, primitive,
visible-actor, LOD, effect and available video-memory counts.
Renderer object and primitive counts include multiple render passes
where applicable. Use a GPU performance counter or hardware profiler
alongside the run for utilization and dedicated memory. A zero memory
counter from the renderer means the metric is unavailable there.
The targets remain 60 FPS at 200 mobile actors in Medium or High and
a stable 20 Hz simulation at 400.

Cloud graphics capture used Compatibility and Mesa llvmpipe. No
physical GPU or native Windows results were collected. The local
Forward+ request reported missing `VK_KHR_surface` and Godot
fell back to OpenGL. Native graphical targets remain pending.

The matched 1280×720 captures provide single-frame draw counters.
They include HUD and fog drawing. Renderer primitives include the
render passes counted by Godot.

| Frame | Baseline draws / primitives | Sprint 7.2 draws / primitives |
| --- | --- | --- |
| Desert Supply base | 62 / 65,680 | 67 / 74,060 |
| Desert Supply wide | 100 / 67,004 | 124 / 42,776 |
| Depot tank close | 69 / 107,586 | 69 / 111,842 |
| Depot live cannon burst | 124 / 282,192 | 124 / 288,440 |

### Reference geometry and resource budgets

| Asset | Near triangles | Tactical triangles | Wide triangles |
| --- | ---: | ---: | ---: |
| Tank, hull + turret + gun | 11,756 | 6,216 | 608 |
| Shared track belts | 72 | 72 | 72 |
| Four-member rifle squad | 20,224 | 7,776 | 7,776 |
| Headquarters | 864 | 864 | 432 |

These are source triangles measured by the Godot graphics smoke before
any importer or renderer reductions. The squad uses 64 bones and has
no sampled uniform texture. The tank's three 2048² maps share a single
layout and are reused by both teams and all LODs. Full RGBA8 copies
with mipmaps would use about 64 MiB combined, before any import or
driver compression. HQ and terrain surfaces use vertex color and
shared procedural materials. Large-scene CPU timings and physical
GPU budgets are evaluated independently.

### Sprint 7.2 headless CPU comparison

The headless series uses the same simulation windows and workloads as
Sprint 7.1. Runs use Godot 4.6.3 .NET Debug, the Medium graphics preset,
Debian 13 x86-64 and a shared Intel Xeon Platinum 8573C host with a
two-CPU quota.
The graphics captures and match fixtures finished before these runs.
Milliseconds are medians over three runs unless samples are listed.
Scene load measures battlefield setup after the Godot process starts.

| Workload | Measured ticks | Sprint 7.1 median p95 (ms) | Sprint 7.2 p50 / p95 / p99 (ms) | Sprint 7.2 p95 samples (ms) | Working set (MiB) | Scene load (ms) | Paths / shots / damage / spatial candidates |
| --- | ---: | ---: | --- | --- | ---: | ---: | --- |
| Legacy 50 | 600 | 0.741 | 0.205 / 0.611 / 1.013 | 0.610, 0.611, 0.642 | 496.4 | 1074.2 | 350 / 200 / 200 / 107142 |
| Legacy 100 | 600 | 0.997 | 0.455 / 0.971 / 1.974 | 0.933, 1.008, 0.971 | 502.3 | 1194.3 | 700 / 472 / 472 / 570367 |
| Legacy 200 | 600 | 2.624 | 1.359 / 2.282 / 4.321 | 2.282, 2.043, 3.208 | 522.2 | 1473.4 | 1616 / 840 / 838 / 2262442 |
| Legacy 400 | 80 | 7.987 | 4.638 / 7.374 / 16.957 | 6.654, 7.374, 9.653 | 549.7 | 1375.2 | 1138 / 368 / 366 / 1140538 |
| Advanced combat 100 | 600 | 1.232 | 0.572 / 1.167 / 2.282 | 1.167, 0.988, 1.285 | 523.3 | 1298.6 | 645 / 562 / 690 / 501094 |

The 400-actor profile used the same 80 measured ticks as Sprint 7.1.
Its p99 samples were 17.941, 16.216, 16.957 ms, with a median of 16.957 ms
against 14.353 ms in Sprint 7.1. Timing on the shared host varies.
Paths, shots, damage and spatial candidates matched Sprint 7.1 for all
15 runs. These headless results measure simulation CPU time.

## Sprint 7.3 matched render counters

The graphical fixture in the [visual transformation report](v2/26-VISUAL-TRANSFORMATION.md)
was captured at 1920×1080 in Compatibility and Medium on Debian 13
using Godot 4.6.3 .NET and Mesa 25.0.7 llvmpipe. Each pair uses the
same camera and scenario state. These are observed single-frame
renderer counters, including the HUD and fog passes.

| Frame | Sprint 7.2 draws / primitives | Sprint 7.3 draws / primitives |
| --- | ---: | ---: |
| Desert Supply starting base | 67 / 74,060 | 85 / 84,972 |
| Developed base at 60 m | 229 / 62,684 | 201 / 91,436 |
| Multi-building view at 39 m | 208 / 102,480 | 177 / 127,400 |
| Western map boundary | 285 / 73,518 | 294 / 108,308 |
| Tactical HUD and mixed selection | 242 / 67,012 | 219 / 95,474 |
| Depot live cannon burst | 124 / 291,324 | 127 / 291,746 |

The continuous landscape and new silhouettes increase primitive
counts. The developed-base and tactical examples have fewer draw
calls. These counters alone cannot establish frame times or GPU
cost. The Forward+ launch probe reported missing `VK_KHR_surface`
and switched to OpenGL. This host exposed no physical GPU.

For native validation on the i5-11400, RTX 4060 and 16 GB reference
machine, follow the [1080p Windows workload matrix](#sprint-72-graphical-measurement-on-windows)
with the 7.3 executable and record the commit from `BUILD.txt`.
Compare 50, 100, 200 and 400 actors, checking the reported renderer
after each run. Use the real Desert Supply launcher in addition to
the standardized depot benchmarks. Record a repeatable developed-base
tour while logistics and production are active, including a view
toward the western boundary. Use the same save, camera views, preset
and run time for comparison. A native 60 FPS result at 200 actors and
Forward+ appearance both remain to be measured.

### Headless 400-actor regression sample

Three sequential Godot 4.6.3 .NET Debug runs used the legacy roster
and ticks 101–180 on the Debian 13 shared host. The reported simulation
percentiles exclude presentation and rendering. A headless process
can take longer than 50 ms per whole tick at this scale.

```bash
for run in 1 2 3; do
  "$GODOT_BIN" --headless --fixed-fps 20 --path game -- \
    --benchmark 400 4 "/tmp/sprint73-legacy-400-$run.json" --v2-baseline --graphics medium
done
```

| Sample | Tick p50 / p95 / p99 (ms) | Peak working set (MiB) |
| --- | --- | ---: |
| Sprint 7.2 median | 4.638 / 7.374 / 16.957 | 549.7 |
| Sprint 7.3 run 1 | 4.304 / 6.334 / 14.584 | 542.3 |
| Sprint 7.3 run 2 | 4.461 / 7.673 / 15.024 | 545.1 |
| Sprint 7.3 run 3 | 4.397 / 6.539 / 19.692 | 534.0 |
| Sprint 7.3 median | 4.397 / 6.539 / 15.024 | 542.3 |

Every run reproduced 1,138 path requests, 368 shots, 366 damage events
and 1,140,538 spatial candidates. Shared-host timing varies. This
isolated simulation sample does not establish rendered frame rates or
a native real-time 400-actor result.
