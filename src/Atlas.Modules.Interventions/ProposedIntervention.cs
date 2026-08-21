namespace Atlas.Modules.Interventions;

/// <summary>
/// What a proposer (the AI Incident Commander, Stage 10 — or, in
/// principle, a human skipping straight to proposing their own) submits.
/// Deliberately a separate type from <see cref="Intervention"/> itself:
/// this is *input*, with no Id/Status/timestamps — those are the
/// store's job to assign, never the proposer's, the same
/// "severity/status are always computed or store-assigned, never
/// caller-set" discipline <c>Atlas.Modules.Incidents.Incident</c>
/// already follows.
/// </summary>
public sealed record ProposedIntervention(
    string Title,
    string Description,
    string TargetEntityName,
    string Action,
    TimeSpan RelativeDelay,
    string Rationale,
    string ProposedBy,
    Guid? IncidentId = null);
