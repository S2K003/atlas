namespace Atlas.Modules.Simulation;

/// <summary>
/// A lightweight projection of one durably-logged event (Stage 7's
/// <c>EventLogEntry</c>) — Stage 10's <c>GetRecentEvents</c> AI tool
/// needs "what just happened", not the full envelope/payload a replay
/// reconstruction needs.
/// </summary>
public sealed record RecentEventSummary(string EventType, DateTimeOffset OccurredAt, string Source, Guid CorrelationId);
