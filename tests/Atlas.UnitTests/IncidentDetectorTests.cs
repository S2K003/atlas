using Atlas.Modules.Incidents;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

public class IncidentDetectorTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid EntityId = Guid.NewGuid();

    private static EntityStateChangedEvent StateChanged(EntityState previous, EntityState next, double criticality = 0.95) =>
        new(Envelope(), EntityId, "PowerPlant", "PowerPlant-01", previous, next, new CriticalityScore(criticality), next == EntityState.Healthy ? 1.0 : 0.0);

    private static WorldTickedEvent Tick() => new(Envelope());

    private static EventEnvelope Envelope() =>
        new(Guid.NewGuid(), Guid.NewGuid(), null, Now, "test", 1, "test");

    private static (IncidentDetector Detector, InMemoryIncidentStore Store, RecordingDomainEventPublisher Publisher) CreateDetector()
    {
        var store = new InMemoryIncidentStore();
        var publisher = new RecordingDomainEventPublisher();
        return (new IncidentDetector(store, publisher), store, publisher);
    }

    [Fact]
    public async Task An_entity_critical_for_fewer_than_three_ticks_raises_no_incident()
    {
        var (detector, store, publisher) = CreateDetector();

        await detector.HandleAsync(StateChanged(EntityState.Healthy, EntityState.Critical), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);

        Assert.Empty(store.ListAll());
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task An_entity_critical_for_three_or_more_ticks_raises_an_incident_with_computed_severity_and_publishes_IncidentDetectedEvent()
    {
        var (detector, store, publisher) = CreateDetector();

        await detector.HandleAsync(StateChanged(EntityState.Healthy, EntityState.Critical, criticality: 0.95), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);

        var incident = Assert.Single(store.ListAll());
        Assert.Equal(IncidentStatus.Detected, incident.Status);
        Assert.Equal(IncidentSeverity.High, incident.Severity); // 0.95 criticality, 1 affected entity
        Assert.Equal([EntityId], incident.AffectedEntities);

        var published = Assert.IsType<IncidentDetectedEvent>(Assert.Single(publisher.Published));
        Assert.Equal(incident.Id, published.IncidentId);
        Assert.Equal(incident.Severity, published.Severity);
    }

    [Fact]
    public async Task Recovering_before_the_tick_threshold_cancels_tracking_without_ever_raising_an_incident()
    {
        var (detector, store, publisher) = CreateDetector();

        await detector.HandleAsync(StateChanged(EntityState.Healthy, EntityState.Critical), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(StateChanged(EntityState.Critical, EntityState.Recovering), CancellationToken.None);
        await detector.HandleAsync(StateChanged(EntityState.Recovering, EntityState.Healthy), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);

        Assert.Empty(store.ListAll());
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task Recovering_after_an_incident_was_raised_resolves_it_and_publishes_IncidentResolvedEvent()
    {
        var (detector, store, publisher) = CreateDetector();

        await detector.HandleAsync(StateChanged(EntityState.Healthy, EntityState.Critical), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        var incident = Assert.Single(store.ListAll());
        Assert.Equal(IncidentStatus.Detected, incident.Status);

        await detector.HandleAsync(StateChanged(EntityState.Critical, EntityState.Recovering), CancellationToken.None);

        Assert.Equal(IncidentStatus.Resolved, incident.Status);
        Assert.NotNull(incident.ResolvedAt);

        var resolved = Assert.IsType<IncidentResolvedEvent>(Assert.Single(publisher.Published, e => e is IncidentResolvedEvent));
        Assert.Equal(incident.Id, resolved.IncidentId);
    }

    [Fact]
    public async Task An_entity_below_the_criticality_threshold_never_raises_an_incident()
    {
        var (detector, store, publisher) = CreateDetector();

        await detector.HandleAsync(StateChanged(EntityState.Healthy, EntityState.Critical, criticality: 0.1), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);

        Assert.Empty(store.ListAll());
        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task A_worsening_state_change_resets_the_consecutive_tick_counter()
    {
        var (detector, store, _) = CreateDetector();

        await detector.HandleAsync(StateChanged(EntityState.Healthy, EntityState.Warning), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        // Worsens right before the threshold would have fired — resets the clock.
        await detector.HandleAsync(StateChanged(EntityState.Warning, EntityState.Critical), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);
        await detector.HandleAsync(Tick(), CancellationToken.None);

        Assert.Empty(store.ListAll()); // only 2 ticks since the reset
    }
}
