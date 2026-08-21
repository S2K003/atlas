using System.Text.Json;
using Atlas.Modules.Simulation;
using Atlas.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Atlas.Modules.Simulation.Infrastructure;

/// <summary>
/// Durably logs every domain event published anywhere in the app — the
/// "durable historical event storage" ROADMAP.md's Stage 7 asks for.
///
/// Registered as a single <b>open generic</b> (<c>services.AddSingleton(typeof(IDomainEventHandler&lt;&gt;),
/// typeof(EventLogHandler&lt;&gt;))</c>, see <see cref="SimulationModule.AddSimulationEngine"/>)
/// instead of one closed registration per concrete event type. The
/// container closes it over whatever <c>TEvent</c> a given
/// <see cref="IDomainEventPublisher.PublishAsync{TEvent}"/> call uses, so
/// this handler automatically covers every event type that exists today
/// <i>and</i> any added later — including <c>Atlas.Modules.Incidents</c>'
/// <c>IncidentDetectedEvent</c>/<c>IncidentResolvedEvent</c>, without this
/// project ever referencing that module (the generic constraint is just
/// <see cref="IDomainEvent"/>; <c>System.Text.Json</c> serializes
/// <c>TEvent</c> reflectively at runtime, so no compile-time reference to
/// the concrete type's own assembly is needed here).
///
/// <b>Why it isn't registered scoped, the way <see cref="ReplayService"/>
/// is:</b> <see cref="InProcessDomainEventPublisher"/> is itself a
/// singleton that resolves handlers from the *root* service provider
/// (see its own doc comment) — a scoped <see cref="SimulationDbContext"/>
/// resolved that way would either throw (under scope-validation) or, worse,
/// silently become a single instance shared for the app's whole lifetime.
/// This handler is a singleton and opens its own short-lived
/// <see cref="IServiceScope"/> per event instead — the pattern
/// <see cref="SimulationModule.AddSimulationEngine"/>'s own doc comment
/// already flags as what a future DbContext-touching handler would need.
///
/// <b>Failure handling</b>: a Postgres outage must never stop the tick
/// loop — durable logging is an observability nicety layered on top of
/// the simulation, not a dependency of it. Persistence failures are
/// caught and logged, never rethrown, the same "don't let a side channel
/// take down the main path" reasoning <c>Atlas.Api</c>'s
/// <c>WorldHubBroadcastHandler</c> already applies to a disconnected
/// SignalR client.
/// </summary>
public sealed class EventLogHandler<TEvent>(
    IServiceScopeFactory scopeFactory,
    ActiveSimulation activeSimulation,
    TimeProvider timeProvider,
    ILogger<EventLogHandler<TEvent>> logger) : IDomainEventHandler<TEvent>
    where TEvent : IDomainEvent
{
    public async Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        var world = activeSimulation.CurrentWorld;
        var scenario = activeSimulation.CurrentScenario;
        if (world is null || scenario is null)
        {
            // Nothing has ever been started yet — theoretically only
            // reachable in tests that publish events directly without
            // going through ScenarioRunner. Not an error; just nothing to
            // attribute this event's run to.
            return;
        }

        var entry = new EventLogEntry
        {
            RunId = world.RunId,
            ScenarioId = scenario.Id,
            ScenarioName = scenario.Name,
            EventId = domainEvent.Envelope.EventId,
            CorrelationId = domainEvent.Envelope.CorrelationId,
            CausationId = domainEvent.Envelope.CausationId,
            EventType = domainEvent.Envelope.EventType,
            Version = domainEvent.Envelope.Version,
            Source = domainEvent.Envelope.Source,
            OccurredAt = domainEvent.Envelope.Timestamp,
            RecordedAt = timeProvider.GetUtcNow(),
            PayloadJson = JsonSerializer.Serialize(domainEvent, EventLogJson.Options),
        };

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SimulationDbContext>();
            dbContext.EventLog.Add(entry);
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Deliberately broad: this is a best-effort side channel, and
            // the specific failure (connection refused, timeout, schema
            // not migrated yet) doesn't change the response — log and
            // move on.
            logger.LogWarning(ex, "Failed to persist event {EventType} ({EventId}) to the durable event log", domainEvent.Envelope.EventType, domainEvent.Envelope.EventId);
        }
    }
}
