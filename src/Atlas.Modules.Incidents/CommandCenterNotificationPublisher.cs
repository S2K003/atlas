using Atlas.SharedKernel;
using MassTransit;
using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.Incidents;

/// <summary>
/// Escalates High/Critical incidents to NOVA's Command Center via a
/// durable broker publish — Low/Medium/Informational severities don't
/// page anyone in a real system either. A separate handler from
/// <see cref="IncidentDetector"/> itself (same "one handler per
/// reaction" split <c>Atlas.Api</c>'s <c>WorldHubBroadcastHandler</c>/
/// <c>IncidentHubBroadcastHandler</c> already use for their own
/// reactions to the same event) — detecting an incident and escalating
/// it are two different responsibilities that happen to react to the
/// same event.
///
/// Opens its own DI scope per event rather than taking <c>IPublishEndpoint</c>
/// directly in the constructor — MassTransit registers it *scoped*, and
/// <see cref="InProcessDomainEventPublisher"/> resolves every handler
/// from the *root* provider (its own doc comment), so a singleton
/// handler capturing a scoped dependency would fail DI's captive-
/// dependency validation. Same fix, same reason, as
/// <c>Atlas.Modules.Simulation.Infrastructure.EventLogHandler{TEvent}</c>'s
/// scoped <c>SimulationDbContext</c> in Stage 7.
/// </summary>
public sealed class CommandCenterNotificationPublisher(IServiceScopeFactory scopeFactory, CommandCenterNotificationCounter counter) : IDomainEventHandler<IncidentDetectedEvent>
{
    public async Task HandleAsync(IncidentDetectedEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        if (domainEvent.Severity is not (IncidentSeverity.High or IncidentSeverity.Critical))
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var publishEndpoint = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

        await publishEndpoint.Publish(
            new CommandCenterNotification(domainEvent.IncidentId, domainEvent.Title, domainEvent.Severity.ToString(), domainEvent.AffectedEntities, domainEvent.Envelope.Timestamp),
            cancellationToken).ConfigureAwait(false);

        IncidentsTelemetry.CommandCenterNotificationsPublished.Add(1);
        counter.Increment();
    }
}
