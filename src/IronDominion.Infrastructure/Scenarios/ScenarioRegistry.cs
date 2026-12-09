using System.Collections.Immutable;

namespace IronDominion.Infrastructure.Scenarios;

public sealed class ScenarioRegistry
{
    private readonly ImmutableSortedDictionary<string, ScenarioDefinition> _definitions;

    internal ScenarioRegistry(IEnumerable<ScenarioDefinition> definitions)
    {
        var index = ImmutableSortedDictionary.CreateBuilder<string, ScenarioDefinition>(StringComparer.Ordinal);
        foreach (var scenario in definitions)
            if (!index.TryAdd(scenario.Id, scenario))
                throw new InvalidDataException($"Duplicate scenario ID '{scenario.Id}'.");
        _definitions = index.ToImmutable();
    }

    public IEnumerable<ScenarioDefinition> Definitions => _definitions.Values;

    public ScenarioDefinition Get(string id) => _definitions.TryGetValue(id, out var scenario)
        ? scenario : throw new InvalidDataException($"Unknown scenario '{id}'. Available: {string.Join(", ", _definitions.Keys)}.");
}
