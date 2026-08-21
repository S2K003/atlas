namespace Atlas.Modules.AI;

/// <summary>
/// docs/ARCHITECTURE.md §10's structured-output contract, verbatim.
/// Requested from the model as JSON-schema-constrained output (not
/// parsed out of free text) and validated on the way in — a response
/// that doesn't parse into this shape is a failed call to retry, never
/// silently coerced or partially accepted. <see cref="Confidence"/> is
/// the model's own self-reported 0-1 estimate — a real (if soft) signal
/// worth surfacing to a human reviewer, not a number this code computes
/// itself.
/// </summary>
public sealed record IncidentAnalysis(
    string Summary,
    string LikelyRootCause,
    IReadOnlyList<string> Evidence,
    IReadOnlyList<string> RecommendedActions,
    string PredictedImpact,
    IReadOnlyList<string> Risks,
    double Confidence,
    IReadOnlyList<string> Assumptions);
