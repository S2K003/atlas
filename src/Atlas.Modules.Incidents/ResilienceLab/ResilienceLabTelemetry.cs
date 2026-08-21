using System.Diagnostics.Metrics;

namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>OpenTelemetry metrics for Stage 9 (docs/ARCHITECTURE.md §12) — same pattern as <c>SimulationTelemetry</c>/<c>IncidentsTelemetry</c>, registered into <c>Atlas.ServiceDefaults</c> by name.</summary>
public static class ResilienceLabTelemetry
{
    public const string Name = "Atlas.ResilienceLab";

    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> NotificationsPublished = Meter.CreateCounter<long>(
        "atlas.resilience_lab.notifications_published", description: "CommandCenterNotification messages published.");

    public static readonly Counter<long> NotificationsSucceeded = Meter.CreateCounter<long>(
        "atlas.resilience_lab.notifications_succeeded", description: "Notifications the simulated Command Center accepted, including via a healthy retry.");

    public static readonly Counter<long> DuplicatesSkipped = Meter.CreateCounter<long>(
        "atlas.resilience_lab.duplicates_skipped", description: "Notifications skipped because their IncidentId was already processed — the idempotent-consumer pattern.");

    public static readonly Counter<long> FallbacksTriggered = Meter.CreateCounter<long>(
        "atlas.resilience_lab.fallbacks_triggered", description: "Notifications handled via the degraded fallback path because the circuit was open.");

    public static readonly Counter<long> CircuitOpened = Meter.CreateCounter<long>(
        "atlas.resilience_lab.circuit_opened", description: "Times the Command Center circuit breaker tripped open.");

    public static readonly Counter<long> CircuitClosed = Meter.CreateCounter<long>(
        "atlas.resilience_lab.circuit_closed", description: "Times the Command Center circuit breaker recovered to closed.");
}
