namespace Atlas.Modules.Simulation;

/// <summary>
/// Applies an approved intervention to the *live*, currently-running
/// world — as opposed to <see cref="WhatIfService"/>, which only ever
/// touches disposable clones. Stage 10's payoff from Stage 8's design:
/// the exact same primitive (<see cref="SimulationWorld.ApplyIntervention"/>)
/// that lets a what-if branch test a hypothetical action is what makes a
/// human-approved intervention real once applied.
///
/// String-typed (<paramref name="action"/> is a string, not
/// <c>Atlas.Modules.Scenarios.ScheduledEventAction</c>) so
/// <c>Atlas.Modules.Interventions</c> — allowed to depend on this module
/// (docs/ARCHITECTURE.md §4: "Interventions | ... | Simulation (to apply
/// effects)") — never needs a reference to <c>Atlas.Modules.Scenarios</c>
/// just to call this. The enum lives and stays entirely inside this
/// module's own assembly.
/// </summary>
public interface ILiveInterventionApplier
{
    /// <summary>Throws <see cref="InvalidOperationException"/> if no scenario is running, or <see cref="ArgumentException"/> if <paramref name="action"/> isn't a recognized action name.</summary>
    public void Apply(string targetEntityName, string action, TimeSpan relativeDelay);
}
