namespace Atlas.Modules.Incidents;

/// <summary>docs/DOMAIN_SPEC.md "Incident Model" — always computed (see <see cref="IncidentSeverityCalculator"/>), never assigned directly.</summary>
public enum IncidentSeverity
{
    Informational,
    Low,
    Medium,
    High,
    Critical,
}
