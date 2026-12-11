using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;
using IronDominion.Application;
using IronDominion.Domain;
using IronDominion.Simulation;

namespace IronDominion.Game;

internal sealed class BattlefieldBenchmark(BenchmarkOptions options, IReadOnlyList<Unit> units, bool advanced) : IDisposable
{
    private const int WarmupSeconds = 5;
    private const int OrderIntervalTicks = 80;
    private readonly long _createdAt = Stopwatch.GetTimestamp();
    private readonly Process _process = Process.GetCurrentProcess();
    private readonly List<double> _frameMs = new();
    private readonly List<double> _tickMs = new();
    private long _startedAt;
    private long _lastFrame;
    private long _lastMemorySample;
    private long _firstPathRequests;
    private long _peakWorkingSet;
    private int _accepted;
    private int _rejected;
    private int _shots;
    private int _damageEvents;
    private int _destroyedActors;
    private bool _finished;
    internal Func<Godot.Collections.Dictionary>? Graphics { get; set; }
    internal double SceneLoadMs { get; set; }
    internal TacticalHudMetrics? HudMetrics { get; } = options.Ui ? new() : null;
    private CombatMetrics _firstCombat;
    private CombatMetrics _lastCombat;
    private int _repairTicks;
    private int _allQueuesTicks;
    private int _scoutTicks;
    private int _constructionTicks;
    private string? _constructionRejection;
    private int WarmupTicks => options.Depot ? DepotBenchmarkScenario.WarmupTicks : WarmupSeconds * GameConfiguration.FixedTickRate;
    private long EndTick => WarmupTicks + (long)options.Seconds * GameConfiguration.FixedTickRate;

    public static Unit[] CreateRoster(BenchmarkOptions options, PlayerId blue, PlayerId orange, bool advanced = false)
    {
        var count = options.Units / 2;
        var rows = (count + 3) / 4;
        var units = new Unit[options.Units];
        for (var team = 0; team < 2; team++)
        for (var i = 0; i < count; i++)
        {
            var x = (13 + 2 * (i % 4)) * (team == 0 ? -1 : 1);
            var z = -48f + i / 4 * 96f / (rows - 1);
            var kind = i % 5 == 0 ? UnitKind.Tank : UnitKind.InfantrySquad;
            if (advanced)
                kind = (i % 10) switch
                {
                    1 or 6 => UnitKind.AntiTankSquad,
                    2 or 7 => UnitKind.MobileAirDefense,
                    3 => UnitKind.ReconHelicopter,
                    _ => kind
                };
            units[team * count + i] = new Unit(new EntityId(100 + team * count + i),
                team == 0 ? blue : orange, new SimVector(x, z), kind, 1_000_000);
        }
        if (options.Depot)
            DepotBenchmarkScenario.PlaceSupportUnits(units);
        return units;
    }

    public void ScheduleOrders(GameSession session)
    {
        var tick = session.World.Tick + 1;
        if (tick % OrderIntervalTicks != 0)
            return;

        var advance = tick / OrderIntervalTicks % 2 == 1;
        foreach (var unit in units)
        {
            if (options.Depot && (unit.Id == DepotBenchmarkScenario.Tank || unit.Id == DepotBenchmarkScenario.Engineer
                || unit.Id == DepotBenchmarkScenario.Scout))
                continue;
            if (session.World.LivingUnitOwner(unit.Id) is not { } owner)
                continue;

            var start = unit.Position;
            var forward = Math.Abs(start.Z) >= 22 && advance;
            var destination = advance
                ? new SimVector(forward ? 6 * Math.Sign(start.X) : start.X, start.Z + 3)
                : start;
            session.Commands.ScheduleMove(owner, [unit.Id], destination);
        }
    }

