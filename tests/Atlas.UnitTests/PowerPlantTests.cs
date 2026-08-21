using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

public class PowerPlantTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static PowerPlant CreatePlant() =>
        new(Guid.NewGuid(), "Test Plant", location: null, capacityMegaWatts: 100, Now);

    [Fact]
    public void A_healthy_plant_generates_at_capacity_and_emits_PowerGeneratedEvent()
    {
        var plant = CreatePlant();
        var random = new DeterministicRandom(seed: 1);

        var events = plant.Tick(TimeSpan.FromSeconds(1), random, Now);

        var generated = Assert.IsType<PowerGeneratedEvent>(Assert.Single(events));
        Assert.Equal(100, generated.MegaWatts);
        Assert.Equal(100, plant.CurrentGenerationMegaWatts);
    }

    [Fact]
    public void Fail_jumps_straight_to_Critical_and_stops_generation()
    {
        var plant = CreatePlant();
        var random = new DeterministicRandom(seed: 1);

        var events = plant.Fail(random, Now);

        Assert.Equal(EntityState.Critical, plant.Status);
        Assert.Equal(0, plant.Health);
        Assert.Equal(0, plant.CurrentGenerationMegaWatts);

        var failureEvent = Assert.IsType<PowerFailureEvent>(events[0]);
        Assert.Equal(plant.Id, failureEvent.PowerPlantId);

        var stateChanged = Assert.IsType<EntityStateChangedEvent>(events[1]);
        Assert.Equal(EntityState.Healthy, stateChanged.PreviousState);
        Assert.Equal(EntityState.Critical, stateChanged.NewState);
        Assert.Equal(plant.Criticality, stateChanged.Criticality);
    }

    [Fact]
    public void A_failed_plant_emits_no_events_on_tick()
    {
        var plant = CreatePlant();
        var random = new DeterministicRandom(seed: 1);
        plant.Fail(random, Now);

        var events = plant.Tick(TimeSpan.FromSeconds(1), random, Now);

        Assert.Empty(events);
    }

    [Fact]
    public void Recovery_requires_BeginRecovery_before_CompleteRecovery_can_reach_Healthy()
    {
        var plant = CreatePlant();
        var random = new DeterministicRandom(seed: 1);
        plant.Fail(random, Now);

        var beginEvents = plant.BeginRecovery(random, Now);
        Assert.Equal(EntityState.Recovering, plant.Status);
        Assert.IsType<EntityStateChangedEvent>(Assert.Single(beginEvents));

        var completeEvents = plant.CompleteRecovery(random, Now);

        Assert.Equal(EntityState.Healthy, plant.Status);
        Assert.Equal(1, plant.Health);
        Assert.Equal(100, plant.CurrentGenerationMegaWatts);

        var restoredEvent = Assert.IsType<PowerRestoredEvent>(completeEvents[0]);
        Assert.Equal(plant.Id, restoredEvent.PowerPlantId);
    }

    [Fact]
    public void CompleteRecovery_without_BeginRecovery_is_a_no_op()
    {
        // Stage 11: CompleteRecovery guards against exactly the invalid
        // Critical -> Healthy transition (skipping Recovering) this test
        // used to expect a thrown InvalidEntityStateTransitionException
        // for — now a no-op instead of a crash, since an IFailable entity
        // can be reached by more than one independent trigger (a
        // scenario's schedule, a what-if intervention, a real cascade)
        // and "already not recovering" must not be fatal. See
        // PowerPlant.CompleteRecovery's doc comment.
        var plant = CreatePlant();
        var random = new DeterministicRandom(seed: 1);
        plant.Fail(random, Now);

        var events = plant.CompleteRecovery(random, Now);

        Assert.Empty(events);
        Assert.Equal(EntityState.Critical, plant.Status); // unchanged — still failed, not silently healed
    }
}
