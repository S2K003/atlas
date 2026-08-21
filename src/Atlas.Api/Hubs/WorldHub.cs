using Atlas.Modules.Simulation;
using Atlas.SharedKernel.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace Atlas.Api.Hubs;

/// <summary>
/// Pushes entity state and simulation events to connected dashboards
/// (ADR-004). No authorization yet — that's Stage 13 (docs/ARCHITECTURE.md
/// §11).
/// </summary>
public sealed class WorldHub(ActiveSimulation activeSimulation, RecentEventBuffer recentEvents) : Hub
{
    /// <summary>Lets a newly-connected client fetch the current entity list instead of waiting for a future push (Stage 6 — fixes the gap noted in Stage 5: a dashboard opened after a scenario has already settled used to look empty until something changed again).</summary>
    public Task<IReadOnlyList<EntitySnapshotDto>> GetSnapshot()
    {
        var entities = activeSimulation.CurrentWorld?.Entities ?? [];
        return Task.FromResult<IReadOnlyList<EntitySnapshotDto>>([.. entities.Select(EntitySnapshotDto.FromEntity)]);
    }

    /// <summary>
    /// The same "fetch instead of waiting for a push" fix as
    /// <see cref="GetSnapshot"/>, for the live event stream instead of
    /// entities (Stage 14 — confirmed live on Render: a client that
    /// (re)connects to an already-running Atlas.Api saw "no events yet"
    /// indefinitely, since <see cref="WorldHubContract.EventOccurredMethod"/>
    /// only ever pushes events that happen *after* the connection starts).
    /// See <see cref="RecentEventBuffer"/>'s own doc comment for why this
    /// is backed by an in-memory buffer, not the durable event log.
    /// </summary>
    public Task<IReadOnlyList<SimulationEventBroadcast>> GetRecentEvents() =>
        Task.FromResult(recentEvents.GetRecent());
}
