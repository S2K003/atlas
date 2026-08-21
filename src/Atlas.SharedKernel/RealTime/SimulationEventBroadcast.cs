namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// A view-model projection of a domain event for
/// <see cref="WorldHubContract.EventOccurredMethod"/> — the live event
/// stream. <see cref="Message"/> is a human-readable summary built by
/// whoever maps the concrete event (e.g. Atlas.Api's WorldHubBroadcastHandler),
/// not the event's raw payload — clients render a feed, not raw JSON.
/// </summary>
public sealed record SimulationEventBroadcast(string EventType, Guid EntityId, DateTimeOffset Timestamp, string Message);
