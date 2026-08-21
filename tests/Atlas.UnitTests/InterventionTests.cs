using Atlas.Modules.Interventions;

namespace Atlas.UnitTests;

/// <summary>Stage 10's intervention lifecycle state machine (docs/DOMAIN_SPEC.md "Intervention Model", scoped per <see cref="InterventionStatus"/>'s doc comment).</summary>
public class InterventionTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ProposedIntervention Proposal() => new(
        Title: "Begin recovery on PowerPlant-01",
        Description: "Restart the plant's generation.",
        TargetEntityName: "PowerPlant-01",
        Action: "BeginRecovery",
        RelativeDelay: TimeSpan.Zero,
        Rationale: "It's the single point of failure for the whole grid.",
        ProposedBy: "AI Incident Commander");

    [Fact]
    public void A_new_intervention_starts_in_Proposed_status()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);

        Assert.Equal(InterventionStatus.Proposed, intervention.Status);
        Assert.Null(intervention.ReviewedAt);
        Assert.Null(intervention.AppliedAt);
    }

    [Fact]
    public void Constructing_with_a_blank_title_throws()
    {
        var blankTitleProposal = Proposal() with { Title = "   " };

        Assert.Throws<ArgumentException>(() => new Intervention(Guid.NewGuid(), blankTitleProposal, Now));
    }

    [Fact]
    public void Approve_moves_a_Proposed_intervention_to_Approved_and_stamps_the_reviewer()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);
        var reviewedAt = Now.AddMinutes(5);

        intervention.Approve("alice", reviewedAt);

        Assert.Equal(InterventionStatus.Approved, intervention.Status);
        Assert.Equal("alice", intervention.ReviewedBy);
        Assert.Equal(reviewedAt, intervention.ReviewedAt);
    }

    [Fact]
    public void Reject_moves_a_Proposed_intervention_to_Rejected_and_records_the_reason()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);

        intervention.Reject("alice", "Too risky during peak hours.", Now.AddMinutes(5));

        Assert.Equal(InterventionStatus.Rejected, intervention.Status);
        Assert.Equal("Too risky during peak hours.", intervention.RejectionReason);
    }

    [Fact]
    public void MarkApplied_moves_an_Approved_intervention_to_Applied_and_stamps_the_time()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);
        intervention.Approve("alice", Now.AddMinutes(5));
        var appliedAt = Now.AddMinutes(6);

        intervention.MarkApplied(appliedAt);

        Assert.Equal(InterventionStatus.Applied, intervention.Status);
        Assert.Equal(appliedAt, intervention.AppliedAt);
    }

    [Theory]
    [InlineData(InterventionStatus.Approved)]
    [InlineData(InterventionStatus.Rejected)]
    [InlineData(InterventionStatus.Applied)]
    public void Approve_throws_once_the_intervention_has_left_Proposed(InterventionStatus terminalStatus)
    {
        var intervention = ReachStatus(terminalStatus);

        Assert.Throws<InvalidOperationException>(() => intervention.Approve("alice", Now));
    }

    [Fact]
    public void Reject_throws_for_an_already_approved_intervention()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);
        intervention.Approve("alice", Now.AddMinutes(5));

        Assert.Throws<InvalidOperationException>(() => intervention.Reject("alice", "too late", Now));
    }

    [Fact]
    public void MarkApplied_throws_for_an_intervention_that_was_never_approved()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);

        Assert.Throws<InvalidOperationException>(() => intervention.MarkApplied(Now));
    }

    [Fact]
    public void MarkApplied_throws_for_a_rejected_intervention()
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);
        intervention.Reject("alice", "no", Now.AddMinutes(5));

        Assert.Throws<InvalidOperationException>(() => intervention.MarkApplied(Now));
    }

    private static Intervention ReachStatus(InterventionStatus status)
    {
        var intervention = new Intervention(Guid.NewGuid(), Proposal(), Now);

        switch (status)
        {
            case InterventionStatus.Approved:
                intervention.Approve("alice", Now.AddMinutes(1));
                break;
            case InterventionStatus.Rejected:
                intervention.Reject("alice", "no", Now.AddMinutes(1));
                break;
            case InterventionStatus.Applied:
                intervention.Approve("alice", Now.AddMinutes(1));
                intervention.MarkApplied(Now.AddMinutes(2));
                break;
        }

        return intervention;
    }
}
