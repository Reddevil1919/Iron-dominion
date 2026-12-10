using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class ResourceSystem
{
    private readonly Dictionary<string, ResourceNodeState> _stocks;

    public ResourceSystem(ImmutableArray<ResourceNodeDefinition> definitions)
    {
        if (definitions.Any(node => node.InitialStock < 0 || string.IsNullOrWhiteSpace(node.Id)
            || !float.IsFinite(node.InteractionRadius) || node.InteractionRadius <= 0))
            throw new ArgumentException("Invalid resource definition.", nameof(definitions));
        _stocks = definitions.ToDictionary(node => node.Id, node =>
            new ResourceNodeState(node.Id, node.InitialStock, 0), StringComparer.Ordinal);
    }

    public bool Contains(string id) => _stocks.ContainsKey(id);
    public ResourceNodeState this[string id] => _stocks[id];

    public ImmutableArray<ResourceNodeState> Capture() => _stocks.Values.OrderBy(node => node.Id, StringComparer.Ordinal).ToImmutableArray();

    public int Reserve(string id, int capacity)
    {
        var node = _stocks[id];
        var amount = Math.Min(node.Available, capacity);
        _stocks[id] = node with { Available = node.Available - amount, Reserved = node.Reserved + amount };
        return amount;
    }

    public void Release(string id, int amount) => ChangeReservation(id, amount, release: true);
    public void Withdraw(string id, int amount) => ChangeReservation(id, amount, release: false);

    private void ChangeReservation(string id, int amount, bool release)
    {
        var node = _stocks[id];
        if (amount <= 0 || amount > node.Reserved)
            throw new InvalidOperationException("Invalid resource reservation transfer.");
        _stocks[id] = node with { Available = node.Available + (release ? amount : 0), Reserved = node.Reserved - amount };
    }

    public void Restore(ImmutableArray<ResourceNodeState> nodes)
    {
        if (nodes.IsDefault || nodes.Length != _stocks.Count || nodes.Select(node => node?.Id).Distinct().Count() != nodes.Length)
            throw new InvalidDataException("Invalid resource stock list.");
        foreach (var node in nodes)
        {
            if (node is null || !_stocks.TryGetValue(node.Id, out var original) || node.Available < 0 || node.Reserved < 0
                || (long)node.Available + node.Reserved > original.Available)
                throw new InvalidDataException("Invalid resource stock.");
            _stocks[node.Id] = node;
        }
    }
}
