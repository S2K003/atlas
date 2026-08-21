using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Events;

/// <summary>docs/DOMAIN_SPEC.md Energy events. Emitted when a PowerPlant completes recovery back to Healthy.</summary>
public sealed record PowerRestoredEvent(EventEnvelope Envelope, Guid PowerPlantId) : IDomainEvent;
