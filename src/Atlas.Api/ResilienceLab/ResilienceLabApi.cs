using Atlas.Modules.Incidents;
using Atlas.Modules.Incidents.ResilienceLab;
using MassTransit;

namespace Atlas.Api.ResilienceLab;

/// <summary>
/// Stage 9's control surface — configure failure injection, read live
/// counters, and manually publish a test notification without needing a
/// real incident cascade every time (Stage 5's "Power Grid Failure" is
/// still the honest end-to-end path; this is a shortcut for exercising
/// the resilience patterns specifically). Gets a dashboard page from day
/// one (<c>Atlas.Web</c>'s <c>/resilience</c>), same reasoning as Stage
/// 7/8's replay/what-if pages.
/// </summary>
public static class ResilienceLabApi
{
    public static void MapResilienceLabEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/resilience");

        group.MapGet("/status", (
            IResilienceFaultInjector faultInjector,
            ResilienceLabStatusTracker status,
            ICommandCenterNotificationCounter publishedCounter) => Results.Ok(new ResilienceStatusResponse(
                faultInjector.Mode.ToString(),
                faultInjector.FailureRate,
                faultInjector.Latency,
                publishedCounter.PublishedCount,
                status.NotificationsSucceeded,
                status.DuplicatesSkipped,
                status.FallbacksTriggered,
                status.CircuitState,
                status.CircuitOpenedCount,
                status.CircuitClosedCount)));

        group.MapPost("/fault", (ResilienceFaultRequest request, IResilienceFaultInjector faultInjector) =>
        {
            if (!Enum.TryParse<ResilienceFaultMode>(request.Mode, ignoreCase: true, out var mode))
            {
                return Results.BadRequest($"Unknown fault mode '{request.Mode}'. Valid values: {string.Join(", ", Enum.GetNames<ResilienceFaultMode>())}.");
            }

            try
            {
                faultInjector.Configure(mode, request.FailureRate, request.Latency);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                return Results.BadRequest(ex.Message);
            }

            return Results.NoContent();
        });

        group.MapPost("/trigger", async (TriggerNotificationRequest? request, IPublishEndpoint publishEndpoint, CommandCenterNotificationCounter publishedCounter, CancellationToken cancellationToken) =>
        {
            var incidentId = request?.IncidentId ?? Guid.NewGuid();
            var title = request?.Title ?? "Manually triggered test incident";
            var severity = request?.Severity ?? "High";

            await publishEndpoint.Publish(
                new CommandCenterNotification(incidentId, title, severity, [], DateTimeOffset.UtcNow),
                cancellationToken).ConfigureAwait(false);

            // Bypasses CommandCenterNotificationPublisher entirely (this
            // endpoint publishes directly, not via a real detected
            // incident) — bump the same counters it would have, so the
            // status endpoint stays accurate regardless of which path a
            // notification came from.
            IncidentsTelemetry.CommandCenterNotificationsPublished.Add(1);
            publishedCounter.Increment();

            return Results.Ok(new { IncidentId = incidentId });
        });
    }
}

public sealed record ResilienceFaultRequest(string Mode, double FailureRate, TimeSpan Latency);

/// <summary>Omit <see cref="IncidentId"/> to trigger a fresh one; repeat the same value across two calls to see the idempotent-consumer pattern skip the second.</summary>
public sealed record TriggerNotificationRequest(Guid? IncidentId, string? Title, string? Severity);

public sealed record ResilienceStatusResponse(
    string FaultMode,
    double FailureRate,
    TimeSpan Latency,
    long NotificationsPublished,
    long NotificationsSucceeded,
    long DuplicatesSkipped,
    long FallbacksTriggered,
    string CircuitState,
    long CircuitOpenedCount,
    long CircuitClosedCount);
