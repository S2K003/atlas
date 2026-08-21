namespace Atlas.Modules.Interventions;

/// <summary>
/// docs/DOMAIN_SPEC.md's full lifecycle is `Proposed → Simulated →
/// Reviewed → Approved → Applied → Measured → Completed`, or
/// `Rejected`/`Failed`. Stage 10 only ever produces four of those —
/// <see cref="Proposed"/>, <see cref="Approved"/>, <see cref="Rejected"/>,
/// <see cref="Applied"/> — the same "model the states DOMAIN_SPEC
/// describes but only populate the ones this stage's actual workflow
/// produces" scoping <c>Atlas.Modules.Incidents.IncidentStatus</c>
/// already used for its own lifecycle in Stage 5. `Simulated` is
/// implicit (evaluating a proposal is the <c>EvaluateIntervention</c>
/// tool, which doesn't change status); `Reviewed`/`Measured`/`Completed`
/// need capabilities (a distinct review step, outcome tracking) later
/// stages would have to build.
/// </summary>
public enum InterventionStatus
{
    Proposed,
    Approved,
    Rejected,
    Applied,
}
