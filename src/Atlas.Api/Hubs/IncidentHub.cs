using Atlas.Modules.Incidents;
using Atlas.SharedKernel.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace Atlas.Api.Hubs;

/// <summary>Pushes incident lifecycle events to connected dashboards — a separate hub from WorldHub, per ADR-004. No authorization yet — Stage 13.</summary>
public sealed class IncidentHub(IIncidentStore store) : Hub
{
    /// <summary>Lets a newly-connected client fetch existing incident history instead of waiting for a future push — same fix as WorldHub.GetSnapshot, see its doc comment.</summary>
    public Task<IReadOnlyList<IncidentBroadcast>> GetHistory()
    {
        var incidents = store.ListAll().Select(IncidentBroadcastFactory.Create).ToArray();
        return Task.FromResult<IReadOnlyList<IncidentBroadcast>>(incidents);
    }
}
