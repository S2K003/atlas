using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;
using Atlas.SharedKernel.RealTime;

namespace Atlas.Api.Hubs;

/// <summary>
/// Builds the human-readable <see cref="SimulationEventBroadcast"/> for
/// each concrete simulation event. Kept as pure functions, separate from
/// <see cref="WorldHubBroadcastHandler"/>'s I/O (calling the hub), so the
/// message-building logic is unit-testable without a SignalR test
/// double.
/// </summary>
internal static class SimulationEventBroadcastFactory
{
    public static SimulationEventBroadcast Create(PowerGeneratedEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return new SimulationEventBroadcast(
            domainEvent.Envelope.EventType,
            domainEvent.PowerPlantId,
            domainEvent.Envelope.Timestamp,
            $"Generated {domainEvent.MegaWatts} MW");
    }

    public static SimulationEventBroadcast Create(PowerFailureEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return new SimulationEventBroadcast(
            domainEvent.Envelope.EventType,
            domainEvent.PowerPlantId,
            domainEvent.Envelope.Timestamp,
            "Power failure");
    }

    public static SimulationEventBroadcast Create(PowerRestoredEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return new SimulationEventBroadcast(
            domainEvent.Envelope.EventType,
            domainEvent.PowerPlantId,
            domainEvent.Envelope.Timestamp,
            "Power restored");
    }

    /// <summary>The generic cascade signal (Stage 5) — covers any entity type that doesn't (yet) have its own bespoke business event, e.g. PowerGrid/Hospital reacting to an upstream failure.</summary>
    public static SimulationEventBroadcast Create(EntityStateChangedEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        return new SimulationEventBroadcast(
            domainEvent.Envelope.EventType,
            domainEvent.EntityId,
            domainEvent.Envelope.Timestamp,
            $"{domainEvent.EntityName} ({domainEvent.EntityType}): {domainEvent.PreviousState} → {domainEvent.NewState}");
    }
}
