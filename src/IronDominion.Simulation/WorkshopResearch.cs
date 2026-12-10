using System.Collections.Immutable;
using IronDominion.Domain;

namespace IronDominion.Simulation;

internal sealed class WorkshopResearch(WorldEntities world, UnitCombat combat, PlayerEconomy economy, WorkshopRules rules)
{
    public ImmutableDictionary<PlayerId, WorkshopResearchState> States { get; private set; } =
        ImmutableDictionary<PlayerId, WorkshopResearchState>.Empty;

    public WorkshopRules Rules => rules;

    public bool IsAcquired(PlayerId player) => States.GetValueOrDefault(player) is { RemainingTicks: 0 };

    public CommandResult Order(ResearchWorkshopCommand command)
    {
        if (world.Find(command.Center) is not Building { Kind: BuildingKind.ResearchCenter } center)
            return new(false, "invalid_research_center");
        if (center.Owner != command.Player)
            return new(false, "not_owner");
        if (combat.Health[center.Id] == 0)
            return new(false, "actor_destroyed");

        if (States.TryGetValue(command.Player, out var saved))
        {
            if (saved.RemainingTicks == 0)
                return new(false, "research_acquired");
            if (saved.Center.HasValue)
                return new(false, "research_in_progress");
            States = States.SetItem(command.Player, saved with { Center = center.Id });
        }
        else
        {
            if (!economy.TrySpend(command.Player, rules.Cost))
                return new(false, "insufficient_credits");
            States = States.Add(command.Player,
                new WorkshopResearchState(command.Player, center.Id, rules.DurationTicks));
        }

        return new(true, null);
    }

    public void Advance(long tick, List<IGameEvent> events, PowerSystem? power = null)
    {
        if (States.IsEmpty)
            return;

        foreach (var state in States.Values.Where(state => state.Center.HasValue).OrderBy(state => state.Player.Value))
        {
            if (combat.Health[state.Center!.Value] == 0)
            {
                States = States.SetItem(state.Player, state with { Center = null });
                events.Add(new WorkshopResearchInterrupted(tick, state.Player));
                continue;
            }

            var progress = state.HalfProgress + (power?.Work(state.Player) ?? 2);
            var remaining = state.RemainingTicks - progress / 2;
            States = States.SetItem(state.Player,
                state with { RemainingTicks = remaining, Center = remaining == 0 ? null : state.Center,
                    HalfProgress = remaining == 0 ? 0 : progress % 2 });
        }
    }

    public ImmutableArray<WorkshopResearchState> Capture() => States.Values.OrderBy(state => state.Player.Value).ToImmutableArray();

    public void Restore(ImmutableArray<WorkshopResearchState> saved)
    {
        if (saved.IsDefault)
            throw new InvalidDataException("Saved workshop research is missing.");

        var states = ImmutableDictionary.CreateBuilder<PlayerId, WorkshopResearchState>();
        foreach (var state in saved)
        {
            if (state is null || !economy.Credits.ContainsKey(state.Player)
                || state.RemainingTicks < 0 || state.RemainingTicks > rules.DurationTicks || state.HalfProgress is < 0 or > 1
                || state.RemainingTicks == 0 && state.HalfProgress != 0
                || (state.Center is { } id && (state.RemainingTicks == 0
                    || world.Find(id) is not Building { Kind: BuildingKind.ResearchCenter } center
                    || center.Owner != state.Player || combat.Health[id] == 0))
                || !states.TryAdd(state.Player, state))
                throw new InvalidDataException("Invalid saved workshop research.");
        }

        States = states.ToImmutable();
    }
}
