using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using BenchmarkDotNet.Attributes;

namespace Atlas.PerformanceTests;

/// <summary>
/// Benchmarks <see cref="SimulationWorld.Tick"/> — the method the live
/// tick loop (Atlas.Api's SimulationTickService) calls once per real
/// second for as long as a scenario is running, so its steady-state cost
/// and allocation rate directly bound how many worlds this host process
/// could run concurrently. Built to mirror NOVA's actual six-entity city
/// (<c>Atlas.Modules.Scenarios.BuiltInScenarios.CityEntities</c>/
/// <c>CityDependencies</c>) rather than a synthetic entity count — Stage
/// 13 is asking "is *this* city's tick fast enough", not benchmarking a
/// hypothetical load the product doesn't have (CLAUDE.md's "don't
/// silently over-engineer").
/// </summary>
[MemoryDiagnoser]
public class SimulationTickBenchmarks
{
    private SimulationWorld _healthyWorld = null!;
    private SimulationWorld _cascadingWorld = null!;

    /// <summary>
    /// Built once for the whole benchmark run, not per invocation: a
    /// scenario with nothing scheduled to fail never changes any
    /// entity's state, so every repeated <see cref="Tick"/> call costs
    /// the same as the first — no reset needed between invocations.
    /// </summary>
    [GlobalSetup(Target = nameof(Tick_SteadyStateHealthyCity))]
    public void SetUpHealthyCity() => _healthyWorld = BuildCity(scheduleFailureAt: null);

    /// <summary>
    /// Rebuilt fresh before every invocation: unlike the steady-state
    /// case, the plant here fails partway through and cascades across
    /// the whole city, so reusing one world across invocations would
    /// only measure the first invocation honestly — every one after it
    /// would start from an already-fully-cascaded, unchanging world.
    /// </summary>
    [IterationSetup(Target = nameof(Tick_ThroughFullCascade))]
    public void SetUpCascadingCity() => _cascadingWorld = BuildCity(scheduleFailureAt: TimeSpan.FromSeconds(2));

    [Benchmark(Baseline = true, Description = "Tick() on a healthy 6-entity city, nothing changing")]
    public int Tick_SteadyStateHealthyCity() => _healthyWorld.Tick().Count;

    /// <summary>
    /// OperationsPerInvoke=6: the plant fails on tick 2, and — one hop
    /// per tick, by design (see <see cref="SimulationWorld"/>'s own doc
    /// comment) — takes 4 more ticks to fully settle across the
    /// grid → {comms, traffic, hospital} → payments chain. Six ticks
    /// covers that whole burst exactly once per invocation, so the
    /// reported per-op time is the real average cost of a tick *during*
    /// an active cascade, not diluted by idle ticks on either side of it.
    /// </summary>
    [Benchmark(OperationsPerInvoke = 6, Description = "Tick() through a plant failure cascading across the full city")]
    public int Tick_ThroughFullCascade()
    {
        var eventsProduced = 0;
        for (var i = 0; i < 6; i++)
        {
            eventsProduced += _cascadingWorld.Tick().Count;
        }

        return eventsProduced;
    }

    /// <summary>
    /// Builds the same topology as <c>BuiltInScenarios.CityEntities</c>/
    /// <c>CityDependencies</c> directly against the entity types, rather
    /// than through <see cref="ScenarioRunner"/> — this project can't
    /// take a runtime dependency on Atlas.Api/Atlas.Modules.Incidents
    /// just to reach a running <c>ActiveSimulation</c>, and doesn't need
    /// to: <see cref="SimulationWorld"/> and the entity constructors are
    /// public precisely so callers like this can build a world directly.
    /// </summary>
    private static SimulationWorld BuildCity(TimeSpan? scheduleFailureAt)
    {
        const int seed = 1002; // BuiltInScenarios.PowerGridFailure's own seed — same deterministic run every benchmark invocation.
        const string plantName = "PowerPlant-01";

        var scheduledEvents = scheduleFailureAt is { } delay
            ? (IReadOnlyList<ScheduledEvent>)[new ScheduledEvent(delay, plantName, ScheduledEventAction.Fail)]
            : [];

        var scenario = new Scenario(
            Id: Guid.NewGuid(),
            Name: "Benchmark city",
            Description: "Atlas.PerformanceTests' own copy of BuiltInScenarios' city, not registered in the real catalog.",
            Seed: seed,
            InitialConditions: [],
            ScheduledEvents: scheduledEvents,
            FailureRules: [],
            Duration: TimeSpan.FromHours(2),
            Objectives: []);

        var clock = new FixedStepSimulationClock(DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1));
        var random = new DeterministicRandom(seed);
        var world = new SimulationWorld(clock, random, scenario);
        var now = world.Clock.UtcNow;

        var plant = new PowerPlant(random.NextGuid(), plantName, new GeoLocation(0, 0), 500, now);
        var grid = new PowerGrid(random.NextGuid(), "PowerGrid-01", new GeoLocation(0.01, 0.01), 500, now);
        var comms = new CommsHub(random.NextGuid(), "CommsHub-01", new GeoLocation(0.015, 0.015), now);
        var traffic = new TrafficSignal(random.NextGuid(), "TrafficSignal-01", new GeoLocation(0.015, 0.005), now);
        var hospital = new Hospital(random.NextGuid(), "Hospital-01", new GeoLocation(0.02, 0.02), now);
        var payments = new PaymentGateway(random.NextGuid(), "PaymentGateway-01", new GeoLocation(0.025, 0.025), now);

        world.AddEntity(plant);
        world.AddEntity(grid);
        world.AddEntity(comms);
        world.AddEntity(traffic);
        world.AddEntity(hospital);
        world.AddEntity(payments);

        // Mirrors BuiltInScenarios.CityDependencies exactly (docs/ARCHITECTURE.md §17).
        world.DependencyGraph.AddDependency(grid.Id, plant.Id);
        world.DependencyGraph.AddDependency(comms.Id, grid.Id);
        world.DependencyGraph.AddDependency(traffic.Id, grid.Id);
        world.DependencyGraph.AddDependency(hospital.Id, grid.Id);
        world.DependencyGraph.AddDependency(hospital.Id, comms.Id);
        world.DependencyGraph.AddDependency(payments.Id, comms.Id);

        return world;
    }
}
