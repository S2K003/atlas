using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

public class SimulationWorldScheduledEventsTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string PlantName = "PowerPlant-01";

    private static Scenario ScenarioWith(IReadOnlyList<ScheduledEvent> scheduledEvents, TimeSpan duration) => new(
        Guid.NewGuid(), "Test", "Test", Seed: 1,
        InitialConditions: [], scheduledEvents, FailureRules: [], duration, Objectives: []);

    private static (SimulationWorld World, ManualTimeProvider Provider, PowerPlant Plant) CreateWorld(IReadOnlyList<ScheduledEvent> scheduledEvents, TimeSpan? duration = null)
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var scenario = ScenarioWith(scheduledEvents, duration ?? TimeSpan.FromHours(1));
        var world = new SimulationWorld(clock, random, scenario);
        var plant = new PowerPlant(Guid.NewGuid(), PlantName, location: null, capacityMegaWatts: 100, Start);
        world.AddEntity(plant);
        return (world, provider, plant);
    }

    [Fact]
    public void A_due_Fail_event_is_applied_before_the_ticks_own_entity_updates()
    {
        var (world, provider, plant) = CreateWorld([new ScheduledEvent(TimeSpan.FromSeconds(1), PlantName, ScheduledEventAction.Fail)]);

        provider.Advance(TimeSpan.FromSeconds(1));
        var events = world.Tick();

        Assert.Equal(EntityState.Critical, plant.Status);
        Assert.Contains(events, e => e is PowerFailureEvent);
        // Once failed, PowerPlant.Tick() itself emits nothing this same tick.
        Assert.DoesNotContain(events, e => e is PowerGeneratedEvent);
    }

    [Fact]
    public void A_not_yet_due_event_is_not_applied()
    {
        var (world, provider, plant) = CreateWorld([new ScheduledEvent(TimeSpan.FromSeconds(10), PlantName, ScheduledEventAction.Fail)]);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();

        Assert.Equal(EntityState.Healthy, plant.Status);
    }

    [Fact]
    public void A_full_fail_recover_sequence_applies_in_order_across_ticks()
    {
        var (world, provider, plant) = CreateWorld(
        [
            new ScheduledEvent(TimeSpan.FromSeconds(1), PlantName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromSeconds(2), PlantName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromSeconds(3), PlantName, ScheduledEventAction.CompleteRecovery),
        ]);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();
        Assert.Equal(EntityState.Critical, plant.Status);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();
        Assert.Equal(EntityState.Recovering, plant.Status);

        provider.Advance(TimeSpan.FromSeconds(1));
        var finalEvents = world.Tick();
        Assert.Equal(EntityState.Healthy, plant.Status);
        Assert.Contains(finalEvents, e => e is PowerRestoredEvent);
    }

    [Fact]
    public void A_scheduled_event_targeting_an_unknown_entity_throws()
    {
        var (world, provider, _) = CreateWorld([new ScheduledEvent(TimeSpan.FromSeconds(1), "does-not-exist", ScheduledEventAction.Fail)]);

        provider.Advance(TimeSpan.FromSeconds(1));

        Assert.Throws<InvalidOperationException>(() => world.Tick());
    }

    [Fact]
    public void IsComplete_is_false_before_Duration_and_true_once_reached()
    {
        var (world, provider, _) = CreateWorld([], duration: TimeSpan.FromSeconds(2));

        Assert.False(world.IsComplete);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();
        Assert.False(world.IsComplete);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();
        Assert.True(world.IsComplete);
    }

    [Fact]
    public void With_no_scenario_IsComplete_is_always_false()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var world = new SimulationWorld(clock, random); // no scenario — Stage 2 compatibility

        provider.Advance(TimeSpan.FromDays(365));
        world.Tick();

        Assert.False(world.IsComplete);
    }
}
