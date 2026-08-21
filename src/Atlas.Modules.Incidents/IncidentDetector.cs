using Atlas.SharedKernel;

namespace Atlas.Modules.Incidents;

/// <summary>
/// The deterministic detection rule from docs/ARCHITECTURE.md §17/§18:
/// "an entity with criticality &gt;= threshold has been below Warning
/// for &gt;= N ticks" — <see cref="MinimumCriticalityToConsider"/> and
/// <see cref="RequiredConsecutiveTicks"/> are that threshold and N.
///
/// Reacts to two SharedKernel-hosted events, never anything
/// Modules.Simulation-specific: <see cref="EntityStateChangedEvent"/>
/// (starts/stops tracking an entity) and <see cref="WorldTickedEvent"/>
/// (the reliable per-tick pulse that lets a *duration* — "been bad for
/// N ticks" — be measured at all; a single state-change event can't
/// express "and it stayed that way"). This is what keeps Modules.Incidents
/// decoupled from Modules.Simulation entirely — it only references
/// SharedKernel, no direct module reference needed (unlike Modules.Simulation's
/// documented dependency on Modules.Scenarios).
///
/// Publishes <see cref="IncidentDetectedEvent"/>/<see cref="IncidentResolvedEvent"/>
/// for Atlas.Api's IncidentHub to broadcast (Stage 6). The triggering
/// event's CorrelationId carries forward and its EventId becomes the new
/// event's CausationId — docs/ARCHITECTURE.md §8's causal-chain rule
/// applies here too, not just inside Modules.Simulation.
/// </summary>
public sealed class IncidentDetector(IIncidentStore store, IDomainEventPublisher publisher) :
    IDomainEventHandler<EntityStateChangedEvent>,
    IDomainEventHandler<WorldTickedEvent>
{
    private const double MinimumCriticalityToConsider = 0.5;
    private const int RequiredConsecutiveTicks = 3;

    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, TrackedEntity> _tracked = [];

    public async Task HandleAsync(EntityStateChangedEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        // await isn't allowed inside a lock block, so the lock only
        // guards the in-memory bookkeeping; publishing happens after
        // it's released.
        Guid? resolvedIncidentId = null;

        lock (_lock)
        {
            if (!IsBadState(domainEvent.NewState))
            {
                if (_tracked.TryGetValue(domainEvent.EntityId, out var recovered) && recovered.OpenIncidentId is { } incidentId)
                {
                    store.Resolve(incidentId, domainEvent.Envelope.Timestamp);
                    resolvedIncidentId = incidentId;
                }

                _tracked.Remove(domainEvent.EntityId);
            }
            else if (domainEvent.Criticality.Value >= MinimumCriticalityToConsider)
            {
                // A *new* bad state (even a worsening one, e.g. Warning ->
                // Critical) resets the clock — the rule is "been bad for N
                // ticks", and this is now a different "bad".
                _tracked[domainEvent.EntityId] = new TrackedEntity(domainEvent.EntityType, domainEvent.EntityName, domainEvent.Criticality);
            }
        }

        if (resolvedIncidentId is { } id)
        {
            IncidentsTelemetry.IncidentsResolved.Add(1);
            var envelope = new EventEnvelope(
                Guid.NewGuid(), domainEvent.Envelope.CorrelationId, domainEvent.Envelope.EventId,
                domainEvent.Envelope.Timestamp, "incident.resolved", 1, nameof(IncidentDetector));
            await publisher.PublishAsync(new IncidentResolvedEvent(envelope, id), cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task HandleAsync(WorldTickedEvent domainEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);

        List<Incident> newlyDetected = [];

        lock (_lock)
        {
            foreach (var (entityId, tracking) in _tracked)
            {
                if (tracking.OpenIncidentId is not null)
                {
                    continue;
                }

                tracking.ConsecutiveBadTicks++;
                if (tracking.ConsecutiveBadTicks < RequiredConsecutiveTicks)
                {
                    continue;
                }

                var severity = IncidentSeverityCalculator.Compute([tracking.Criticality]);
                var incident = new Incident(
                    Guid.NewGuid(), // Incidents module bookkeeping, not simulation output — ADR-009 doesn't apply (see ScenariosApi's CreateScenarioRequest for the same distinction)
                    $"{tracking.EntityName} ({tracking.EntityType}) has been in a critical state for {RequiredConsecutiveTicks} ticks",
                    severity,
                    [entityId],
                    domainEvent.Envelope.Timestamp);

                store.Add(incident);
                tracking.OpenIncidentId = incident.Id;
                newlyDetected.Add(incident);
            }
        }

        foreach (var incident in newlyDetected)
        {
            IncidentsTelemetry.IncidentsDetected.Add(1, new KeyValuePair<string, object?>("severity", incident.Severity.ToString()));
            var envelope = new EventEnvelope(
                Guid.NewGuid(), domainEvent.Envelope.CorrelationId, domainEvent.Envelope.EventId,
                domainEvent.Envelope.Timestamp, "incident.detected", 1, nameof(IncidentDetector));
            await publisher.PublishAsync(
                new IncidentDetectedEvent(envelope, incident.Id, incident.Title, incident.Severity, incident.AffectedEntities),
                cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool IsBadState(EntityState state) => state is EntityState.Warning or EntityState.Critical or EntityState.Offline;

    private sealed class TrackedEntity(string entityType, string entityName, CriticalityScore criticality)
    {
        public string EntityType { get; } = entityType;
        public string EntityName { get; } = entityName;
        public CriticalityScore Criticality { get; } = criticality;
        public int ConsecutiveBadTicks { get; set; }
        public Guid? OpenIncidentId { get; set; }
    }
}
