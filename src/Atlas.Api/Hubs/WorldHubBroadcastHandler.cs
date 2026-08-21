using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;
using Atlas.SharedKernel.RealTime;
using Microsoft.AspNetCore.SignalR;

namespace Atlas.Api.Hubs;

/// <summary>
/// Translates simulation domain events into <see cref="WorldHub"/> pushes
/// (ADR-004: hubs push view-model projections, never simulation internals
/// directly). On every event, pushes the specific event (live event
/// stream) and a fresh full entity snapshot (city view / entity
/// inspector's data source) — simplest correct way to keep the snapshot
/// current without teaching <see cref="SimulationTickService"/> anything
/// about SignalR.
///
/// Lives in Atlas.Api, not Atlas.Modules.Simulation: it depends on
/// <see cref="WorldHub"/>, a type only Atlas.Api (the SignalR host) owns
/// — registering it here, not inside <c>AddSimulationEngine</c>, is what
/// keeps the module transport-agnostic (docs/ARCHITECTURE.md §6).
/// </summary>
public sealed class WorldHubBroadcastHandler(IHubContext<WorldHub> hubContext, ActiveSimulation activeSimulation, RecentEventBuffer recentEvents) :
    IDomainEventHandler<PowerGeneratedEvent>,
    IDomainEventHandler<PowerFailureEvent>,
    IDomainEventHandler<PowerRestoredEvent>,
    IDomainEventHandler<EntityStateChangedEvent>
{
    public Task HandleAsync(PowerGeneratedEvent domainEvent, CancellationToken cancellationToken) =>
        BroadcastAsync(SimulationEventBroadcastFactory.Create(domainEvent), cancellationToken);

    public Task HandleAsync(PowerFailureEvent domainEvent, CancellationToken cancellationToken) =>
        BroadcastAsync(SimulationEventBroadcastFactory.Create(domainEvent), cancellationToken);

    public Task HandleAsync(PowerRestoredEvent domainEvent, CancellationToken cancellationToken) =>
        BroadcastAsync(SimulationEventBroadcastFactory.Create(domainEvent), cancellationToken);

    // Covers PowerGrid/Hospital cascading (Stage 5) — they have no
    // bespoke business event of their own yet, only this generic one.
    public Task HandleAsync(EntityStateChangedEvent domainEvent, CancellationToken cancellationToken) =>
        BroadcastAsync(SimulationEventBroadcastFactory.Create(domainEvent), cancellationToken);

    private async Task BroadcastAsync(SimulationEventBroadcast broadcast, CancellationToken cancellationToken)
    {
        // Stage 14: recorded before the push so a client that calls
        // WorldHub.GetRecentEvents() concurrently with this broadcast
        // never sees a version older than what's about to be (or was
        // just) pushed live.
        recentEvents.Add(broadcast);

        await hubContext.Clients.All.SendAsync(WorldHubContract.EventOccurredMethod, broadcast, cancellationToken).ConfigureAwait(false);

        var entities = activeSimulation.CurrentWorld?.Entities ?? [];
        var snapshot = entities.Select(EntitySnapshotDto.FromEntity).ToArray();
        await hubContext.Clients.All.SendAsync(WorldHubContract.WorldSnapshotMethod, snapshot, cancellationToken).ConfigureAwait(false);
    }
}
