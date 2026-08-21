using System.Diagnostics.Metrics;

namespace Atlas.Modules.Incidents;

/// <summary>Incident detection's OpenTelemetry meter — docs/ARCHITECTURE.md §12. Registered by name in Atlas.ServiceDefaults; see SimulationTelemetry's doc comment for why that's a string-literal match, not a project reference.</summary>
public static class IncidentsTelemetry
{
    public const string Name = "Atlas.Incidents";

    private static readonly Meter Meter = new(Name);

    public static readonly Counter<long> IncidentsDetected = Meter.CreateCounter<long>(
        "atlas.incidents.detected", description: "Incidents raised by IncidentDetector, by severity.");

    public static readonly Counter<long> IncidentsResolved = Meter.CreateCounter<long>(
        "atlas.incidents.resolved", description: "Incidents auto-resolved on recovery.");

    /// <summary>Stage 9 (Resilience Lab) — <see cref="CommandCenterNotificationPublisher"/> bumps this, not a counter in Atlas.Api's own ResilienceLab telemetry: publishing is this module's own behavior, consuming/processing is Atlas.Api's (see CommandCenterNotificationPublisher's doc comment for the module-boundary reasoning).</summary>
    public static readonly Counter<long> CommandCenterNotificationsPublished = Meter.CreateCounter<long>(
        "atlas.incidents.command_center_notifications_published", description: "CommandCenterNotification messages published for High/Critical incidents.");
}
