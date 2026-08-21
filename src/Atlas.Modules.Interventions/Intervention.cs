namespace Atlas.Modules.Interventions;

/// <summary>
/// docs/DOMAIN_SPEC.md "Intervention Model", scoped to what Stage 10
/// actually produces — see <see cref="InterventionStatus"/>'s doc
/// comment for exactly which lifecycle states. A mutable class, not a
/// record, matching <c>Atlas.Modules.Incidents.Incident</c>'s reasoning:
/// this has a real lifecycle, not just a data snapshot.
/// </summary>
public sealed class Intervention
{
    public Intervention(Guid id, ProposedIntervention proposal, DateTimeOffset proposedAt)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        if (string.IsNullOrWhiteSpace(proposal.Title))
        {
            throw new ArgumentException("Intervention title must not be empty.", nameof(proposal));
        }

        Id = id;
        IncidentId = proposal.IncidentId;
        Title = proposal.Title;
        Description = proposal.Description;
        TargetEntityName = proposal.TargetEntityName;
        Action = proposal.Action;
        RelativeDelay = proposal.RelativeDelay;
        Rationale = proposal.Rationale;
        ProposedBy = proposal.ProposedBy;
        ProposedAt = proposedAt;
        Status = InterventionStatus.Proposed;
    }

    public Guid Id { get; }

    public Guid? IncidentId { get; }

    public string Title { get; }

    public string Description { get; }

    public string TargetEntityName { get; }

    public string Action { get; }

    public TimeSpan RelativeDelay { get; }

    /// <summary>Why the proposer (the AI, per ARCHITECTURE.md §10's structured-output contract) thinks this is worth doing — never blank; a proposal with no rationale isn't reviewable.</summary>
    public string Rationale { get; }

    /// <summary>Free text, e.g. "AI Incident Commander" or a human's name — not a real identity system yet (Stage 13's RBAC territory).</summary>
    public string ProposedBy { get; }

    public InterventionStatus Status { get; private set; }

    public DateTimeOffset ProposedAt { get; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ReviewedBy { get; private set; }

    /// <summary>Set only when <see cref="Status"/> is <see cref="InterventionStatus.Rejected"/>.</summary>
    public string? RejectionReason { get; private set; }

    public DateTimeOffset? AppliedAt { get; private set; }

    public void Approve(string reviewedBy, DateTimeOffset now)
    {
        RequireStatus(InterventionStatus.Proposed, nameof(Approve));
        Status = InterventionStatus.Approved;
        ReviewedBy = reviewedBy;
        ReviewedAt = now;
    }

    public void Reject(string reviewedBy, string reason, DateTimeOffset now)
    {
        RequireStatus(InterventionStatus.Proposed, nameof(Reject));
        Status = InterventionStatus.Rejected;
        ReviewedBy = reviewedBy;
        ReviewedAt = now;
        RejectionReason = reason;
    }

    public void MarkApplied(DateTimeOffset now)
    {
        RequireStatus(InterventionStatus.Approved, nameof(MarkApplied));
        Status = InterventionStatus.Applied;
        AppliedAt = now;
    }

    private void RequireStatus(InterventionStatus required, string operation)
    {
        if (Status != required)
        {
            throw new InvalidOperationException($"Cannot {operation} an intervention in status {Status} (expected {required}).");
        }
    }
}