    public void RecordTick(long startedAt, IReadOnlyList<IGameEvent> events, IReadOnlyWorld world, CombatMetrics combat)
    {
        var elapsed = Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds;
        _lastCombat = combat;
        if (options.Ui && _constructionRejection is null)
            _constructionRejection = events.OfType<CommandProcessed>()
                .FirstOrDefault(order => order.Command is BuildCommand && !order.Result.Accepted)?.Result.RejectionCode;
        if (_finished || (options.FixedTickWindow
            ? world.Tick <= WarmupTicks || world.Tick > EndTick
            : _startedAt == 0))
            return;

        _tickMs.Add(elapsed);
        if (options.Ui && !world.ConstructionSites.IsEmpty)
            _constructionTicks++;
        if (options.Depot)
        {
            if (world.RepairingTank(DepotBenchmarkScenario.Engineer) == DepotBenchmarkScenario.Tank)
                _repairTicks++;
            if (world.UnitAltitude(DepotBenchmarkScenario.Scout) > 0)
                _scoutTicks++;
            if (world.TrainingQueue(DepotBenchmarkScenario.Barracks).Count > 0
                && world.TrainingQueue(DepotBenchmarkScenario.Factory).Count > 0
                && world.TrainingQueue(DepotBenchmarkScenario.Airport(options.Units)).Count > 0)
                _allQueuesTicks++;
        }
        foreach (var gameEvent in events)
        {
            switch (gameEvent)
            {
                case ShotFired or WeaponFired: _shots++; break;
                case EntityDamaged: _damageEvents++; break;
                case EntityDestroyed: _destroyedActors++; break;
            }
            if (gameEvent is not CommandProcessed order)
                continue;

            if (order.Result.Accepted)
                _accepted++;
            else
                _rejected++;
        }
    }

    public bool RecordFrame(int activeUnits, long pathRequests, long tick)
    {
        if (_finished)
            return false;

        var now = Stopwatch.GetTimestamp();
        if (_startedAt == 0)
        {
            if (options.FixedTickWindow ? tick < WarmupTicks
                : Stopwatch.GetElapsedTime(_createdAt, now).TotalSeconds < WarmupSeconds)
                return false;

            _startedAt = _lastFrame = now;
            _firstPathRequests = pathRequests;
            _firstCombat = _lastCombat;
            SampleMemory(now);
            return false;
        }

        _frameMs.Add(Stopwatch.GetElapsedTime(_lastFrame, now).TotalMilliseconds);
        _lastFrame = now;
        if (Stopwatch.GetElapsedTime(_lastMemorySample, now).TotalSeconds >= 1)
            SampleMemory(now);

        var duration = Stopwatch.GetElapsedTime(_startedAt, now).TotalSeconds;
        if (options.FixedTickWindow ? tick < EndTick : duration < options.Seconds)
            return false;

        _finished = true;
        if (options.Ui && _constructionTicks == 0)
            GD.PushError($"Tactical HUD benchmark did not sustain construction ({_constructionRejection ?? "no site"}).");
        SampleMemory(now);
        WriteReport(activeUnits, pathRequests - _firstPathRequests, duration);
        return true;
    }

    private void SampleMemory(long now)
    {
        _process.Refresh();
        _peakWorkingSet = Math.Max(_peakWorkingSet, _process.WorkingSet64);
        _lastMemorySample = now;
    }

