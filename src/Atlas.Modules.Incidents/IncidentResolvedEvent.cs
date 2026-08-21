using Atlas.SharedKernel;

namespace Atlas.Modules.Incidents;

/// <summary>Published when an incident auto-resolves on recovery — see IncidentDetectedEvent's doc comment.</summary>
public sealed record IncidentResolvedEvent(EventEnvelope Envelope, Guid IncidentId) : IDomainEvent;
