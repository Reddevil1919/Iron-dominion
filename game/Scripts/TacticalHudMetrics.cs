using System.Diagnostics;

namespace IronDominion.Game;

internal sealed class TacticalHudMetrics
{
    private readonly List<double> _minimap = [];
    private readonly List<double> _hud = [];
    private readonly List<double> _selection = [];
    private int _activeAlertSamples;

    internal void Add(long hudStartedAt, long mapStartedAt, int alerts)
    {
        if (alerts > 0)
            _activeAlertSamples++;
        _hud.Add(Stopwatch.GetElapsedTime(hudStartedAt, mapStartedAt).TotalMilliseconds);
        _minimap.Add(Stopwatch.GetElapsedTime(mapStartedAt).TotalMilliseconds);
    }

    internal void AddSelection(long startedAt) =>
        _selection.Add(Stopwatch.GetElapsedTime(startedAt).TotalMilliseconds);

    internal object Summarize() => new { Samples = _minimap.Count, MinimapP95 = Percentile(_minimap),
        ActiveAlertSamples = _activeAlertSamples, HudP95 = Percentile(_hud), SelectionP95 = Percentile(_selection) };

    private static double Percentile(List<double> samples)
    {
        samples.Sort();
        return samples.Count == 0 ? 0 : samples[(int)Math.Ceiling(samples.Count * 0.95) - 1];
    }
}
