using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class PlayerEconomy
{
    private readonly GameConfiguration _configuration;
    private readonly WorldEntities _world;
    private readonly PlayerId[] _players;
    private readonly Dictionary<PlayerId, long> _remainders = new();
    private readonly Dictionary<PlayerId, PassiveIncomeCheckpoint> _passive = new();

    public long HeadquartersCredits(PlayerId id) => _passive.GetValueOrDefault(id).Headquarters;
    public long SectorCredits(PlayerId id) => _passive.GetValueOrDefault(id).Sectors;

    public bool TryCredit(PlayerId player, int amount)
    {
        if (amount < 0 || !Credits.TryGetValue(player, out var balance) || amount > int.MaxValue - balance)
            return false;
        Credits = Credits.SetItem(player, balance + amount);
        return true;
    }


    public PlayerEconomy(WorldEntities world, GameConfiguration configuration,
        IReadOnlyDictionary<EntityId, int> health, ImmutableArray<SectorState> sectors)
    {
        _configuration = configuration;
        _world = world;
        _players = world.Units.Cast<WorldEntity>().Concat(world.Buildings).Concat(world.Sectors)
            .Select(entity => entity.Owner).OfType<PlayerId>().Distinct().OrderBy(player => player.Value).ToArray();
        Credits = _players.ToImmutableDictionary(player => player, _ => configuration.StartingCredits);
        Income = _players.ToImmutableDictionary(player => player, player => CalculateIncome(player, health, sectors));
    }

    public ImmutableDictionary<PlayerId, int> Credits { get; private set; }
    public ImmutableDictionary<PlayerId, long> Income { get; private set; }

    public ImmutableArray<PlayerCheckpoint> Capture() => _players.Select(player =>
        new PlayerCheckpoint(player, Credits[player], _remainders.GetValueOrDefault(player),
            _passive.TryGetValue(player, out var passive) ? passive : null)).ToImmutableArray();

    public void Restore(ImmutableArray<PlayerCheckpoint> players,
        IReadOnlyDictionary<EntityId, int> health, ImmutableArray<SectorState> sectors)
    {
        Credits = players.ToImmutableDictionary(player => player.Id, player => player.Credits);
        Income = _players.ToImmutableDictionary(player => player, player => CalculateIncome(player, health, sectors));
        foreach (var player in players)
        {
            _remainders.Add(player.Id, player.IncomeRemainder);
            if (player.Passive is { } passive)
                _passive.Add(player.Id, passive);
        }
    }

    public bool TrySpend(PlayerId player, int cost)
    {
        var balance = Credits[player];
        if (cost < 0 || balance < cost)
            return false;

        Credits = Credits.SetItem(player, balance - cost);
        return true;
    }

    public void Accrue(IReadOnlyDictionary<EntityId, int> health, ImmutableArray<SectorState> sectors)
    {
        foreach (var player in _players)
        {
            var rate = CalculateIncome(player, health, sectors);
            Income = Income.SetItem(player, rate);
            if (_configuration.Economic is not null)
            {
                var state = _passive.GetValueOrDefault(player);
                var sectorRate = (long)sectors.Count(sector => sector.Owner == player) * _configuration.SectorIncomePerSecond;
                var hq = state.HeadquartersRemainder + rate - sectorRate;
                var sector = state.SectorRemainder + sectorRate;
                var hqPaid = Math.Min(int.MaxValue - Credits[player], hq / _configuration.TickRate);
                var sectorPaid = Math.Min(int.MaxValue - Credits[player] - hqPaid, sector / _configuration.TickRate);
                _passive[player] = new(checked(state.Headquarters + hqPaid), checked(state.Sectors + sectorPaid),
                    hq % _configuration.TickRate, sector % _configuration.TickRate);
                Credits = Credits.SetItem(player, Credits[player] + (int)(hqPaid + sectorPaid));
                continue;
            }
            var total = _remainders.GetValueOrDefault(player) + rate;
            var wholeCredits = total / _configuration.TickRate;
            _remainders[player] = total % _configuration.TickRate;
            Credits = Credits.SetItem(player, (int)Math.Min(int.MaxValue, Credits[player] + wholeCredits));
        }
    }

    public void PublishChanges(long tick, ImmutableDictionary<PlayerId, int> before, List<IGameEvent> events)
    {
        if (before == Credits)
            return;

        foreach (var player in _players)
        {
            var balance = Credits[player];
            var delta = balance - before[player];
            if (delta != 0)
                events.Add(new CreditsChanged(tick, player, delta, balance));
        }
    }

    private long CalculateIncome(PlayerId player, IReadOnlyDictionary<EntityId, int> health,
        ImmutableArray<SectorState> sectors)
    {
        var hasHeadquarters = _world.Buildings.Any(building => building.Kind == BuildingKind.Headquarters
            && building.Owner == player && health[building.Id] > 0);
        var ownedSectors = sectors.Count(sector => sector.Owner == player);
        return (hasHeadquarters ? (long)_configuration.HeadquartersIncomePerSecond : 0L)
            + (long)ownedSectors * _configuration.SectorIncomePerSecond;
    }
}
