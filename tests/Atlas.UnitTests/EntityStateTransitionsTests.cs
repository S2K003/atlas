using Atlas.SharedKernel;

namespace Atlas.UnitTests;

public class EntityStateTransitionsTests
{
    [Theory]
    // Worsening: any state may jump straight to any strictly worse state.
    [InlineData(EntityState.Healthy, EntityState.Degraded, true)]
    [InlineData(EntityState.Healthy, EntityState.Warning, true)]
    [InlineData(EntityState.Healthy, EntityState.Critical, true)]
    [InlineData(EntityState.Healthy, EntityState.Offline, true)]
    [InlineData(EntityState.Degraded, EntityState.Critical, true)]
    [InlineData(EntityState.Warning, EntityState.Offline, true)]
    // Improvement without Recovering is invalid.
    [InlineData(EntityState.Critical, EntityState.Degraded, false)]
    [InlineData(EntityState.Offline, EntityState.Warning, false)]
    [InlineData(EntityState.Degraded, EntityState.Healthy, false)]
    // Same-state is never a valid transition.
    [InlineData(EntityState.Healthy, EntityState.Healthy, false)]
    [InlineData(EntityState.Critical, EntityState.Critical, false)]
    // Entering Recovering requires something to recover from.
    [InlineData(EntityState.Degraded, EntityState.Recovering, true)]
    [InlineData(EntityState.Offline, EntityState.Recovering, true)]
    [InlineData(EntityState.Healthy, EntityState.Recovering, false)]
    // Leaving Recovering: success (-> Healthy) or relapse (-> any bad state).
    [InlineData(EntityState.Recovering, EntityState.Healthy, true)]
    [InlineData(EntityState.Recovering, EntityState.Critical, true)]
    [InlineData(EntityState.Recovering, EntityState.Recovering, false)]
    public void IsValid_matches_the_documented_transition_rules(EntityState from, EntityState to, bool expected)
    {
        Assert.Equal(expected, EntityStateTransitions.IsValid(from, to));
    }
}
