using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Implemented by entities that react to a direct dependency's state
/// change (docs/ARCHITECTURE.md §9's tick algorithm step 3: "propagate
/// state changes along the dependency graph up to a bounded number of
/// hops per tick"). <see cref="SimulationWorld"/> calls this at most once
/// per tick per entity, only for entities whose direct dependency changed
/// state as of the *previous* tick — including the first hop, so a
/// four-entity chain takes exactly four ticks to settle after its root
/// cause, uniformly. That's what "one hop per tick" means here, and it's
/// what makes a chain propagate all the way through rather than silently
/// stopping after one hop (a reaction wouldn't be visible to *its own*
/// dependents until the tick after it happens, same as any other change).
/// </summary>
public interface ICascadeReactive
{
    public IReadOnlyList<IDomainEvent> ReactToUpstreamChange(Guid upstreamEntityId, EntityState upstreamNewState, IDeterministicRandom random, DateTimeOffset now);
}
