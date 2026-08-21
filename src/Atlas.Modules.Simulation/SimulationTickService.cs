using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Atlas.Modules.Simulation;

/// <summary>
/// The host tick loop (docs/ARCHITECTURE.md §9): every second of real
/// time, advance <see cref="ActiveSimulation.CurrentWorld"/> one tick and
/// publish whatever domain events it produced. Does nothing if no
/// scenario has been started yet (<see cref="ScenarioRunner"/> is what
/// starts one), and stops ticking a world once its scenario's Duration
/// has elapsed (<see cref="SimulationWorld.IsComplete"/>) — it freezes in
/// its final state rather than resetting or looping, since what should
/// happen after a scenario completes isn't decided yet.
///
/// Lives in the module itself (not a specific host project) so any host
/// that calls <see cref="SimulationModule.AddSimulationEngine"/> gets the
/// same tick loop — currently that's Atlas.Api (ADR-011, interim: same
/// process as the SignalR hub) and, standalone, Atlas.Workers.
///
/// The one-second interval is a host concern — how often this loop asks
/// the world to advance — unrelated to how much *simulated* time that
/// represents, which is entirely up to <see cref="ISimulationClock"/>'s
/// mode (ADR-003).
/// </summary>
public sealed class SimulationTickService(ActiveSimulation activeSimulation, IDomainEventPublisher publisher, ILogger<SimulationTickService> logger) : BackgroundService
{
    private static readonly TimeSpan HostTickInterval = TimeSpan.FromSeconds(1);

    // Tracks which world's completion was already logged, by reference —
    // not a plain bool, because a new scenario (a new SimulationWorld
    // instance) can start after an earlier one completed, and that one
    // deserves its own completion log line.
    private SimulationWorld? _lastLoggedCompletedWorld;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(HostTickInterval);

        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            await ExecuteTickAsync(stoppingToken).ConfigureAwait(false);
        }
    }

    /// <summary>The actual per-tick work, factored out of the timer loop so it's directly unit-testable without waiting on a <see cref="PeriodicTimer"/>.</summary>
    internal async Task ExecuteTickAsync(CancellationToken cancellationToken)
    {
        var world = activeSimulation.CurrentWorld;
        if (world is null)
        {
            return;
        }

        if (world.IsComplete)
        {
            if (!ReferenceEquals(_lastLoggedCompletedWorld, world))
            {
                logger.LogInformation("Scenario {ScenarioName} reached its Duration; no longer ticking", activeSimulation.CurrentScenario?.Name);
                _lastLoggedCompletedWorld = world;
            }

            return;
        }

        var events = world.Tick();

        foreach (var domainEvent in events)
        {
            // A per-event span, tagged with the envelope's correlation/
            // causation Ids — docs/ARCHITECTURE.md §12: "correlated via
            // CorrelationId/CausationId propagated into span attributes".
            using var activity = SimulationTelemetry.ActivitySource.StartActivity($"publish {domainEvent.Envelope.EventType}");
            activity?.SetTag("atlas.correlation_id", domainEvent.Envelope.CorrelationId);
            activity?.SetTag("atlas.causation_id", domainEvent.Envelope.CausationId);
            activity?.SetTag("atlas.event_type", domainEvent.Envelope.EventType);

            await PublishAsync(domainEvent, cancellationToken).ConfigureAwait(false);

            SimulationTelemetry.EventsPublished.Add(1, new KeyValuePair<string, object?>("event_type", domainEvent.Envelope.EventType));
        }
    }

    // IDomainEventPublisher.PublishAsync<T> is generic over the *static*
    // event type, but world.Tick() only knows the events' common
    // IDomainEvent interface at compile time — this dispatches to the
    // correctly-typed call via a runtime type switch so each handler still
    // gets a strongly-typed event, matching ADR-002's per-event-type
    // handler model instead of collapsing everything to IDomainEvent.
    private Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken) => domainEvent switch
    {
        EntityRegisteredEvent e => publisher.PublishAsync(e, cancellationToken),
        PowerGeneratedEvent e => publisher.PublishAsync(e, cancellationToken),
        PowerFailureEvent e => publisher.PublishAsync(e, cancellationToken),
        PowerRestoredEvent e => publisher.PublishAsync(e, cancellationToken),
        EntityStateChangedEvent e => publisher.PublishAsync(e, cancellationToken),
        WorldTickedEvent e => publisher.PublishAsync(e, cancellationToken),
        _ => LogUnhandledEventType(domainEvent),
    };

    private Task LogUnhandledEventType(IDomainEvent domainEvent)
    {
        // Not a failure — just means a new event type was added to the
        // simulation core without a matching case here. Logged instead of
        // thrown so the tick loop keeps running for every other entity.
        logger.LogWarning("No publish case wired up for event type {EventType}", domainEvent.Envelope.EventType);
        return Task.CompletedTask;
    }
}
