using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Events;

/// <summary>docs/DOMAIN_SPEC.md Energy events. Emitted when a PowerPlant transitions to Critical or Offline.</summary>
public sealed record PowerFailureEvent(EventEnvelope Envelope, Guid PowerPlantId) : IDomainEvent;
