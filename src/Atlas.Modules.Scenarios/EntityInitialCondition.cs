using Atlas.SharedKernel;

namespace Atlas.Modules.Scenarios;

/// <summary>
/// Describes one entity a scenario starts with — pure data, deliberately
/// with no knowledge of any concrete entity type (e.g. PowerPlant). That
/// stays in Modules.Simulation, which is the module allowed to depend on
/// Scenarios (docs/ARCHITECTURE.md §4's bounded-context table: "Simulation
/// | ... | Scenarios (initial conditions)"), not the other way around —
/// Scenarios never references Simulation's concrete entity classes.
///
/// <paramref name="Parameters"/> is a generic numeric bag
/// (e.g. <c>{"CapacityMegaWatts": 500}</c>) rather than a typed property
/// per entity kind — the alternative (a subtype per entity type) would
/// force this module to know about every concrete entity type that will
/// ever exist. Revisit once the string-keyed bag genuinely gets in the
/// way, not before (CLAUDE.md rule 3).
/// </summary>
public sealed record EntityInitialCondition(
    string EntityType,
    string Name,
    GeoLocation? Location,
    IReadOnlyDictionary<string, double> Parameters);
