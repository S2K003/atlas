using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

/// <summary>
/// Stage 11's three new entity types (docs/DOMAIN_SPEC.md Transport/
/// Communications/Commerce) plus Hospital's upgrade to a genuine
/// multi-dependency entity — exercised directly (no full
/// <see cref="Atlas.Modules.Simulation.SimulationWorld"/> tick loop
/// needed for these; <c>SimulationWorldCascadeTests</c> already covers
/// the tick-by-tick propagation mechanics end to end).
/// </summary>
public class CityEntitiesTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Hospital_goes_Critical_when_either_PowerGrid_or_CommsHub_fails()
    {
        var hospital = new Hospital(Guid.NewGuid(), "Hospital-01", null, Now);
        var random = new DeterministicRandom(seed: 1);
        var powerGridId = Guid.NewGuid();

        var events = hospital.ReactToUpstreamChange(powerGridId, EntityState.Critical, random, Now);

        Assert.Equal(EntityState.Critical, hospital.Status);
        Assert.IsType<EntityStateChangedEvent>(Assert.Single(events));
    }

    [Fact]
    public void Hospital_stays_Critical_while_only_one_of_two_failed_dependencies_has_recovered()
    {
        var hospital = new Hospital(Guid.NewGuid(), "Hospital-01", null, Now);
        var random = new DeterministicRandom(seed: 1);
        var powerGridId = Guid.NewGuid();
        var commsHubId = Guid.NewGuid();
        hospital.ReactToUpstreamChange(powerGridId, EntityState.Critical, random, Now);
        hospital.ReactToUpstreamChange(commsHubId, EntityState.Critical, random, Now);

        // Power comes back, but comms is still down — this is exactly
        // the case a single "_hasPower" bool (Hospital's pre-Stage-11
        // shape) could not have gotten right.
        var events = hospital.ReactToUpstreamChange(powerGridId, EntityState.Healthy, random, Now);

        Assert.Empty(events);
        Assert.Equal(EntityState.Critical, hospital.Status);
    }

    [Fact]
    public void Hospital_recovers_only_once_both_PowerGrid_and_CommsHub_are_back()
    {
        var hospital = new Hospital(Guid.NewGuid(), "Hospital-01", null, Now);
        var random = new DeterministicRandom(seed: 1);
        var powerGridId = Guid.NewGuid();
        var commsHubId = Guid.NewGuid();
        hospital.ReactToUpstreamChange(powerGridId, EntityState.Critical, random, Now);
        hospital.ReactToUpstreamChange(commsHubId, EntityState.Critical, random, Now);
        hospital.ReactToUpstreamChange(powerGridId, EntityState.Healthy, random, Now);

        var events = hospital.ReactToUpstreamChange(commsHubId, EntityState.Healthy, random, Now);

        Assert.Equal(2, events.Count); // Recovering, then Healthy
        Assert.Equal(EntityState.Healthy, hospital.Status);
        Assert.Equal(1.0, hospital.Health);
    }

    [Fact]
    public void CommsHub_reacts_to_its_PowerGrid_dependency_like_every_other_dependent()
    {
        var commsHub = new CommsHub(Guid.NewGuid(), "CommsHub-01", null, Now);
        var random = new DeterministicRandom(seed: 1);

        var events = commsHub.ReactToUpstreamChange(Guid.NewGuid(), EntityState.Critical, random, Now);

        Assert.Equal(EntityState.Critical, commsHub.Status);
        Assert.IsType<EntityStateChangedEvent>(Assert.Single(events));
    }

    [Fact]
    public void CommsHub_Fail_emits_NetworkFailureEvent_and_the_generic_state_change()
    {
        var commsHub = new CommsHub(Guid.NewGuid(), "CommsHub-01", null, Now);
        var random = new DeterministicRandom(seed: 1);

        var events = commsHub.Fail(random, Now);

        Assert.Equal(EntityState.Critical, commsHub.Status);
        var networkFailure = Assert.IsType<NetworkFailureEvent>(events[0]);
        Assert.Equal(commsHub.Id, networkFailure.CommsHubId);
        Assert.IsType<EntityStateChangedEvent>(events[1]);
    }

    [Fact]
    public void CommsHub_Fail_is_a_no_op_when_already_Critical()
    {
        // The exact scenario Stage 11 added the IFailable guards for: a
        // direct Fail() call reaching an entity already down from a real
        // cascade (or a prior direct Fail) must not throw
        // InvalidEntityStateTransitionException.
        var commsHub = new CommsHub(Guid.NewGuid(), "CommsHub-01", null, Now);
        var random = new DeterministicRandom(seed: 1);
        commsHub.ReactToUpstreamChange(Guid.NewGuid(), EntityState.Critical, random, Now); // cascaded down already

        var events = commsHub.Fail(random, Now);

        Assert.Empty(events);
        Assert.Equal(EntityState.Critical, commsHub.Status);
    }

    [Fact]
    public void CommsHub_full_direct_recovery_cycle_reaches_Healthy()
    {
        var commsHub = new CommsHub(Guid.NewGuid(), "CommsHub-01", null, Now);
        var random = new DeterministicRandom(seed: 1);
        commsHub.Fail(random, Now);

        commsHub.BeginRecovery(random, Now);
        Assert.Equal(EntityState.Recovering, commsHub.Status);

        commsHub.CompleteRecovery(random, Now);
        Assert.Equal(EntityState.Healthy, commsHub.Status);
        Assert.Equal(1.0, commsHub.Health);
    }

    [Fact]
    public void TrafficSignal_can_be_failed_directly_without_any_upstream_involved()
    {
        var signal = new TrafficSignal(Guid.NewGuid(), "TrafficSignal-01", null, Now);
        var random = new DeterministicRandom(seed: 1);

        var events = signal.Fail(random, Now);

        Assert.Equal(EntityState.Critical, signal.Status);
        Assert.IsType<EntityStateChangedEvent>(Assert.Single(events));
    }

    [Fact]
    public void TrafficSignal_also_reacts_to_its_PowerGrid_dependency()
    {
        var signal = new TrafficSignal(Guid.NewGuid(), "TrafficSignal-01", null, Now);
        var random = new DeterministicRandom(seed: 1);

        signal.ReactToUpstreamChange(Guid.NewGuid(), EntityState.Critical, random, Now);

        Assert.Equal(EntityState.Critical, signal.Status);
    }

    [Fact]
    public void PaymentGateway_reacts_to_CommsHub_not_PowerGrid_directly()
    {
        // PaymentGateway -> CommsHub -> PowerGrid -> PowerPlant: a real
        // three-hop chain (this entity's own doc comment) — it only ever
        // hears from whichever upstream Id SimulationWorld's dependency
        // graph actually wires it to, which is CommsHub, not PowerGrid.
        var gateway = new PaymentGateway(Guid.NewGuid(), "PaymentGateway-01", null, Now);
        var random = new DeterministicRandom(seed: 1);

        var events = gateway.ReactToUpstreamChange(Guid.NewGuid(), EntityState.Critical, random, Now);

        Assert.Equal(EntityState.Critical, gateway.Status);
        Assert.NotEmpty(events);
    }

    [Fact]
    public void PaymentGateway_can_be_failed_directly()
    {
        var gateway = new PaymentGateway(Guid.NewGuid(), "PaymentGateway-01", null, Now);
        var random = new DeterministicRandom(seed: 1);

        var events = gateway.Fail(random, Now);

        Assert.Equal(EntityState.Critical, gateway.Status);
        Assert.IsType<EntityStateChangedEvent>(Assert.Single(events));
    }
}
