namespace Atlas.Modules.AI;

/// <summary>
/// The typed tool result shapes docs/ARCHITECTURE.md §10 asks for —
/// each one deliberately small and summarized at the source (its own
/// "bounded result size" rule), not the full internal domain objects
/// those tools' underlying services would otherwise return.
/// </summary>
public sealed record DependencyGraphSummary(
    string EntityName,
    IReadOnlyList<string> DependsOn,
    IReadOnlyList<string> Dependents,
    bool IsSinglePointOfFailure);

public sealed record IncidentSummary(
    Guid Id,
    string Title,
    string Severity,
    string Status,
    DateTimeOffset DetectedAt,
    DateTimeOffset? ResolvedAt);

public sealed record MetricsSnapshot(
    int OpenIncidentCount,
    int TotalIncidentsDetected,
    long CommandCenterNotificationsPublished);

/// <summary>One branch's final outcome from a what-if run — reuses <see cref="Atlas.SharedKernel.RealTime.EntitySnapshotDto"/> (the same shape the live dashboard renders) rather than the full per-tick <c>ReplayFrame</c> history Stage 8's UI needs; an AI tool result needs "where did it end up", not a scrubbable timeline.</summary>
public sealed record WhatIfBranchSummary(
    string Label,
    int TicksSimulated,
    IReadOnlyList<Atlas.SharedKernel.RealTime.EntitySnapshotDto> FinalState);

public sealed record ProposedInterventionResult(Guid InterventionId, string Status);

/// <summary>
/// The <c>GetIncidentTimeline</c> AI tool's result. Stage 7's durable
/// event log doesn't tag entries with an IncidentId (see <c>EventLogEntry</c>'s doc
/// comment — it's keyed by RunId, not incident), and <see cref="Incident"/>
/// itself doesn't record a CorrelationId, so there's no exact "every event
/// that caused this incident" query to run. What this actually returns:
/// the incident's own summary alongside the active run's most recent
/// logged events — the same surrounding context a human would get
/// scrolling the dashboard's event stream around the time an incident
/// fired. Good enough for an AI reviewer to reason about; a precise
/// causal join is a real future addition once something needs it.
/// </summary>
public sealed record IncidentTimelineResult(
    Guid IncidentId,
    string Title,
    string Severity,
    string Status,
    DateTimeOffset DetectedAt,
    DateTimeOffset? ResolvedAt,
    IReadOnlyList<Atlas.Modules.Simulation.RecentEventSummary> RecentEvents);
