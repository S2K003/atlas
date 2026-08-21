using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Implemented by entities a scenario's <see cref="Atlas.Modules.Scenarios.ScheduledEvent"/>
/// can act on directly (docs/ARCHITECTURE.md §9's tick algorithm step 1)
/// — the three verbs <see cref="Atlas.Modules.Scenarios.ScheduledEventAction"/>
/// names. Extracted from <c>PowerPlant</c>'s own three matching methods
/// once a second entity type (<c>CommsHub</c>) needed the same
/// capability — exactly the "extract a shared capability interface
/// instead of pattern-matching" <see cref="SimulationWorld.ApplyScheduledEvent"/>
/// used to anticipate in a comment before this existed. Not every entity
/// type implements this: <c>PowerGrid</c>/<c>Hospital</c>/<c>TrafficSignal</c>
/// only ever react to cascades (<see cref="ICascadeReactive"/>), never to
/// a schedule directly — that's a deliberate scoping, not an oversight.
/// </summary>
public interface IFailable
{
    public IReadOnlyList<IDomainEvent> Fail(IDeterministicRandom random, DateTimeOffset now);

    public IReadOnlyList<IDomainEvent> BeginRecovery(IDeterministicRandom random, DateTimeOffset now);

    public IReadOnlyList<IDomainEvent> CompleteRecovery(IDeterministicRandom random, DateTimeOffset now);
}
