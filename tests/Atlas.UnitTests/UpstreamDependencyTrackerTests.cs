using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

/// <summary>
/// Stage 11's shared "how a dependent reacts to its upstream" logic,
/// extracted once <see cref="Hospital"/> needed a second real dependency
/// (docs/DOMAIN_SPEC.md's <c>UpstreamDependencyTracker</c> doc comment
/// has the full reasoning for why a single bool can't express this).
/// </summary>
public class UpstreamDependencyTrackerTests
{
    [Fact]
    public void Empty_is_satisfied()
    {
        Assert.True(UpstreamDependencyTracker.Empty.IsSatisfied);
    }

    [Fact]
    public void One_dependency_failing_makes_it_unsatisfied_and_flips()
    {
        var tracker = UpstreamDependencyTracker.Empty.Record(Guid.NewGuid(), EntityState.Critical, out var flipped);

        Assert.True(flipped);
        Assert.False(tracker.IsSatisfied);
    }

    [Fact]
    public void The_same_dependency_recovering_makes_it_satisfied_again_and_flips()
    {
        var upstreamId = Guid.NewGuid();
        var tracker = UpstreamDependencyTracker.Empty.Record(upstreamId, EntityState.Critical, out _);

        tracker = tracker.Record(upstreamId, EntityState.Healthy, out var flipped);

        Assert.True(flipped);
        Assert.True(tracker.IsSatisfied);
    }

    [Fact]
    public void A_second_dependency_failing_while_the_first_is_already_down_does_not_flip()
    {
        // Already unsatisfied; a second failure changes nothing observable
        // about IsSatisfied — the caller shouldn't react a second time.
        var tracker = UpstreamDependencyTracker.Empty.Record(Guid.NewGuid(), EntityState.Critical, out _);

        tracker = tracker.Record(Guid.NewGuid(), EntityState.Critical, out var flipped);

        Assert.False(flipped);
        Assert.False(tracker.IsSatisfied);
    }

    [Fact]
    public void Recovering_from_only_one_of_two_failed_dependencies_stays_unsatisfied_and_does_not_flip()
    {
        // The exact bug a single bool (every entity's pre-Stage-11 shape)
        // could not have prevented: one of two dependencies recovering
        // must not be mistaken for "fully recovered".
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var tracker = UpstreamDependencyTracker.Empty
            .Record(first, EntityState.Critical, out _)
            .Record(second, EntityState.Critical, out _);

        tracker = tracker.Record(first, EntityState.Healthy, out var flipped);

        Assert.False(flipped);
        Assert.False(tracker.IsSatisfied);
    }

    [Fact]
    public void Recovering_from_the_last_of_several_failed_dependencies_flips_to_satisfied()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var tracker = UpstreamDependencyTracker.Empty
            .Record(first, EntityState.Critical, out _)
            .Record(second, EntityState.Critical, out _)
            .Record(first, EntityState.Healthy, out _);

        tracker = tracker.Record(second, EntityState.Healthy, out var flipped);

        Assert.True(flipped);
        Assert.True(tracker.IsSatisfied);
    }

    [Fact]
    public void Record_never_mutates_the_original_instance()
    {
        // Correctness-critical for Clone()/what-if branching (this
        // type's own doc comment) — if Record mutated in place instead
        // of returning a new instance, a cloned branch and the original
        // would corrupt each other's tracked state.
        var original = UpstreamDependencyTracker.Empty;

        var updated = original.Record(Guid.NewGuid(), EntityState.Critical, out _);

        Assert.True(original.IsSatisfied);
        Assert.False(updated.IsSatisfied);
    }

    [Theory]
    [InlineData(EntityState.Degraded)]
    [InlineData(EntityState.Warning)]
    [InlineData(EntityState.Recovering)]
    public void Intermediate_states_are_neither_a_failure_nor_a_recovery_and_never_flip(EntityState intermediateState)
    {
        // Only Critical/Offline count as "down" and only Healthy counts
        // as "recovered" — an upstream passing through Degraded/Warning/
        // Recovering on its own way somewhere else shouldn't cause this
        // entity to react to an intermediate, not-yet-settled state.
        var tracker = UpstreamDependencyTracker.Empty.Record(Guid.NewGuid(), intermediateState, out var flipped);

        Assert.False(flipped);
        Assert.True(tracker.IsSatisfied);
    }
}
