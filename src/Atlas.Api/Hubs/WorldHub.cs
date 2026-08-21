using Atlas.Modules.Simulation;
using Atlas.SharedKernel.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace Atlas.Api.Hubs;

/// <summary>
/// Pushes entity state and simulation events to connected dashboards
/// (ADR-004). No authorization yet — that's Stage 13 (docs/ARCHITECTURE.md
/// §11).
/// </summary>
public sealed class WorldHub(ActiveSimulation activeSimulation) : Hub
{
    /// <summary>Lets a newly-connected client fetch the current entity list instead of waiting for a future push (Stage 6 — fixes the gap noted in Stage 5: a dashboard opened after a scenario has already settled used to look empty until something changed again).</summary>
    public Task<IReadOnlyList<EntitySnapshotDto>> GetSnapshot()
    {
        var entities = activeSimulation.CurrentWorld?.Entities ?? [];
        return Task.FromResult<IReadOnlyList<EntitySnapshotDto>>([.. entities.Select(EntitySnapshotDto.FromEntity)]);
    }
}
