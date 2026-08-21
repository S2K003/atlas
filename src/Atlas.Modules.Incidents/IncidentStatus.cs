namespace Atlas.Modules.Incidents;

/// <summary>
/// docs/DOMAIN_SPEC.md "Incident Model". Stage 5 only ever produces
/// <see cref="Detected"/> and <see cref="Resolved"/> — the intermediate
/// workflow states exist here because DOMAIN_SPEC defines the full
/// lifecycle, but nothing sets Investigating/Mitigating/Monitoring or
/// Closed yet. Those need the interventions/AI-analysis workflow
/// (Stage 8-10) that would actually drive them.
/// </summary>
public enum IncidentStatus
{
    Detected,
    Investigating,
    Mitigating,
    Monitoring,
    Resolved,
    Closed,
}
