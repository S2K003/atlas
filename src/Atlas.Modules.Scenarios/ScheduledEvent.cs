namespace Atlas.Modules.Scenarios;

/// <summary>What a scheduled event does to its target entity once it fires. Deliberately the same three verbs PowerPlant's lifecycle already has (docs/ARCHITECTURE.md §9's tick algorithm step 1) — not every entity type will support every action, and that's fine; Modules.Simulation decides what a given entity type can actually do when it applies one of these.</summary>
public enum ScheduledEventAction
{
    Fail,
    BeginRecovery,
    CompleteRecovery,
}

/// <summary>
/// A pre-planned, deterministic action a scenario applies at a fixed
/// point in simulated time — docs/ARCHITECTURE.md §9's tick algorithm
/// step 1 ("apply any ScheduledEvents due this tick"), skipped in Stage 2
/// because nothing produced them yet. <see cref="OccursAfter"/> is
/// relative to scenario start, not an absolute timestamp — a scenario
/// shouldn't have to know or care *when* it happens to be run.
///
/// Targets an entity by <see cref="TargetEntityName"/>, not by Id —
/// scenario authors write scenarios before any entity Id exists (Ids are
/// assigned deterministically from the scenario's seed when it runs, see
/// Modules.Simulation.ScenarioRunner).
/// </summary>
public sealed record ScheduledEvent(TimeSpan OccursAfter, string TargetEntityName, ScheduledEventAction Action);
