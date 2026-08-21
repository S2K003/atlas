using Atlas.Modules.Incidents;
using Microsoft.Extensions.Logging;

namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>
/// Stands in for a real HTTP/AMQP call to NOVA's Command Center — an
/// external system this fictional, self-contained city doesn't actually
/// have a second service for (CLAUDE.md: ATLAS never touches real
/// infrastructure). <see cref="IResilienceFaultInjector"/> is what makes
/// this call's behavior controllable for the demo — everything wrapping
/// it (<see cref="CommandCenterResiliencePipeline"/>, MassTransit's
/// receive-endpoint middleware) reacts to *this* the same way it would
/// react to a real flaky dependency.
/// </summary>
public sealed class CommandCenterClient(IResilienceFaultInjector faultInjector, ILogger<CommandCenterClient> logger)
{
    public async Task NotifyAsync(CommandCenterNotification notification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notification);

        var latency = faultInjector.Latency;
        if (latency > TimeSpan.Zero)
        {
            await Task.Delay(latency, cancellationToken).ConfigureAwait(false);
        }

        if (faultInjector.Mode == ResilienceFaultMode.Timeout)
        {
            // Never returns on its own — the wrapping Polly timeout
            // strategy (CommandCenterResiliencePipeline) is what actually
            // cuts this off; that's the point being demonstrated.
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
        }

        if (faultInjector.ShouldFailThisCall())
        {
            throw new CommandCenterUnavailableException($"NOVA Command Center rejected the notification for incident {notification.IncidentId}.");
        }

        logger.LogInformation("NOVA Command Center notified of {Title} (severity {Severity}, incident {IncidentId}).", notification.Title, notification.Severity, notification.IncidentId);
    }
}
