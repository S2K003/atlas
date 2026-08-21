using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.Modules.Simulation.Events;
using Atlas.UnitTests.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Atlas.UnitTests;

public class SimulationTickServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static Scenario MinimalScenario(TimeSpan duration) => new(
        Guid.NewGuid(), "Test Scenario", "For SimulationTickService tests", Seed: 1,
        InitialConditions: [], ScheduledEvents: [], FailureRules: [], duration, Objectives: []);

    [Fact]
    public async Task ExecuteTickAsync_ticks_the_active_world_and_publishes_every_resulting_event()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var scenario = MinimalScenario(TimeSpan.FromHours(1));
        var world = new SimulationWorld(clock, random, scenario);
        world.AddEntity(new PowerPlant(Guid.NewGuid(), "Test Plant", location: null, capacityMegaWatts: 100, Start));

        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, scenario);

        var publisher = new RecordingDomainEventPublisher();
        var service = new SimulationTickService(activeSimulation, publisher, NullLogger<SimulationTickService>.Instance);

        provider.Advance(TimeSpan.FromSeconds(1));
        await service.ExecuteTickAsync(CancellationToken.None);

        // Step 0's EntityRegisteredEvent (first tick only, Stage 7), the
        // entity's own event, and the always-emitted WorldTickedEvent.
        Assert.Equal(3, publisher.Published.Count);
        Assert.Contains(publisher.Published, e => e is Atlas.SharedKernel.EntityRegisteredEvent);
        Assert.Contains(publisher.Published, e => e is PowerGeneratedEvent);
        Assert.Contains(publisher.Published, e => e is Atlas.SharedKernel.WorldTickedEvent);
    }

    [Fact]
    public async Task ExecuteTickAsync_does_nothing_when_no_scenario_has_been_started()
    {
        var activeSimulation = new ActiveSimulation(); // CurrentWorld is null
        var publisher = new RecordingDomainEventPublisher();
        var service = new SimulationTickService(activeSimulation, publisher, NullLogger<SimulationTickService>.Instance);

        await service.ExecuteTickAsync(CancellationToken.None);

        Assert.Empty(publisher.Published);
    }

    [Fact]
    public async Task ExecuteTickAsync_stops_ticking_once_the_scenarios_duration_has_elapsed()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var scenario = MinimalScenario(TimeSpan.FromSeconds(1)); // very short duration
        var world = new SimulationWorld(clock, random, scenario);
        world.AddEntity(new PowerPlant(Guid.NewGuid(), "Test Plant", location: null, capacityMegaWatts: 100, Start));

        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, scenario);

        var publisher = new RecordingDomainEventPublisher();
        var service = new SimulationTickService(activeSimulation, publisher, NullLogger<SimulationTickService>.Instance);

        provider.Advance(TimeSpan.FromSeconds(1)); // reaches Duration exactly
        await service.ExecuteTickAsync(CancellationToken.None);
        Assert.True(world.IsComplete);

        publisher.Published.Clear();
        provider.Advance(TimeSpan.FromSeconds(1)); // world should no longer tick
        await service.ExecuteTickAsync(CancellationToken.None);

        Assert.Empty(publisher.Published);
    }
}
