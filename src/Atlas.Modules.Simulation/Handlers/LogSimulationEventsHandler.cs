using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Atlas.Modules.Simulation.Handlers;

/// <summary>
/// Stage 2's only event consumer — logs what the simulation engine
/// produced, proving the publish/handle pipeline actually works
/// end-to-end rather than existing only in theory. The real consumer
/// (SignalR pushing to the dashboard) arrives in Stage 3; this handler
/// stays useful alongside it rather than being deleted then.
/// </summary>
public sealed class LogSimulationEventsHandler(ILogger<LogSimulationEventsHandler> logger) :
    IDomainEventHandler<PowerGeneratedEvent>,
    IDomainEventHandler<PowerFailureEvent>,
    IDomainEventHandler<PowerRestoredEvent>
{
    public Task HandleAsync(PowerGeneratedEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        logger.LogDebug(
            "PowerPlant {PowerPlantId} generated {MegaWatts} MW at {Timestamp}",
            domainEvent.PowerPlantId, domainEvent.MegaWatts, domainEvent.Envelope.Timestamp);
        return Task.CompletedTask;
    }

    public Task HandleAsync(PowerFailureEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        logger.LogWarning(
            "PowerPlant {PowerPlantId} failed at {Timestamp}",
            domainEvent.PowerPlantId, domainEvent.Envelope.Timestamp);
        return Task.CompletedTask;
    }

    public Task HandleAsync(PowerRestoredEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        logger.LogInformation(
            "PowerPlant {PowerPlantId} restored at {Timestamp}",
            domainEvent.PowerPlantId, domainEvent.Envelope.Timestamp);
        return Task.CompletedTask;
    }
}
