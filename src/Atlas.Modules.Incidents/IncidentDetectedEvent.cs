using Atlas.SharedKernel;

namespace Atlas.Modules.Incidents;

/// <summary>Published when <see cref="IncidentDetector"/> raises a new incident — what <c>Atlas.Api</c>'s IncidentHub broadcast handler reacts to (ADR-004: IncidentHub, separate from WorldHub, for incident lifecycle events).</summary>
public sealed record IncidentDetectedEvent(EventEnvelope Envelope, Guid IncidentId, string Title, IncidentSeverity Severity, IReadOnlyList<Guid> AffectedEntities) : IDomainEvent;
