using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// The vertical slice's third entity (docs/ARCHITECTURE.md §17). Stage 5
/// scope only: reacts to losing/regaining its power dependency. Real
/// hospital behavior — patients, beds, emergency wait time
/// (docs/DOMAIN_SPEC.md Healthcare) — is out of scope until a stage
/// actually needs it (e.g. the Hospital Surge scenario, currently an
/// honestly-unmodeled catalog entry in
/// Atlas.Modules.Scenarios.BuiltInScenarios). Backup power / generators
/// are a resilience pattern, deliberately not modeled here — that's
/// Stage 9's territory (Resilience Lab), not invented ad hoc now.
/// </summary>
public sealed class Hospital : SimulatedEntity, ICascadeReactive
{
    public const string EntityType = "Hospital";

    private bool _hasPower = true;

    public Hospital(Guid id, string name, GeoLocation? location, DateTimeOffset now)
        : base(id, EntityType, name, location, new CriticalityScore(0.98), now) // docs/DOMAIN_SPEC.md reference point
    {
    }

    public IReadOnlyList<IDomainEvent> ReactToUpstreamChange(Guid upstreamEntityId, EntityState upstreamNewState, IDeterministicRandom random, DateTimeOffset now)
    {
        if (upstreamNewState is EntityState.Critical or EntityState.Offline)
        {
            if (!_hasPower)
            {
                return [];
            }

            _hasPower = false;
            var previousState = Status;
            TransitionTo(EntityState.Critical, now);
            SetHealth(0.0, now);
            return [StateChangedEvent(random, previousState, EntityState.Critical, now)];
        }

        if (upstreamNewState == EntityState.Healthy && !_hasPower)
        {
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
