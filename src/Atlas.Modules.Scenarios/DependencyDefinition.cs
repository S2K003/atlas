namespace Atlas.Modules.Scenarios;

/// <summary>
/// Declares that one initial-condition entity depends on another, by
/// name (matching <see cref="EntityInitialCondition.Name"/> — entities
/// don't have Ids yet at scenario-authoring time; those are assigned
/// deterministically when the scenario actually runs, see
/// Modules.Simulation.ScenarioRunner). Interpreted into a real
/// dependency-graph edge when the scenario starts.
/// </summary>
public sealed record DependencyDefinition(string DependentName, string DependsOnName);
