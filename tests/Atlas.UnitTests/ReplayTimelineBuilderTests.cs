using System.Text.Json;
using Atlas.Modules.Incidents;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Infrastructure;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

/// <summary>
/// Exercises <see cref="ReplayTimelineBuilder"/> directly against
/// hand-built <see cref="EventLogEntry"/> rows — no database, no
/// <see cref="EventLogHandler{TEvent}"/> involved, matching this
/// project's established "pure logic is unit-tested, DB-touching glue is
/// verified manually against a real Postgres" split (see
/// docs/CHANGELOG.md's Stage 4 entry). Payloads are produced by
/// serializing the *real* event records through the *real*
/// <see cref="EventLogJson"/> options — the same path
/// <see cref="EventLogHandler{TEvent}"/> uses in production — so a test
/// here would actually catch a real shape mismatch, not just agree with
/// itself.
/// </summary>
public class ReplayTimelineBuilderTests
{
    private static readonly Guid RunId = Guid.NewGuid();
    private static readonly Guid ScenarioId = Guid.NewGuid();
    private const string ScenarioName = "Test Scenario";
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private long _nextId = 1;

    [Fact]
    public void Build_with_no_entries_returns_an_empty_timeline()
    {
        var timeline = ReplayTimelineBuilder.Build(RunId, ScenarioName, []);

        Assert.Equal(RunId, timeline.RunId);
        Assert.Equal(ScenarioName, timeline.ScenarioName);
        Assert.Empty(timeline.Frames);
    }

    [Fact]
    public void An_entity_that_never_changes_state_still_appears_in_every_frame()
    {
        var entityId = Guid.NewGuid();
        var entries = new List<EventLogEntry>
        {
            Registered(entityId, "PowerPlant", "PowerPlant-01", at: Start),
            Ticked(at: Start.AddSeconds(1)),
            Ticked(at: Start.AddSeconds(2)),
        };

        var timeline = ReplayTimelineBuilder.Build(RunId, ScenarioName, entries);

        Assert.Equal(2, timeline.Frames.Count);
        foreach (var frame in timeline.Frames)
        {
            var entity = Assert.Single(frame.Entities);
            Assert.Equal(entityId, entity.Id);
            Assert.Equal("Healthy", entity.Status);
            Assert.Equal(1.0, entity.Health);
        }
    }

    [Fact]
    public void An_entity_state_change_is_visible_starting_from_the_tick_it_happened_in()
    {
        var entityId = Guid.NewGuid();
        var entries = new List<EventLogEntry>
        {
            Registered(entityId, "PowerPlant", "PowerPlant-01", at: Start),
            Ticked(at: Start.AddSeconds(1)), // frame 1: still healthy
            StateChanged(entityId, "PowerPlant", "PowerPlant-01", EntityState.Healthy, EntityState.Critical, health: 0.0, at: Start.AddSeconds(2)),
            Ticked(at: Start.AddSeconds(2)), // frame 2: now critical
        };

        var timeline = ReplayTimelineBuilder.Build(RunId, ScenarioName, entries);

        Assert.Equal(2, timeline.Frames.Count);
        Assert.Equal("Healthy", Assert.Single(timeline.Frames[0].Entities).Status);
        var laterEntity = Assert.Single(timeline.Frames[1].Entities);
        Assert.Equal("Critical", laterEntity.Status);
        Assert.Equal(0.0, laterEntity.Health);
    }

