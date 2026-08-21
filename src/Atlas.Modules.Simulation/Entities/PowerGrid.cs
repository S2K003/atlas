using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// The vertical slice's second entity (docs/ARCHITECTURE.md §17). No
/// independent per-tick behavior yet (doesn't implement
/// <see cref="ISimulationTickable"/>) — Stage 5's job for PowerGrid is
/// purely reacting to its power source, not simulating load/overload,
/// which needs demand modeling that doesn't exist yet.
/// </summary>
public sealed class PowerGrid : SimulatedEntity, ICascadeReactive
{
    public const string EntityType = "PowerGrid";

    private bool _hasPower = true;

    public PowerGrid(Guid id, string name, GeoLocation? location, double capacityMegaWatts, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.9), now)
    {
        if (capacityMegaWatts <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacityMegaWatts), capacityMegaWatts, "Capacity must be positive.");
        }

        CapacityMegaWatts = capacityMegaWatts;
    }

    public double CapacityMegaWatts { get; }

    /// <summary>
    /// Reacts to its power source failing or recovering by following the
    /// same state path a direct failure/recovery would (docs/ARCHITECTURE.md
    /// §5's transition rules still apply — improvement passes through
    /// Recovering). No PowerGrid-specific business event is emitted here:
    /// DOMAIN_SPEC's GridOverload means excess *demand*, not "lost its
    /// supply" — inventing a mismatched event name would be exactly the
    /// kind of dishonest stretch CLAUDE.md warns against. The generic
    /// <see cref="EntityStateChangedEvent"/> is the correct, honest signal
    /// for a cascaded change with no bespoke event of its own yet.
    /// </summary>
    public IReadOnlyList<IDomainEvent> ReactToUpstreamChange(Guid upstreamEntityId, EntityState upstreamNewState, IDeterministicRandom random, DateTimeOffset now)
    {
        if (upstreamNewState is EntityState.Critical or EntityState.Offline)
        {
            if (!_hasPower)
            {
                return []; // already reacted, nothing new to report
            }

            _hasPower = false;
            var previousState = Status;
            TransitionTo(EntityState.Critical, now);
            SetHealth(0.0, now);
            return [StateChangedEvent(random, previousState, EntityState.Critical, now)];
        }

        if (upstreamNewState == EntityState.Healthy && !_hasPower)
        {
            // Both transitions genuinely happen (EntityStateTransitions
            // requires passing through Recovering) — reported as two
            // events, even though both land in this one reaction, so
            // Recovering is an observable moment here too, not skipped.
            _hasPower = true;
            var previousState = Status;
            TransitionTo(EntityState.Recovering, now);
            var recoveringEvent = StateChangedEvent(random, previousState, EntityState.Recovering, now);

            TransitionTo(EntityState.Healthy, now);
            SetHealth(1.0, now);
            var healthyEvent = StateChangedEvent(random, EntityState.Recovering, EntityState.Healthy, now);

            return [recoveringEvent, healthyEvent];
        }

        return [];
    }

    private EntityStateChangedEvent StateChangedEvent(IDeterministicRandom random, EntityState previousState, EntityState newState, DateTimeOffset now)
    {
        var envelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "entity.state-changed", EntityType);
        return new EntityStateChangedEvent(envelope, Id, EntityType, Name, previousState, newState, Criticality, Health);
    }
}
