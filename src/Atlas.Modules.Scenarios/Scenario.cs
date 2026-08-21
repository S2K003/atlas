namespace Atlas.Modules.Scenarios;

/// <summary>
/// docs/DOMAIN_SPEC.md "Scenario Model": Id, Name, Description, Seed,
/// InitialConditions, ScheduledEvents, FailureRules, Duration, Objectives.
///
/// <see cref="FailureRules"/> is a labeled placeholder, not a fake
/// implementation: DOMAIN_SPEC calls for conditional/probabilistic
/// failure injection (as opposed to <see cref="ScheduledEvents"/>'
/// deterministic, time-triggered actions), which is Stage 9's territory
/// (Resilience Lab, chaos-engineering-style failure injection). The field
/// exists now so the model shape matches the spec and nothing has to
/// change when Stage 9 populates it; it's simply empty on every scenario
/// until then.
///
/// <see cref="Objectives"/> is descriptive text for now — nothing
/// downstream can score a scenario against its objectives yet (that
/// needs incident detection, Stage 5, at minimum).
///
/// <see cref="Dependencies"/> (Stage 5) declares the initial dependency
/// graph edges among <see cref="InitialConditions"/>, by entity name —
/// defaults to empty so every scenario written before Stage 5 keeps
/// compiling unchanged.
/// </summary>
public sealed record Scenario(
    Guid Id,
    string Name,
    string Description,
    int Seed,
    IReadOnlyList<EntityInitialCondition> InitialConditions,
    IReadOnlyList<ScheduledEvent> ScheduledEvents,
    IReadOnlyList<string> FailureRules,
    TimeSpan Duration,
    IReadOnlyList<string> Objectives,
    IReadOnlyList<DependencyDefinition> Dependencies = null!)
{
    public IReadOnlyList<DependencyDefinition> Dependencies { get; init; } = Dependencies ?? [];
}

