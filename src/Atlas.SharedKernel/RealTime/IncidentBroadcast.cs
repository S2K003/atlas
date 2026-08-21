namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// A view-model projection of an incident for IncidentHub (ADR-004).
/// <see cref="Severity"/>/<see cref="Status"/> are strings, not
/// Modules.Incidents' enums — SharedKernel can't reference that module
/// (wrong dependency direction); the mapping from a real <c>Incident</c>
/// happens in Atlas.Api, which does (see its IncidentBroadcastFactory).
/// </summary>
public sealed record IncidentBroadcast(
    Guid IncidentId,
    string Title,
    string Severity,
    string Status,
    IReadOnlyList<Guid> AffectedEntities,
    DateTimeOffset DetectedAt,
    DateTimeOffset? ResolvedAt);
