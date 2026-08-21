using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// Adds the one piece of construction logic every concrete entity type in
/// this module (<see cref="PowerPlant"/>, <see cref="PowerGrid"/>,
/// <see cref="Hospital"/>, <see cref="TrafficSignal"/>, <see cref="CommsHub"/>,
/// <see cref="PaymentGateway"/>) duplicated identically — building the
/// generic <see cref="EntityStateChangedEvent"/> every state transition
/// emits (docs/ARCHITECTURE.md §5). Extracted here (Stage 13's code
/// quality pass), not onto <see cref="Atlas.SharedKernel.SimulatedEntity"/>
/// itself, deliberately: <see cref="SimulationEventEnvelopeFactory"/>
/// lives in this module, and <c>Atlas.SharedKernel</c> must never depend
/// the other way — every other module depends on what SharedKernel
/// publishes, never the reverse (docs/ARCHITECTURE.md §4). This class is
/// the correct home for logic that's common across this module's
/// entities specifically, not common across every entity in the system.
/// </summary>
public abstract class SimulatedCityEntity(Guid id, string type, string name, GeoLocation? location, CriticalityScore criticality, DateTimeOffset now)
    : SimulatedEntity(id, type, name, location, criticality, now)
{
    /// <summary>Every state-changing method also emits this — the signal ADR-002-style downstream consumers (cascading dependents, Modules.Incidents) react to, without needing a concrete entity type's own bespoke event types.</summary>
    protected EntityStateChangedEvent StateChangedEvent(IDeterministicRandom random, EntityState previousState, EntityState newState, DateTimeOffset now)
    {
        var envelope = SimulationEventEnvelopeFactory.CreateRoot(random, now, "entity.state-changed", Type);
        return new EntityStateChangedEvent(envelope, Id, Type, Name, previousState, newState, Criticality, Health);
    }
}
