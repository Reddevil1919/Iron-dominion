using System.Collections.Frozen;
using System.Collections.Immutable;

namespace IronDominion.Domain;

public sealed record PowerDefinition(int Supply, int Demand);
public sealed record EconomicRules(string Fingerprint, int CargoCapacity, int LoadingTicks, int UnloadingTicks,
    FrozenDictionary<BuildingKind, PowerDefinition> Power);
public sealed record ResourceNodeDefinition(string Id, SimVector Position, int InitialStock, float InteractionRadius);
public sealed record ResourceNodeState(string Id, int Available, int Reserved)
{
    public bool Exhausted => Available == 0 && Reserved == 0;
}
public enum LogisticsPhase { Idle, ToSource, Loading, ToDepot, Unloading, Reassigning, Blocked }
public sealed record LogisticsAssignment(string? PreferredSource, EntityId? PreferredDepot);
public sealed record SupplyTruckState(EntityId Truck, LogisticsAssignment? Assignment, LogisticsPhase Phase,
    int Cargo = 0, string? Source = null, EntityId? Depot = null, SimVector? Dock = null,
    int Reserved = 0, int RemainingTicks = 0, long RetryTick = 0, long CycleTick = 0);
public sealed record SupplyDepotState(EntityId Depot, EntityId? DockedTruck);
public readonly record struct PowerBalance(long Supply, long Demand)
{
    public long Surplus => Supply - Demand;
    public bool Deficit => Supply < Demand;
}
public sealed record LogisticsCheckpoint(ImmutableArray<ResourceNodeState> Nodes, ImmutableArray<SupplyTruckState> Trucks,
    ImmutableArray<LogisticsLedger> Ledgers, ImmutableArray<ResourceDiscovery> Discovery);
public sealed record ResourceDiscovery(PlayerId Player, ImmutableArray<string> Nodes);
public sealed record LogisticsLedger(PlayerId Player, long Delivered = 0, long Lost = 0, long Failed = 0,
    long Deliveries = 0, long CycleTicks = 0, long IdleTicks = 0, long Transactions = 0, long RouteRequests = 0);
public sealed record EconomicObservation(PowerBalance Power, LogisticsLedger Ledger, long HeadquartersCredits,
    long SectorCredits, ImmutableArray<ResourceNodeDefinition> Resources, ImmutableArray<ResourceNodeState> Stocks,
    ImmutableArray<SupplyTruckState> Trucks, ImmutableArray<SupplyDepotState> Depots, int IdleBuilders)
{
    public long ResourcesRemaining => Stocks.Sum(node => (long)node.Available + node.Reserved);
    public long Transported => Trucks.Sum(truck => (long)truck.Cargo);
    public int IdleTrucks => Trucks.Count(truck => truck.Phase == LogisticsPhase.Idle);
}
public sealed record ResourceTransaction(long Tick, PlayerId Player, EntityId Truck, int Amount, string Operation) : IGameEvent;
public sealed record PowerChanged(long Tick, PlayerId Player, PowerBalance Power) : IGameEvent;
public sealed record LogisticsOrder(PlayerId Player, long ExecuteAtTick, long Sequence, EntityId Truck,
    string? Source = null, EntityId? Depot = null, bool Stop = false) : GameCommand(Player, ExecuteAtTick, Sequence);
public sealed record SiteOrder(PlayerId Player, long ExecuteAtTick, long Sequence, SimVector Position,
    EntityId? Builder = null, bool Cancel = false) : GameCommand(Player, ExecuteAtTick, Sequence);
