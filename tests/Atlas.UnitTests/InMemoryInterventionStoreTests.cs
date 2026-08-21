using Atlas.Modules.Interventions;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

/// <summary>Stage 10's <see cref="IInterventionStore"/> — the only place that can move an <see cref="Intervention"/> past <see cref="InterventionStatus.Proposed"/> (ADR-007).</summary>
public class InMemoryInterventionStoreTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static ProposedIntervention Proposal(string targetEntityName = "PowerPlant-01", string action = "BeginRecovery") => new(
        Title: "Begin recovery",
        Description: "Restart the plant.",
        TargetEntityName: targetEntityName,
        Action: action,
        RelativeDelay: TimeSpan.FromSeconds(5),
        Rationale: "It's a single point of failure.",
        ProposedBy: "AI Incident Commander");

    [Fact]
    public async Task ProposeAsync_stores_an_intervention_findable_by_its_returned_Id()
    {
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));

        var intervention = await store.ProposeAsync(Proposal());
        var found = await store.FindByIdAsync(intervention.Id);

        Assert.NotNull(found);
        Assert.Equal(intervention.Id, found.Id);
        Assert.Equal(InterventionStatus.Proposed, found.Status);
    }

    [Fact]
    public async Task FindByIdAsync_returns_null_for_an_unknown_Id()
    {
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));

        Assert.Null(await store.FindByIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ListAllAsync_returns_every_proposed_intervention_newest_first()
    {
        var timeProvider = new ManualTimeProvider(Start);
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), timeProvider);

        var first = await store.ProposeAsync(Proposal("PowerPlant-01"));
        timeProvider.Advance(TimeSpan.FromMinutes(1));
        var second = await store.ProposeAsync(Proposal("PowerPlant-02"));

        var all = await store.ListAllAsync();

        Assert.Equal([second.Id, first.Id], all.Select(i => i.Id));
    }

    [Fact]
    public async Task ApproveAsync_transitions_the_intervention_and_returns_the_updated_state()
    {
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));
        var proposed = await store.ProposeAsync(Proposal());

        var approved = await store.ApproveAsync(proposed.Id, "alice");

        Assert.Equal(InterventionStatus.Approved, approved.Status);
        Assert.Equal("alice", approved.ReviewedBy);
    }

    [Fact]
    public async Task RejectAsync_transitions_the_intervention_and_records_the_reason()
    {
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));
        var proposed = await store.ProposeAsync(Proposal());

        var rejected = await store.RejectAsync(proposed.Id, "alice", "Too risky.");

        Assert.Equal(InterventionStatus.Rejected, rejected.Status);
        Assert.Equal("Too risky.", rejected.RejectionReason);
    }

    [Fact]
    public async Task ApplyAsync_calls_the_live_applier_with_the_intervention_s_own_fields_and_marks_it_Applied()
    {
        var applier = new FakeLiveInterventionApplier();
        var store = new InMemoryInterventionStore(applier, new ManualTimeProvider(Start));
        var proposed = await store.ProposeAsync(Proposal("PowerPlant-01", "BeginRecovery"));
        await store.ApproveAsync(proposed.Id, "alice");

        var applied = await store.ApplyAsync(proposed.Id);

        Assert.Equal(InterventionStatus.Applied, applied.Status);
        Assert.Equal(("PowerPlant-01", "BeginRecovery", TimeSpan.FromSeconds(5)), Assert.Single(applier.Calls));
    }

    [Fact]
    public async Task ApplyAsync_leaves_the_intervention_Approved_not_Applied_when_the_live_applier_throws()
    {
        // A failed live apply (e.g. "no scenario running", an unknown
        // entity) must not silently record the intervention as applied —
        // MarkApplied only runs after Apply succeeds (InMemoryInterventionStore's
        // doc comment / ApplyAsync's own ordering).
        var applier = new FakeLiveInterventionApplier(throwOnApply: new InvalidOperationException("No scenario is currently running."));
        var store = new InMemoryInterventionStore(applier, new ManualTimeProvider(Start));
        var proposed = await store.ProposeAsync(Proposal());
        await store.ApproveAsync(proposed.Id, "alice");

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ApplyAsync(proposed.Id));

        var stillApproved = await store.FindByIdAsync(proposed.Id);
        Assert.Equal(InterventionStatus.Approved, stillApproved!.Status);
    }

    [Fact]
    public async Task ApplyAsync_throws_for_an_intervention_that_was_never_approved()
    {
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));
        var proposed = await store.ProposeAsync(Proposal());

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ApplyAsync(proposed.Id));
    }

    [Fact]
    public async Task ApproveAsync_throws_for_an_unknown_Id()
    {
        var store = new InMemoryInterventionStore(new FakeLiveInterventionApplier(), new ManualTimeProvider(Start));

        await Assert.ThrowsAsync<KeyNotFoundException>(() => store.ApproveAsync(Guid.NewGuid(), "alice"));
    }
}
