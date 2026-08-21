using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// Stage 11's first new-domain entity (docs/DOMAIN_SPEC.md Transport) —
/// fills in <c>Atlas.Modules.Scenarios.BuiltInScenarios.MajorTrafficAccident</c>,
/// previously an honestly-unmodeled catalog entry waiting for exactly
/// this. Depends on PowerGrid like everything else in NOVA's grid
/// (<see cref="ICascadeReactive"/>) and can also be failed directly by a
/// scenario (<see cref="IFailable"/>) — "an accident disables a signal"
/// is a real, distinct failure mode from "the whole grid lost power",
/// and nothing currently depends on a TrafficSignal, so its failures stay
/// contained rather than cascading further (a deliberate scope choice —
/// Road/vehicle entities that a signal's failure would meaningfully
/// affect aren't modeled yet).
/// </summary>
public sealed class TrafficSignal : SimulatedEntity, ICascadeReactive, IFailable
{
    public const string EntityType = "TrafficSignal";

    private UpstreamDependencyTracker _dependencies = UpstreamDependencyTracker.Empty;

    public TrafficSignal(Guid id, string name, GeoLocation? location, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.55), now) // matters for city flow, not life-safety-critical like Hospital
    {
    }

    public IReadOnlyList<IDomainEvent> ReactToUpstreamChange(Guid upstreamEntityId, EntityState upstreamNewState, IDeterministicRandom random, DateTimeOffset now)
    {
        _dependencies = _dependencies.Record(upstreamEntityId, upstreamNewState, out var satisfactionChanged);
        if (!satisfactionChanged)
        {
            return [];
        }

        return _dependencies.IsSatisfied ? Recover(random, now) : GoCritical(random, now);
    }

    /// <summary>An accident/malfunction disabling this specific signal — no domain-specific event exists for "a signal itself is down" in docs/DOMAIN_SPEC.md's Transport events (they're about vehicles/roads, not the signal), so only the generic <see cref="EntityStateChangedEvent"/> fires, same honest-scoping precedent as <c>PowerGrid</c>/<c>Hospital</c>.</summary>
    public IReadOnlyList<IDomainEvent> Fail(IDeterministicRandom random, DateTimeOffset now) =>
        Status is EntityState.Critical or EntityState.Offline ? [] : GoCritical(random, now);

    public IReadOnlyList<IDomainEvent> BeginRecovery(IDeterministicRandom random, DateTimeOffset now)
    {
        if (Status is EntityState.Healthy or EntityState.Recovering)
        {
            return [];
        }

        var previousState = Status;
        TransitionTo(EntityState.Recovering, now);
        return [StateChangedEvent(random, previousState, EntityState.Recovering, now)];
    }

    public IReadOnlyList<IDomainEvent> CompleteRecovery(IDeterministicRandom random, DateTimeOffset now)
    {
        if (Status != EntityState.Recovering)
        {
            return [];
        }

        var previousState = Status;
        TransitionTo(EntityState.Healthy, now);
        SetHealth(1.0, now);
        return [StateChangedEvent(random, previousState, EntityState.Healthy, now)];
    }

    private IReadOnlyList<IDomainEvent> GoCritical(IDeterministicRandom random, DateTimeOffset now)
    {
        var previousState = Status;
        TransitionTo(EntityState.Critical, now);
        SetHealth(0.0, now);
        return [StateChangedEvent(random, previousState, EntityState.Critical, now)];
    }

    private IReadOnlyList<IDomainEvent> Recover(IDeterministicRandom random, DateTimeOffset now)
    {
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
