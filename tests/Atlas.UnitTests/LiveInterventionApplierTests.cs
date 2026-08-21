using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

/// <summary>Stage 10's counterpart to <see cref="WhatIfService"/>'s clone-based interventions — this one mutates the real, running world (<see cref="ActiveSimulation"/>) instead of a throwaway branch.</summary>
public class LiveInterventionApplierTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string PlantName = "PowerPlant-01";

    private static (ManualTimeProvider Provider, SimulationWorld World, PowerPlant Plant) CreateFailedWorld()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var scenario = new Scenario(
            Guid.NewGuid(), "Test", "Test", Seed: 1,
            InitialConditions: [], [new ScheduledEvent(TimeSpan.FromSeconds(1), PlantName, ScheduledEventAction.Fail)],
            FailureRules: [], TimeSpan.FromHours(1), Objectives: []);
        var world = new SimulationWorld(clock, random, scenario);

        var plant = new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start);
        world.AddEntity(plant);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick(); // plant fails

        return (provider, world, plant);
    }

    [Fact]
    public void Apply_throws_when_no_scenario_is_currently_running()
    {
        var activeSimulation = new ActiveSimulation(); // Start() never called
        var applier = new LiveInterventionApplier(activeSimulation);

        var ex = Assert.Throws<InvalidOperationException>(() => applier.Apply(PlantName, "BeginRecovery", TimeSpan.Zero));
        Assert.Contains("No scenario is currently running", ex.Message);
    }

    [Fact]
    public void Apply_throws_for_an_unrecognized_action_name()
    {
        var (_, world, _) = CreateFailedWorld();
        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, BuiltInScenarios.NormalDay);
        var applier = new LiveInterventionApplier(activeSimulation);

        var ex = Assert.Throws<ArgumentException>(() => applier.Apply(PlantName, "SelfDestruct", TimeSpan.Zero));
        Assert.Contains("SelfDestruct", ex.Message);
    }

    [Fact]
    public void Apply_schedules_the_action_on_the_live_world_and_a_later_tick_carries_it_out()
    {
        var (provider, world, plant) = CreateFailedWorld();
        var activeSimulation = new ActiveSimulation();
        activeSimulation.Start(world, BuiltInScenarios.NormalDay);
        var applier = new LiveInterventionApplier(activeSimulation);

        applier.Apply(PlantName, "BeginRecovery", TimeSpan.Zero);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();

        Assert.Equal(EntityState.Recovering, plant.Status);
    }
}
