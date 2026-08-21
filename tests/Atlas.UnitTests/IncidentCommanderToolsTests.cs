using Atlas.Modules.AI;
using Atlas.Modules.Incidents;
using Atlas.Modules.Interventions;
using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

/// <summary>
/// Stage 10's typed AI tools (docs/ARCHITECTURE.md §10) exercised as plain
/// method calls — no <c>IChatClient</c>, no Ollama, involved. These prove
/// the tools return correct data given real domain objects; whether a
/// given model reliably calls them is the eval harness's job, not a unit
/// test's (see docs/CHANGELOG.md's Stage 10 entry).
/// </summary>
public class IncidentCommanderToolsTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string PlantName = "PowerPlant-01";
    private const string GridName = "PowerGrid-01";
    private const string HospitalName = "Hospital-01";

    private sealed record Fixture(
        IncidentCommanderTools Tools,
        PowerPlant Plant,
        PowerGrid Grid,
        Hospital Hospital,
        IIncidentStore IncidentStore,
        CommandCenterNotificationCounter NotificationCounter,
        InMemoryInterventionStore InterventionStore);

    /// <summary>Plant → Grid → Hospital, none of them failing — same vertical slice as <see cref="WhatIfServiceTests"/>, minus the pre-baked failure (most of these tools don't need one).</summary>
    private static Fixture CreateFixture()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var world = new SimulationWorld(clock, random);

        var plant = new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start);
        var grid = new PowerGrid(Guid.NewGuid(), GridName, null, 500, Start);
        var hospital = new Hospital(Guid.NewGuid(), HospitalName, null, Start);
        world.AddEntity(plant);
        world.AddEntity(grid);
        world.AddEntity(hospital);
        world.DependencyGraph.AddDependency(grid.Id, plant.Id);
        world.DependencyGraph.AddDependency(hospital.Id, grid.Id);

        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, BuiltInScenarios.NormalDay);

        var incidentStore = new InMemoryIncidentStore();
        var notificationCounter = new CommandCenterNotificationCounter();
        var interventionStore = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));

        var tools = new IncidentCommanderTools(
            activeSimulation, incidentStore, new FakeReplayService(), new WhatIfService(), notificationCounter, interventionStore);

        return new Fixture(tools, plant, grid, hospital, incidentStore, notificationCounter, interventionStore);
    }

    [Fact]
    public void ListEntities_returns_every_entity_sorted_by_name()
    {
        var fixture = CreateFixture();

        var entities = fixture.Tools.ListEntities();

        Assert.Equal([HospitalName, GridName, PlantName], entities.Select(e => e.Name));
    }

    [Fact]
    public void ListEntities_throws_when_no_scenario_is_running()
    {
        var tools = new IncidentCommanderTools(
            new ActiveSimulation(), new InMemoryIncidentStore(), new FakeReplayService(), new WhatIfService(),
            new CommandCenterNotificationCounter(), new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start)));

        Assert.Throws<InvalidOperationException>(() => tools.ListEntities());
    }

    [Fact]
    public void InspectEntity_returns_the_entity_s_current_snapshot()
    {
        var fixture = CreateFixture();

        var snapshot = fixture.Tools.InspectEntity(PlantName);

        Assert.Equal(fixture.Plant.Id, snapshot.Id);
        Assert.Equal("PowerPlant", snapshot.Type);
        Assert.Equal("Healthy", snapshot.Status);
    }

    [Fact]
    public void InspectEntity_throws_for_an_unknown_name()
    {
        var fixture = CreateFixture();

        Assert.Throws<ArgumentException>(() => fixture.Tools.InspectEntity("Does-Not-Exist"));
    }

    [Fact]
    public void InspectEntity_throws_when_no_scenario_is_running()
    {
        var tools = new IncidentCommanderTools(
            new ActiveSimulation(), new InMemoryIncidentStore(), new FakeReplayService(), new WhatIfService(),
            new CommandCenterNotificationCounter(), new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start)));

        Assert.Throws<InvalidOperationException>(() => tools.InspectEntity(PlantName));
    }

    [Fact]
    public void GetDependencyGraph_reports_direct_upstream_and_downstream_names()
    {
        var fixture = CreateFixture();

        var summary = fixture.Tools.GetDependencyGraph(GridName);

        Assert.Equal(GridName, summary.EntityName);
        Assert.Equal([PlantName], summary.DependsOn);
        Assert.Equal([HospitalName], summary.Dependents);
    }

    [Fact]
    public void GetDependencyGraph_flags_a_link_in_a_single_chain_as_a_single_point_of_failure()
    {
        // Plant -> Grid -> Hospital with no redundant path: Grid is the
        // only route from Plant to Hospital, so it's a SPOF for Hospital.
        var fixture = CreateFixture();

        var summary = fixture.Tools.GetDependencyGraph(GridName);

        Assert.True(summary.IsSinglePointOfFailure);
    }

    [Fact]
    public void GetMetrics_counts_open_incidents_separately_from_the_total_and_reads_the_live_notification_count()
    {
        var fixture = CreateFixture();
        var resolved = new Incident(Guid.NewGuid(), "Resolved incident", IncidentSeverity.Low, [fixture.Plant.Id], Start);
        resolved.Resolve(Start.AddMinutes(5));
        var open = new Incident(Guid.NewGuid(), "Open incident", IncidentSeverity.High, [fixture.Grid.Id], Start);
        fixture.IncidentStore.Add(resolved);
        fixture.IncidentStore.Add(open);
        fixture.NotificationCounter.Increment();
        fixture.NotificationCounter.Increment();

        var metrics = fixture.Tools.GetMetrics();

        Assert.Equal(1, metrics.OpenIncidentCount);
        Assert.Equal(2, metrics.TotalIncidentsDetected);
        Assert.Equal(2, metrics.CommandCenterNotificationsPublished);
    }

    [Fact]
    public void FindHistoricalIncidents_filters_by_the_affected_entity_s_name()
    {
        var fixture = CreateFixture();
        var plantIncident = new Incident(Guid.NewGuid(), "Plant incident", IncidentSeverity.High, [fixture.Plant.Id], Start);
        var gridIncident = new Incident(Guid.NewGuid(), "Grid incident", IncidentSeverity.Medium, [fixture.Grid.Id], Start);
        fixture.IncidentStore.Add(plantIncident);
        fixture.IncidentStore.Add(gridIncident);

        var found = fixture.Tools.FindHistoricalIncidents(entityName: PlantName);

        Assert.Equal([plantIncident.Id], found.Select(i => i.Id));
    }

    [Fact]
    public void FindHistoricalIncidents_filters_by_severity()
    {
        var fixture = CreateFixture();
        var highSeverity = new Incident(Guid.NewGuid(), "High severity", IncidentSeverity.High, [fixture.Plant.Id], Start);
        var lowSeverity = new Incident(Guid.NewGuid(), "Low severity", IncidentSeverity.Low, [fixture.Plant.Id], Start);
        fixture.IncidentStore.Add(highSeverity);
        fixture.IncidentStore.Add(lowSeverity);

        var found = fixture.Tools.FindHistoricalIncidents(severity: "High");

        Assert.Equal([highSeverity.Id], found.Select(i => i.Id));
    }

    [Fact]
    public async Task RunSimulation_returns_one_projected_branch_covering_every_entity()
    {
        var fixture = CreateFixture();

        var result = await fixture.Tools.RunSimulation(tickCount: 5);

        Assert.Equal("Projected", result.Label);
        Assert.Equal(5, result.TicksSimulated);
        Assert.Equal(3, result.FinalState.Count);
    }

    [Fact]
    public async Task CompareSimulations_runs_every_requested_branch_independently()
    {
        var fixture = CreateFixture();
        // Fail, not BeginRecovery: CreateFixture's plant starts Healthy,
        // and BeginRecovery is only a legal transition from a failed
        // state (PowerPlant's own state machine) — this test only needs
        // *some* valid action to prove branches are forwarded correctly,
        // not to exercise recovery physics (WhatIfServiceTests already
        // covers that against a pre-failed world).
        WhatIfBranchRequest[] branches =
        [
            new WhatIfBranchRequest("Do Nothing", []),
            new WhatIfBranchRequest("Fail Plant", [new WhatIfInterventionRequest(PlantName, "Fail", TimeSpan.Zero)]),
        ];

        var results = await fixture.Tools.CompareSimulations(branches, tickCount: 3);

        Assert.Equal(["Do Nothing", "Fail Plant"], results.Select(r => r.Label));
        Assert.All(results, r => Assert.Equal(3, r.TicksSimulated));
    }

    [Fact]
    public async Task EvaluateIntervention_compares_doing_nothing_against_the_proposed_action()
    {
        var fixture = CreateFixture();

        // Fail, not BeginRecovery — see CompareSimulations_runs_every_requested_branch_independently's comment.
        var results = await fixture.Tools.EvaluateIntervention(PlantName, "Fail", relativeDelaySeconds: 0, tickCount: 3);

        Assert.Equal(2, results.Count);
        Assert.Equal("Do Nothing", results[0].Label);
        Assert.Contains(PlantName, results[1].Label);
    }

    [Fact]
    public async Task ProposeIntervention_creates_a_Proposed_intervention_attributed_to_the_AI()
    {
        var fixture = CreateFixture();

        var result = await fixture.Tools.ProposeIntervention(
            title: "Recover the plant",
            description: "Begin recovery now to prevent cascading failure.",
            targetEntityName: PlantName,
            action: "BeginRecovery",
            relativeDelaySeconds: 0,
            rationale: "It's a single point of failure for the whole grid.");

        Assert.Equal("Proposed", result.Status);
        var stored = await fixture.InterventionStore.FindByIdAsync(result.InterventionId);
        Assert.NotNull(stored);
        Assert.Equal("AI Incident Commander", stored.ProposedBy);
        Assert.Equal(InterventionStatus.Proposed, stored.Status);
    }

    [Fact]
    public async Task GetIncidentTimeline_combines_the_incident_s_own_summary_with_recent_run_events()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var world = new SimulationWorld(clock, new DeterministicRandom(seed: 1));
        world.AddEntity(new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start));
        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, BuiltInScenarios.NormalDay);

        var incidentStore = new InMemoryIncidentStore();
        var incident = new Incident(Guid.NewGuid(), "Power Plant Failure", IncidentSeverity.Critical, [world.Entities[0].Id], Start);
        incidentStore.Add(incident);

        RecentEventSummary[] seeded = [new RecentEventSummary("simulation.power.failure", Start, "Atlas.Modules.Simulation", Guid.NewGuid())];
        var tools = new IncidentCommanderTools(
            activeSimulation, incidentStore, new FakeReplayService(seeded), new WhatIfService(),
            new CommandCenterNotificationCounter(), new InMemoryInterventionStore(new FakeLiveInterventionApplier(), provider));

        var timeline = await tools.GetIncidentTimeline(incident.Id);

        Assert.Equal(incident.Id, timeline.IncidentId);
        Assert.Equal("Power Plant Failure", timeline.Title);
        Assert.Equal("Critical", timeline.Severity);
        Assert.Equal(seeded, timeline.RecentEvents);
    }

    [Fact]
    public async Task GetIncidentTimeline_throws_for_an_unknown_incident_Id()
    {
        var fixture = CreateFixture();

        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Tools.GetIncidentTimeline(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetRecentEvents_delegates_to_the_replay_service_for_the_active_run()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var world = new SimulationWorld(clock, new DeterministicRandom(seed: 1));
        world.AddEntity(new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start));
        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, BuiltInScenarios.NormalDay);

        RecentEventSummary[] seeded = [new RecentEventSummary("simulation.world.ticked", Start, "Atlas.Modules.Simulation", Guid.NewGuid())];
        var tools = new IncidentCommanderTools(
            activeSimulation, new InMemoryIncidentStore(), new FakeReplayService(seeded), new WhatIfService(),
            new CommandCenterNotificationCounter(), new InMemoryInterventionStore(new FakeLiveInterventionApplier(), provider));

        var events = await tools.GetRecentEvents();

        Assert.Equal(seeded, events);
    }
}
