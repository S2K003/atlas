using Atlas.SharedKernel;

namespace Atlas.Modules.Incidents;

/// <summary>
/// Severity is always computed, never arbitrarily assigned
/// (docs/DOMAIN_SPEC.md "Incident Model"). Stage 5 only has criticality
/// and affected-entity count to work with — duration, economic impact,
/// and service availability aren't modeled yet, so they aren't factored
/// in. Extending this function is how those get added later; the
/// "always computed, never assigned" contract doesn't change.
/// </summary>
public static class IncidentSeverityCalculator
{
    public static IncidentSeverity Compute(IReadOnlyList<CriticalityScore> affectedEntityCriticalities)
    {
        ArgumentNullException.ThrowIfNull(affectedEntityCriticalities);

        if (affectedEntityCriticalities.Count == 0)
        {
            return IncidentSeverity.Informational;
        }

        var maxCriticality = affectedEntityCriticalities.Max(score => score.Value);
        var affectedCount = affectedEntityCriticalities.Count;

        return (maxCriticality, affectedCount) switch
        {
            ( >= 0.9, >= 2) => IncidentSeverity.Critical,
            ( >= 0.9, _) => IncidentSeverity.High,
            ( >= 0.7, >= 2) => IncidentSeverity.High,
            ( >= 0.7, _) => IncidentSeverity.Medium,
            ( >= 0.4, _) => IncidentSeverity.Low,
            _ => IncidentSeverity.Informational,
        };
    }
}
