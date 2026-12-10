using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class PowerSystem(WorldEntities world, UnitCombat combat, PlayerEconomy economy, EconomicRules rules)
{
    private Dictionary<PlayerId, PowerBalance> _balances = [];

    public PowerBalance Balance(PlayerId player) => _balances.GetValueOrDefault(player);
    public int Work(PlayerId player) => Balance(player).Deficit ? 1 : 2;

    public void Refresh(long tick, List<IGameEvent>? events = null)
    {
        var before = _balances;
        _balances = economy.Credits.Keys.ToDictionary(player => player, _ => default(PowerBalance));
        foreach (var building in world.Buildings)
        {
            if (!rules.Power.TryGetValue(building.Kind, out var definition) || combat.Health[building.Id] <= 0)
                continue;
            var owner = building.Owner!.Value;
            var balance = Balance(owner);
            _balances[owner] = new(balance.Supply + definition.Supply, balance.Demand + definition.Demand);
        }
        if (events is not null)
            foreach (var player in _balances.Keys.OrderBy(id => id.Value))
                if (before.GetValueOrDefault(player).Deficit != _balances[player].Deficit)
                    events.Add(new PowerChanged(tick, player, _balances[player]));
    }
}