    private void WriteReport(int activeUnits, long pathRequests, double wallSeconds)
    {
        var display = DisplayServer.GetName();
        var report = new
        {
            schemaVersion = 1,
            requestedUnits = options.Units,
            activeUnits,
            requestedSeconds = options.Seconds,
            warmupSeconds = options.Depot
                ? DepotBenchmarkScenario.WarmupTicks / GameConfiguration.FixedTickRate : WarmupSeconds,
            scenario = options.Depot ? new
            {
                name = "depot-milestone",
                firstMeasuredTick = DepotBenchmarkScenario.WarmupTicks + 1,
                lastMeasuredTick = EndTick,
                simultaneousQueueTicks = _allQueuesTicks,
                activeRepairTicks = _repairTicks,
                airborneScoutTicks = _scoutTicks
            } : null,
            profile = advanced ? "v2-advanced-combat" : options.V2 ? "v2-sprint-1" : null,
            measurementTicks = options.FixedTickWindow ? new { first = WarmupTicks + 1, last = EndTick } : null,
            wallSeconds,
            display,
            renderer = RenderingServer.GetCurrentRenderingMethod(),
            driver = RenderingServer.GetCurrentRenderingDriverName(),
            adapter = RenderingServer.GetVideoAdapterName(),
            adapterApiVersion = RenderingServer.GetVideoAdapterApiVersion(),
            adapterVendor = RenderingServer.GetVideoAdapterVendor(),
            viewport = DisplayServer.WindowGetSize().ToString(),
            os = RuntimeInformation.OSDescription,
            architecture = RuntimeInformation.ProcessArchitecture.ToString(),
            processorCount = System.Environment.ProcessorCount,
            godot = Engine.GetVersionInfo()["string"].AsString(),
            frameSamples = _frameMs.Count,
            tacticalHud = HudMetrics?.Summarize(),
            graphics = Graphics is { } collect ? JsonSerializer.Deserialize<JsonElement>(Godot.Json.Stringify(collect())) : (JsonElement?)null,
            sceneLoadMs = SceneLoadMs,
            uiConstructionTicks = options.Ui ? _constructionTicks : (int?)null,
            uiConstructionRejection = _constructionRejection,
            renderedFps = display == "headless" ? (double?)null : _frameMs.Count / wallSeconds,
            frameTimeMs = Summarize(_frameMs),
            simulationSamples = _tickMs.Count,
            simulationTicksPerSecond = _tickMs.Count / wallSeconds,
            simulationTimeMs = Summarize(_tickMs),
            pathRequests,
            acceptedMoveOrders = _accepted,
            rejectedMoveOrders = _rejected,
            shots = _shots,
            weaponEvaluations = _lastCombat.WeaponEvaluations - _firstCombat.WeaponEvaluations,
            spatialCandidates = _lastCombat.SpatialCandidates - _firstCombat.SpatialCandidates,
            projectilesLaunched = _lastCombat.ProjectilesLaunched - _firstCombat.ProjectilesLaunched,
            projectileImpacts = _lastCombat.ProjectileImpacts - _firstCombat.ProjectileImpacts,
            damageEvents = _damageEvents,
            destroyedActors = _destroyedActors,
            peakWorkingSetBytes = _peakWorkingSet,
            managedHeapBytes = GC.GetTotalMemory(forceFullCollection: false)
        };
        Directory.CreateDirectory(Path.GetDirectoryName(options.ReportPath)!);
        File.WriteAllText(options.ReportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"Battlefield benchmark completed: {options.ReportPath}");
    }

    private static object Summarize(List<double> samples)
    {
        samples.Sort();
        return new
        {
            p50 = Percentile(samples, 0.50),
            p95 = Percentile(samples, 0.95),
            p99 = Percentile(samples, 0.99)
        };
    }

    private static double Percentile(List<double> sorted, double fraction) =>
        sorted.Count == 0 ? 0 : sorted[(int)Math.Ceiling(sorted.Count * fraction) - 1];

    public void Dispose() => _process.Dispose();
}

internal sealed record BenchmarkOptions(int Units, int Seconds, string ReportPath, bool Depot, bool V2, bool Ui)
{
    public bool FixedTickWindow => Depot || V2;

    public static BenchmarkOptions? Parse(string[] args)
    {
        var index = Array.IndexOf(args, "--benchmark");
        if (index < 0)
            return null;

        var v2 = args.Contains("--v2-baseline");
        var depot = args.Contains("--depot-milestone");
        var ui = args.Contains("--ui-heavy");
        if (v2 && depot)
            throw new InvalidDataException("Choose either --v2-baseline or --depot-milestone.");

        if (args.Length < index + 4
            || !int.TryParse(args[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out var units)
            || (units is not (50 or 100 or 200) && !(v2 && units == 400))
            || !int.TryParse(args[index + 2], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            || seconds <= 0
            || string.IsNullOrWhiteSpace(args[index + 3]))
            throw new InvalidDataException("Usage: -- --benchmark <50|100|200|400> <seconds> <report.json> (400 requires --v2-baseline).");

        if (ui && (!depot || units != 200))
            throw new InvalidDataException("The UI workload requires 200 actors and --depot-milestone.");
        if (depot && ((!ui && units == 200) || seconds > 6))
            throw new InvalidDataException("The depot milestone uses 50 or 100 units and at most six measured simulation seconds.");

        try
        {
            return new BenchmarkOptions(units, seconds, Path.GetFullPath(args[index + 3]), depot, v2, ui);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException("Invalid benchmark report path.", exception);
        }
    }
}
