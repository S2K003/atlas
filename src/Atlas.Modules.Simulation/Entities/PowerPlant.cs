using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// The vertical slice's first entity (docs/ARCHITECTURE.md §17:
/// PowerPlant -> PowerGrid -> Hospital). Stage 2 proved the full loop in
/// isolation (tick -> state -> event, deterministically); Stage 5 wires it
/// into the dependency graph (docs/ARCHITECTURE.md §9's tick algorithm
/// step 3) alongside PowerGrid and Hospital.
/// </summary>
public sealed class PowerPlant : SimulatedEntity, ISimulationTickable, IFailable
{
    public const string EntityType = "PowerPlant";

    public PowerPlant(Guid id, string name, GeoLocation? location, double capacityMegaWatts, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.95), now) // docs/DOMAIN_SPEC.md reference point
    {
        if (capacityMegaWatts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacityMegaWatts), capacityMegaWatts, "Capacity must be positive.");
        }

        CapacityMegaWatts = capacityMegaWatts;
        CurrentGenerationMegaWatts = capacityMegaWatts;
    }

    public double CapacityMegaWatts { get; }

    public double CurrentGenerationMegaWatts { get; private set; }

    /// <summary>
    /// Stage 2 behavior is intentionally minimal: a plant that isn't
    /// Offline generates at capacity and emits <see cref="PowerGeneratedEvent"/>.
    /// Realistic variability (demand-driven output, degradation short of
    /// total failure, etc.) is a scenario/domain-rules concern for later
    /// stages, not invented ad hoc here just to make Stage 2 look busier.
    /// </summary>
    public IReadOnlyList<IDomainEvent> Tick(TimeSpan elapsed, IDeterministicRandom random, DateTimeOffset simulatedNow)
    {
        if (Status is EntityState.Offline or EntityState.Critical)
        {
            CurrentGenerationMegaWatts = 0;
            return [];
        }

        CurrentGenerationMegaWatts = CapacityMegaWatts;

        var envelope = SimulationEventEnvelopeFactory.CreateRoot(random, simulatedNow, "energy.power-plant.generated", EntityType);
        return [new PowerGeneratedEvent(envelope, Id, CurrentGenerationMegaWatts)];
    }

    /// <summary>
    /// A sudden failure — jumps straight to Critical rather than easing
    /// through Degraded/Warning, which <see cref="EntityStateTransitions"/>
    /// allows for exactly this reason. A no-op, not a crash, if already
    /// Critical/Offline: <see cref="EntityStateTransitions.IsValid"/>
    /// rejects a same-or-worsening-severity "transition" that isn't
    /// actually worsening, and since Stage 11 an <see cref="IFailable"/>
    /// entity can be reached by more than one independent trigger (a
    /// scenario's own schedule, a what-if intervention, a real cascade,
    /// or more than one of those at once) — guarding here is what keeps
    /// "already down" idempotent instead of throwing.
    /// </summary>
    public IReadOnlyList<IDomainEvent> Fail(IDeterministicRandom random, DateTimeOffset now)
    {
        if (Status is EntityState.Critical or EntityState.Offline)
        {
            return [];
        }

        var previousState = Status;
        TransitionTo(EntityState.Critical, now);
        SetHealth(0.0, now);
        CurrentGenerationMegaWatts = 0;

        var failureEnvelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "energy.power-plant.failure", EntityType);
        return
        [
            new PowerFailureEvent(failureEnvelope, Id),
            StateChangedEvent(random, previousState, EntityState.Critical, now),
        ];
    }

    /// <summary>No-op if already Healthy (nothing to recover from) or already Recovering — same idempotency reasoning as <see cref="Fail"/>.</summary>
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

    /// <summary>No-op unless currently Recovering — <see cref="EntityStateTransitions"/> only allows reaching Healthy from Recovering, so completing recovery from anywhere else isn't a valid transition to begin with.</summary>
    public IReadOnlyList<IDomainEvent> CompleteRecovery(IDeterministicRandom random, DateTimeOffset now)
    {
        if (Status != EntityState.Recovering)
        {
            return [];
        }

        var previousState = Status;
        TransitionTo(EntityState.Healthy, now);
        SetHealth(1.0, now);
        CurrentGenerationMegaWatts = CapacityMegaWatts;

        var restoredEnvelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "energy.power-plant.restored", EntityType);
        return
        [
            new PowerRestoredEvent(restoredEnvelope, Id),
            StateChangedEvent(random, previousState, EntityState.Healthy, now),
        ];
    }

    /// <summary>Every state-changing method also emits the generic <see cref="EntityStateChangedEvent"/> — the signal ADR-002-style downstream consumers (cascading dependents, Modules.Incidents) react to, without needing PowerPlant-specific event types.</summary>
    private EntityStateChangedEvent StateChangedEvent(IDeterministicRandom random, EntityState previousState, EntityState newState, DateTimeOffset now)
    {
        var envelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "entity.state-changed", EntityType);
        return new EntityStateChangedEvent(envelope, Id, EntityType, Name, previousState, newState, Criticality, Health);
    }
}
