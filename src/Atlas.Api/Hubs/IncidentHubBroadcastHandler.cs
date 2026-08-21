using Atlas.Modules.Incidents;
using Atlas.SharedKernel;
using Atlas.SharedKernel.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace Atlas.Api.Hubs;

/// <summary>
/// Translates incident lifecycle events into IncidentHub pushes — the
/// IncidentDetectedEvent/IncidentResolvedEvent counterpart to
/// WorldHubBroadcastHandler. Lives in Atlas.Api for the same reason
/// WorldHubBroadcastHandler does: it depends on <see cref="IncidentHub"/>,
/// a type only Atlas.Api (the SignalR host) owns.
/// </summary>
public sealed class IncidentHubBroadcastHandler(IHubContext<IncidentHub> hubContext, IIncidentStore store) :
    IDomainEventHandler<IncidentDetectedEvent>,
    IDomainEventHandler<IncidentResolvedEvent>
{
    public Task HandleAsync(IncidentDetectedEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return BroadcastAsync(domainEvent.IncidentId, IncidentHubContract.IncidentDetectedMethod, cancellationToken);
    }

    public Task HandleAsync(IncidentResolvedEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return BroadcastAsync(domainEvent.IncidentId, IncidentHubContract.IncidentResolvedMethod, cancellationToken);
    }

    private async Task BroadcastAsync(Guid incidentId, string method, CancellationToken cancellationToken)
    {
        var incident = store.FindById(incidentId);
        if (incident is null)
        {
            // Shouldn't happen (the store is what raised the event in the
            // first place) — don't let a lookup miss break the publish
            // pipeline for every other handler.
            return;
        }

        await hubContext.Clients.All.SendAsync(method, IncidentBroadcastFactory.Create(incident), cancellationToken).ConfigureAwait(false);
    }
}
