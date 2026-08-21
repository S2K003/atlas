using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Microsoft.Extensions.Logging.Abstractions;

namespace Atlas.UnitTests;

public class ScenarioRunnerTests
{
    [Fact]
    public void Start_materializes_InitialConditions_into_real_entities_and_activates_the_world()
    {
        var activeSimulation = new ActiveSimulation();
        var runner = new ScenarioRunner(activeSimulation, NullLogger<ScenarioRunner>.Instance);
        var scenario = BuiltInScenarios.NormalDay;

        runner.Start(scenario);

        var world = activeSimulation.CurrentWorld;
        Assert.NotNull(world);
        Assert.Same(scenario, activeSimulation.CurrentScenario);
        Assert.Equal(6, world.Entities.Count); // Stage 11: the full city roster, not just the original vertical slice

        var plant = Assert.IsType<PowerPlant>(Assert.Single(world.Entities, e => e.Name == "PowerPlant-01"));
        Assert.Equal(500, plant.CapacityMegaWatts);
        Assert.IsType<PowerGrid>(Assert.Single(world.Entities, e => e.Name == "PowerGrid-01"));
        Assert.IsType<Hospital>(Assert.Single(world.Entities, e => e.Name == "Hospital-01"));
        Assert.IsType<CommsHub>(Assert.Single(world.Entities, e => e.Name == "CommsHub-01"));
        Assert.IsType<TrafficSignal>(Assert.Single(world.Entities, e => e.Name == "TrafficSignal-01"));
        Assert.IsType<PaymentGateway>(Assert.Single(world.Entities, e => e.Name == "PaymentGateway-01"));
    }

    [Fact]
    public void Start_wires_Dependencies_into_the_worlds_DependencyGraph()
    {
        var activeSimulation = new ActiveSimulation();
        var runner = new ScenarioRunner(activeSimulation, NullLogger<ScenarioRunner>.Instance);

        runner.Start(BuiltInScenarios.NormalDay);

        var world = activeSimulation.CurrentWorld!;
        var plant = world.Entities.Single(e => e.Name == "PowerPlant-01");
        var grid = world.Entities.Single(e => e.Name == "PowerGrid-01");
        var hospital = world.Entities.Single(e => e.Name == "Hospital-01");
        var commsHub = world.Entities.Single(e => e.Name == "CommsHub-01");
        var trafficSignal = world.Entities.Single(e => e.Name == "TrafficSignal-01");
        var paymentGateway = world.Entities.Single(e => e.Name == "PaymentGateway-01");

        // PowerGrid depends on PowerPlant; CommsHub, TrafficSignal, and
        // Hospital all depend on PowerGrid; Hospital also depends on
        // CommsHub; PaymentGateway depends on CommsHub, not PowerGrid
        // directly (Atlas.Modules.Scenarios.BuiltInScenarios.CityDependencies).
        // DependencyGraph doesn't promise an edge order, so these compare
        // as sets (Count + Contains) rather than an ordered sequence.
        var gridDependents = world.DependencyGraph.GetDirectDependents(grid.Id);
        Assert.Equal(3, gridDependents.Count);
        Assert.Contains(commsHub.Id, gridDependents);
        Assert.Contains(trafficSignal.Id, gridDependents);
        Assert.Contains(hospital.Id, gridDependents);

        var commsHubDependents = world.DependencyGraph.GetDirectDependents(commsHub.Id);
        Assert.Equal(2, commsHubDependents.Count);
        Assert.Contains(hospital.Id, commsHubDependents);
        Assert.Contains(paymentGateway.Id, commsHubDependents);

        Assert.Equal([grid.Id], world.DependencyGraph.GetDirectDependents(plant.Id));

        // PowerPlant is still a SPOF for Hospital (every path to it runs
        // through the grid) even though Hospital now has two direct
        // dependencies — losing power alone is still enough to take it down.
        Assert.True(world.DependencyGraph.IsSinglePointOfFailureFor(plant.Id, hospital.Id));
    }

    [Fact]
    public void Start_seeds_the_world_deterministically_from_the_scenarios_seed()
    {
        var activeSimulation1 = new ActiveSimulation();
        new ScenarioRunner(activeSimulation1, NullLogger<ScenarioRunner>.Instance).Start(BuiltInScenarios.NormalDay);

        var activeSimulation2 = new ActiveSimulation();
        new ScenarioRunner(activeSimulation2, NullLogger<ScenarioRunner>.Instance).Start(BuiltInScenarios.NormalDay);

        var plant1 = activeSimulation1.CurrentWorld!.Entities.Single(e => e.Name == "PowerPlant-01");
        var plant2 = activeSimulation2.CurrentWorld!.Entities.Single(e => e.Name == "PowerPlant-01");

        // Same scenario (same seed) run twice -> the deterministically
        // generated entity Id must match, per ADR-009.
        Assert.Equal(plant1.Id, plant2.Id);
    }

    [Fact]
    public void Start_throws_for_an_unsupported_entity_type()
    {
        var activeSimulation = new ActiveSimulation();
        var runner = new ScenarioRunner(activeSimulation, NullLogger<ScenarioRunner>.Instance);
        // "Skyscraper" — not TrafficSignal: Stage 11 gave that one a real
        // factory (ScenarioRunner.CreateEntity), so it's no longer a
        // usable stand-in for "an entity type nothing can create".
        var scenario = new Scenario(
            Guid.NewGuid(), "Bad Scenario", "Targets an entity type nothing can create", Seed: 1,
            InitialConditions: [new EntityInitialCondition("Skyscraper", "Skyscraper-01", null, new Dictionary<string, double>())],
            ScheduledEvents: [], FailureRules: [], TimeSpan.FromHours(1), Objectives: []);

        Assert.Throws<NotSupportedException>(() => runner.Start(scenario));
    }

    [Fact]
    public void Start_throws_when_a_Dependency_references_an_unknown_entity_name()
    {
        var activeSimulation = new ActiveSimulation();
        var runner = new ScenarioRunner(activeSimulation, NullLogger<ScenarioRunner>.Instance);
        var scenario = new Scenario(
            Guid.NewGuid(), "Bad Scenario", "Dependency targets an entity that doesn't exist", Seed: 1,
            InitialConditions: [new EntityInitialCondition("PowerPlant", "PowerPlant-01", null, new Dictionary<string, double>())],
            ScheduledEvents: [], FailureRules: [], TimeSpan.FromHours(1), Objectives: [],
            Dependencies: [new DependencyDefinition("does-not-exist", "PowerPlant-01")]);

        Assert.Throws<InvalidOperationException>(() => runner.Start(scenario));
    }
}
