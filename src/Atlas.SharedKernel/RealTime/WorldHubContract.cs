namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// The route and method names the WorldHub side (Atlas.Api, ADR-004) and
/// every client side (Atlas.Web now, potentially others later) must agree
/// on. Centralized here — the one place both sides can reference without
/// depending on each other — so a renamed method can't silently drift out
/// of sync between hub and client.
/// </summary>
public static class WorldHubContract
{
    public const string HubRoute = "/hubs/world";

    /// <summary>Pushed once per domain event, for a live event-stream view.</summary>
    public const string EventOccurredMethod = "EventOccurred";

    /// <summary>Pushed whenever the world's entity state changes, carrying the full current entity list — the city view and entity inspector's data source.</summary>
    public const string WorldSnapshotMethod = "WorldSnapshot";

    /// <summary>The hub method a client invokes (not a push) to fetch the current entity list on connect — Stage 6's fix for the "dashboard looks empty until something new happens" gap noted in Stage 5.</summary>
    public const string GetSnapshotMethod = "GetSnapshot";

    /// <summary>The same fix as <see cref="GetSnapshotMethod"/>, for the live event stream — Stage 14, confirmed live on Render (a reconnecting client saw "no events yet" indefinitely).</summary>
    public const string GetRecentEventsMethod = "GetRecentEvents";
}
