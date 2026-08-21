using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Events;

/// <summary>docs/DOMAIN_SPEC.md Communications events. Emitted when a CommsHub transitions to Critical or Offline.</summary>
public sealed record NetworkFailureEvent(EventEnvelope Envelope, Guid CommsHubId) : IDomainEvent;
