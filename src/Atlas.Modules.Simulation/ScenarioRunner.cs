using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Microsoft.Extensions.Logging;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Turns a <see cref="Scenario"/> into a running <see cref="SimulationWorld"/>
/// and hands it to <see cref="ActiveSimulation"/>. The only place that
/// interprets <see cref="EntityInitialCondition"/>'s generic
/// (EntityType, Parameters) shape into an actual concrete entity, and
/// <see cref="DependencyDefinition"/>'s name-based edges into real
/// dependency-graph edges — that interpretation belongs here, not in
/// Modules.Scenarios, per EntityInitialCondition's doc comment.
/// </summary>
public sealed class ScenarioRunner(ActiveSimulation activeSimulation, ILogger<ScenarioRunner> logger)
{
    public void Start(Scenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var clock = new SimulationClock();
        var random = new DeterministicRandom(scenario.Seed);
        var world = new SimulationWorld(clock, random, scenario);

        var entitiesByName = new Dictionary<string, ISimulatedEntity>(StringComparer.Ordinal);
        foreach (var condition in scenario.InitialConditions)
        {
            var entity = CreateEntity(condition, random, world.Clock.UtcNow);
            world.AddEntity(entity);
            entitiesByName[condition.Name] = entity;
        }

        foreach (var dependency in scenario.Dependencies)
        {
            var dependent = ResolveEntity(entitiesByName, dependency.DependentName);
            var dependsOn = ResolveEntity(entitiesByName, dependency.DependsOnName);
            world.DependencyGraph.AddDependency(dependent.Id, dependsOn.Id);
        }

        activeSimulation.Start(world, scenario);
        logger.LogInformation(
            "Started scenario {ScenarioName} ({ScenarioId}), seed {Seed}, {EntityCount} entities, {DependencyCount} dependencies, {ScheduledEventCount} scheduled events",
            scenario.Name, scenario.Id, scenario.Seed, scenario.InitialConditions.Count, scenario.Dependencies.Count, scenario.ScheduledEvents.Count);
    }

    private static ISimulatedEntity ResolveEntity(Dictionary<string, ISimulatedEntity> entitiesByName, string name) =>
        entitiesByName.TryGetValue(name, out var entity)
            ? entity
            : throw new InvalidOperationException($"Dependency references unknown entity '{name}'.");

    // Small registry-by-switch — once entity types outgrow a handful,
    // this becomes a Dictionary<string, Func<...>> registry instead. Six
    // types (Stage 11 added TrafficSignal/CommsHub/PaymentGateway to the
    // original three) is still within "a handful" (CLAUDE.md rule 3).
    private static ISimulatedEntity CreateEntity(EntityInitialCondition condition, IDeterministicRandom random, DateTimeOffset now) => condition.EntityType switch
    {
        PowerPlant.EntityType => new PowerPlant(
            random.NextGuid(), // deterministic, from the scenario's seed — not Guid.NewGuid() (ADR-009)
            condition.Name,
            condition.Location,
            condition.Parameters.GetValueOrDefault("CapacityMegaWatts", 100),
            now),
        PowerGrid.EntityType => new PowerGrid(
            random.NextGuid(),
            condition.Name,
            condition.Location,
            condition.Parameters.GetValueOrDefault("CapacityMegaWatts", 500),
            now),
        Hospital.EntityType => new Hospital(random.NextGuid(), condition.Name, condition.Location, now),
        TrafficSignal.EntityType => new TrafficSignal(random.NextGuid(), condition.Name, condition.Location, now),
        CommsHub.EntityType => new CommsHub(random.NextGuid(), condition.Name, condition.Location, now),
        PaymentGateway.EntityType => new PaymentGateway(random.NextGuid(), condition.Name, condition.Location, now),
        _ => throw new NotSupportedException($"No entity factory registered for entity type '{condition.EntityType}'."),
    };
}
