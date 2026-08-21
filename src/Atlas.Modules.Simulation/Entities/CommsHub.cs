using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// Stage 11's Communications entity (docs/DOMAIN_SPEC.md Communications)
/// — fills in <c>Atlas.Modules.Scenarios.BuiltInScenarios.NetworkOutage</c>,
/// previously an honestly-unmodeled catalog entry. Depends on PowerGrid
/// (<see cref="ICascadeReactive"/>) and can also be failed directly
/// (<see cref="IFailable"/>) — a network outage that isn't caused by a
/// power failure is exactly the point of this entity existing separately
/// from PowerGrid: it's a distinct root cause with its own downstream
/// blast radius (<c>Hospital</c> and <c>PaymentGateway</c> both depend on
/// this, alongside their PowerGrid dependency), not just a relabeled
/// power outage.
/// </summary>
public sealed class CommsHub : SimulatedEntity, ICascadeReactive, IFailable
{
    public const string EntityType = "CommsHub";

    private UpstreamDependencyTracker _dependencies = UpstreamDependencyTracker.Empty;

    public CommsHub(Guid id, string name, GeoLocation? location, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.85), now) // hospitals/payments both depend on it — high, short of Hospital's own life-safety 0.98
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

    /// <summary>A direct outage of the hub itself (docs/DOMAIN_SPEC.md's <c>NetworkFailure</c> — a clean, honest match, unlike TrafficSignal/PaymentGateway's failures). No-op if already Critical/Offline (<see cref="PowerPlant.Fail"/>'s doc comment has the full reasoning).</summary>
    public IReadOnlyList<IDomainEvent> Fail(IDeterministicRandom random, DateTimeOffset now)
    {
        if (Status is EntityState.Critical or EntityState.Offline)
        {
            return [];
        }

        var previousState = Status;
        TransitionTo(EntityState.Critical, now);
        SetHealth(0.0, now);

        var failureEnvelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "communications.comms-hub.failure", EntityType);
        return
        [
            new NetworkFailureEvent(failureEnvelope, Id),
            StateChangedEvent(random, previousState, EntityState.Critical, now),
        ];
    }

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

    private EntityStateChangedEvent StateChangedEvent(IDeterministicRandom random, EntityState previousState, EntityState newState, DateTimeOffset now)
    {
        var envelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "entity.state-changed", EntityType);
        return new EntityStateChangedEvent(envelope, Id, EntityType, Name, previousState, newState, Criticality, Health);
    }
}
