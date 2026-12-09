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
