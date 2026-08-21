using Atlas.Modules.Incidents;
using Atlas.SharedKernel.RealTime;

namespace Atlas.Api.Hubs;

/// <summary>Maps a real <see cref="Incident"/> (Modules.Incidents) into the wire-safe <see cref="IncidentBroadcast"/> (SharedKernel.RealTime) — see IncidentBroadcast's doc comment for why this mapping can't live in SharedKernel itself.</summary>
internal static class IncidentBroadcastFactory
{
    public static IncidentBroadcast Create(Incident incident)
    {
        ArgumentNullException.ThrowIfNull(incident);
        return new IncidentBroadcast(
            incident.Id,
            incident.Title,
            incident.Severity.ToString(),
            incident.Status.ToString(),
            incident.AffectedEntities,
            incident.DetectedAt,
            incident.ResolvedAt);
    }
}
