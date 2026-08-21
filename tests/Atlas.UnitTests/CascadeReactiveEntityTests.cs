using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

public class CascadeReactiveEntityTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid UpstreamId = Guid.NewGuid();

    public static TheoryData<ICascadeReactive> ReactiveEntities => new()
    {
        new PowerGrid(Guid.NewGuid(), "Grid", null, 500, Now),
        new Hospital(Guid.NewGuid(), "Hospital", null, Now),
    };

    [Theory]
    [MemberData(nameof(ReactiveEntities))]
    public void Reacts_to_an_upstream_failure_by_going_Critical(ICascadeReactive reactive)
    {
        ArgumentNullException.ThrowIfNull(reactive);
        var entity = (ISimulatedEntity)reactive;
        var random = new DeterministicRandom(seed: 1);

        var events = reactive.ReactToUpstreamChange(UpstreamId, EntityState.Critical, random, Now);

        Assert.Equal(EntityState.Critical, entity.Status);
        Assert.Equal(0, entity.Health);
        var stateChanged = Assert.IsType<EntityStateChangedEvent>(Assert.Single(events));
        Assert.Equal(EntityState.Healthy, stateChanged.PreviousState);
        Assert.Equal(EntityState.Critical, stateChanged.NewState);
    }

    [Theory]
    [MemberData(nameof(ReactiveEntities))]
    public void A_second_failure_signal_while_already_critical_produces_no_further_events(ICascadeReactive reactive)
    {
        ArgumentNullException.ThrowIfNull(reactive);
        var random = new DeterministicRandom(seed: 1);
        reactive.ReactToUpstreamChange(UpstreamId, EntityState.Critical, random, Now);

        var events = reactive.ReactToUpstreamChange(UpstreamId, EntityState.Offline, random, Now);

        Assert.Empty(events);
    }

    [Theory]
    [MemberData(nameof(ReactiveEntities))]
    public void Reacts_to_upstream_recovery_by_passing_through_Recovering_to_Healthy(ICascadeReactive reactive)
    {
        ArgumentNullException.ThrowIfNull(reactive);
        var entity = (ISimulatedEntity)reactive;
        var random = new DeterministicRandom(seed: 1);
        reactive.ReactToUpstreamChange(UpstreamId, EntityState.Critical, random, Now);

        var events = reactive.ReactToUpstreamChange(UpstreamId, EntityState.Healthy, random, Now);

        Assert.Equal(EntityState.Healthy, entity.Status);
        Assert.Equal(1, entity.Health);
        Assert.Equal(2, events.Count);
        var first = Assert.IsType<EntityStateChangedEvent>(events[0]);
        var second = Assert.IsType<EntityStateChangedEvent>(events[1]);
        Assert.Equal(EntityState.Recovering, first.NewState);
        Assert.Equal(EntityState.Recovering, second.PreviousState);
        Assert.Equal(EntityState.Healthy, second.NewState);
    }

    [Theory]
    [MemberData(nameof(ReactiveEntities))]
    public void An_upstream_signal_that_isnt_failure_or_recovery_is_ignored_while_healthy(ICascadeReactive reactive)
    {
        ArgumentNullException.ThrowIfNull(reactive);
        var entity = (ISimulatedEntity)reactive;
        var random = new DeterministicRandom(seed: 1);

        var events = reactive.ReactToUpstreamChange(UpstreamId, EntityState.Degraded, random, Now);

        Assert.Empty(events);
        Assert.Equal(EntityState.Healthy, entity.Status);
    }
}