    [Fact]
    public void An_incident_lifecycle_is_reconstructed_from_detected_through_resolved()
    {
        var entityId = Guid.NewGuid();
        var incidentId = Guid.NewGuid();
        var entries = new List<EventLogEntry>
        {
            Registered(entityId, "PowerPlant", "PowerPlant-01", at: Start),
            Ticked(at: Start.AddSeconds(1)), // frame 1: no incident yet
            IncidentDetected(incidentId, "PowerPlant-01 has been critical", IncidentSeverity.High, [entityId], at: Start.AddSeconds(2)),
            Ticked(at: Start.AddSeconds(2)), // frame 2: incident open
            IncidentResolved(incidentId, at: Start.AddSeconds(3)),
            Ticked(at: Start.AddSeconds(3)), // frame 3: incident resolved
        };

        var timeline = ReplayTimelineBuilder.Build(RunId, ScenarioName, entries);

        Assert.Equal(3, timeline.Frames.Count);
        Assert.Empty(timeline.Frames[0].Incidents);

        var openIncident = Assert.Single(timeline.Frames[1].Incidents);
        Assert.Equal("Detected", openIncident.Status);
        Assert.Null(openIncident.ResolvedAt);

        var resolvedIncident = Assert.Single(timeline.Frames[2].Incidents);
        Assert.Equal("Resolved", resolvedIncident.Status);
        Assert.NotNull(resolvedIncident.ResolvedAt);
    }

    [Fact]
    public void An_unrecognized_event_type_is_read_from_the_log_but_does_not_affect_reconstruction()
    {
        // energy.power-plant.generated fires every tick a healthy plant is
        // ticked, but it carries nothing state-reconstruction needs — it
        // shouldn't break the build or produce a frame of its own.
        var entityId = Guid.NewGuid();
        var entries = new List<EventLogEntry>
        {
            Registered(entityId, "PowerPlant", "PowerPlant-01", at: Start),
            PowerGenerated(entityId, at: Start.AddSeconds(1)),
            Ticked(at: Start.AddSeconds(1)),
        };

        var timeline = ReplayTimelineBuilder.Build(RunId, ScenarioName, entries);

        Assert.Single(timeline.Frames);
        Assert.Equal("Healthy", Assert.Single(timeline.Frames[0].Entities).Status);
    }

    private EventLogEntry Registered(Guid entityId, string type, string name, DateTimeOffset at) =>
        Row("entity.registered", new EntityRegisteredEvent(Envelope(at), entityId, type, name, new CriticalityScore(0.95)), at);

    private EventLogEntry StateChanged(Guid entityId, string type, string name, EntityState previous, EntityState next, double health, DateTimeOffset at) =>
        Row("entity.state-changed", new EntityStateChangedEvent(Envelope(at), entityId, type, name, previous, next, new CriticalityScore(0.95), health), at);

    private EventLogEntry Ticked(DateTimeOffset at) =>
        Row("simulation.world.ticked", new WorldTickedEvent(Envelope(at)), at);

    private EventLogEntry IncidentDetected(Guid incidentId, string title, IncidentSeverity severity, IReadOnlyList<Guid> affectedEntities, DateTimeOffset at) =>
        Row("incident.detected", new IncidentDetectedEvent(Envelope(at), incidentId, title, severity, affectedEntities), at);

    private EventLogEntry IncidentResolved(Guid incidentId, DateTimeOffset at) =>
        Row("incident.resolved", new IncidentResolvedEvent(Envelope(at), incidentId), at);

    private EventLogEntry PowerGenerated(Guid plantId, DateTimeOffset at) =>
        Row("energy.power-plant.generated", new Modules.Simulation.Events.PowerGeneratedEvent(Envelope(at), plantId, 500), at);

    private static EventEnvelope Envelope(DateTimeOffset at) => new(Guid.NewGuid(), Guid.NewGuid(), null, at, "test", 1, "test");

    private EventLogEntry Row<TEvent>(string eventType, TEvent domainEvent, DateTimeOffset occurredAt) where TEvent : IDomainEvent => new()
    {
        Id = _nextId++,
        RunId = RunId,
        ScenarioId = ScenarioId,
        ScenarioName = ScenarioName,
        EventId = domainEvent.Envelope.EventId,
        CorrelationId = domainEvent.Envelope.CorrelationId,
        CausationId = domainEvent.Envelope.CausationId,
        EventType = eventType,
        Version = domainEvent.Envelope.Version,
        Source = domainEvent.Envelope.Source,
        OccurredAt = occurredAt,
        RecordedAt = occurredAt,
        PayloadJson = JsonSerializer.Serialize(domainEvent, EventLogJson.Options),
    };
}
