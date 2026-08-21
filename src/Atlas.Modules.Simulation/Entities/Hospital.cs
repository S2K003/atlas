using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// The original vertical slice's third entity (docs/ARCHITECTURE.md §17),
/// since Stage 11 depending on two things instead of one: PowerGrid
/// (always) and, in scenarios that wire it up, CommsHub — a hospital
/// that's lost network connectivity can't coordinate ambulance dispatch
/// or transfers even with the lights on, a real and distinct failure
/// mode from a power outage. <see cref="UpstreamDependencyTracker"/> is
/// what makes that correct: Hospital goes Critical the moment *either*
/// dependency fails, and only recovers once *both* are back — a single
/// bool (this class's original Stage 5 shape) could not express that.
/// Real hospital behavior beyond this — patients, beds, emergency wait
/// time (docs/DOMAIN_SPEC.md Healthcare) — is still out of scope until a
/// stage actually needs it (e.g. Hospital Surge, still an
/// honestly-unmodeled catalog entry in
/// Atlas.Modules.Scenarios.BuiltInScenarios). Backup power / generators
/// are a resilience pattern, deliberately not modeled here — that's
/// Stage 9's territory (Resilience Lab), not invented ad hoc now.
/// </summary>
public sealed class Hospital : SimulatedEntity, ICascadeReactive
{
    public const string EntityType = "Hospital";

    private UpstreamDependencyTracker _dependencies = UpstreamDependencyTracker.Empty;

    public Hospital(Guid id, string name, GeoLocation? location, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.98), now) // docs/DOMAIN_SPEC.md reference point
    {
    }

    public IReadOnlyList<IDomainEvent> ReactToUpstreamChange(Guid upstreamEntityId, EntityState upstreamNewState, IDeterministicRandom random, DateTimeOffset now)
    {
        _dependencies = _dependencies.Record(upstreamEntityId, upstreamNewState, out var satisfactionChanged);
        if (!satisfactionChanged)
        {
            return [];
        }

        if (!_dependencies.IsSatisfied)
        {
            var previousState = Status;
            TransitionTo(EntityState.Critical, now);
            SetHealth(0.0, now);
            return [StateChangedEvent(random, previousState, EntityState.Critical, now)];
        }

        var recoveringFrom = Status;
        TransitionTo(EntityState.Recovering, now);
        var recoveringEvent = StateChangedEvent(random, recoveringFrom, EntityState.Recovering, now);

        TransitionTo(EntityState.Healthy, now);
        SetHealth(1.0, now);
        var healthyEvent = StateChangedEvent(random, EntityState.Recovering, EntityState.Healthy, now);

        return [recoveringEvent, healthyEvent];
    }

    private EntityStateChangedEvent StateChangedEvent(IDeterministicRandom random, EntityState previousState, EntityState newState, DateTimeOffset now)
    {
        var envelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "entity.state-changed", EntityType);
        return new EntityStateChangedEvent(envelope, Id, EntityType, Name, previousState, newState, Criticality, Health);
    }
}
