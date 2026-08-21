using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// Stage 11's Commerce entity (docs/DOMAIN_SPEC.md Commerce) — fills in
/// <c>Atlas.Modules.Scenarios.BuiltInScenarios.PaymentNetworkFailure</c>,
/// previously an honestly-unmodeled catalog entry. Depends on
/// <c>CommsHub</c>, not <c>PowerGrid</c> directly (<see cref="ICascadeReactive"/>)
/// — payment processing genuinely needs network connectivity more
/// directly than raw power, and this makes NOVA's dependency graph a
/// real three-hop chain (PowerPlant → PowerGrid → CommsHub →
/// PaymentGateway) instead of everything hanging one hop off PowerGrid.
/// Can also be failed directly (<see cref="IFailable"/>) — "the gateway
/// itself degrades" independent of any upstream cause. Nothing currently
/// depends on PaymentGateway, so its failures stay contained (Order/Bank
/// entities that would meaningfully react aren't modeled yet).
/// </summary>
public sealed class PaymentGateway : SimulatedEntity, ICascadeReactive, IFailable
{
    public const string EntityType = "PaymentGateway";

    private UpstreamDependencyTracker _dependencies = UpstreamDependencyTracker.Empty;

    public PaymentGateway(Guid id, string name, GeoLocation? location, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.5), now) // economically important, not life-safety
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

    /// <summary>No domain-specific event: docs/DOMAIN_SPEC.md's Commerce events (PaymentFailed etc.) are about one transaction failing, not the gateway itself going down — inventing a mismatched name for that would be the exact dishonest stretch <c>PowerGrid</c>'s doc comment warns against. Generic <see cref="EntityStateChangedEvent"/> only, same as TrafficSignal.</summary>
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
