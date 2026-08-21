using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

/// <summary>Stage 8's cloning mechanism (ADR-010) — <see cref="SimulationWorld.Clone"/> and the primitives it's built from (<see cref="DependencyGraph.Clone"/>, <see cref="IDeterministicRandom.Fork"/>, <see cref="FixedStepSimulationClock"/>).</summary>
public class SimulationWorldCloneTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string PlantName = "PowerPlant-01";

    private static (SimulationWorld World, ManualTimeProvider Provider, PowerPlant Plant) CreateWorldWithFailedPlant()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var world = new SimulationWorld(clock, random);
        var plant = new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start);
        world.AddEntity(plant);

        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick(); // registers the entity

        plant.Fail(random, world.Clock.UtcNow);

        return (world, provider, plant);
    }

    [Fact]
    public void Cloning_preserves_entity_identity_and_exact_current_state()
    {
        var (world, _, plant) = CreateWorldWithFailedPlant();
        var clock = new FixedStepSimulationClock(world.Clock.UtcNow, TimeSpan.FromSeconds(1));

        var clone = world.Clone(clock);
        var clonedPlant = Assert.Single(clone.Entities);

        Assert.Equal(plant.Id, clonedPlant.Id);
        Assert.Equal(plant.Name, clonedPlant.Name);
        Assert.Equal(plant.Type, clonedPlant.Type);
        Assert.Equal(EntityState.Critical, clonedPlant.Status);
        Assert.Equal(0.0, clonedPlant.Health);
    }

    [Fact]
    public void A_clone_gets_a_fresh_RunId_distinct_from_its_parent()
    {
        var (world, _, _) = CreateWorldWithFailedPlant();
        var clone = world.Clone(new FixedStepSimulationClock(world.Clock.UtcNow, TimeSpan.FromSeconds(1)));

        Assert.NotEqual(world.RunId, clone.RunId);
    }

    [Fact]
    public void Ticking_a_clone_never_mutates_the_original()
    {
        var (world, _, plant) = CreateWorldWithFailedPlant();
        var clone = world.Clone(new FixedStepSimulationClock(world.Clock.UtcNow, TimeSpan.FromSeconds(1)));

        // BeginRecovery on the clone only — the original's plant must stay Critical.
        var clonedPlant = Assert.IsType<PowerPlant>(Assert.Single(clone.Entities));
        clonedPlant.BeginRecovery(clone.Random, clone.Clock.UtcNow);
        clone.Tick();
        clone.Tick();

        Assert.Equal(EntityState.Critical, plant.Status);
    }

    [Fact]
    public void Forked_PRNGs_from_the_same_parent_state_produce_different_streams_from_each_other_and_the_parent()
    {
        var parent = new DeterministicRandom(seed: 42);
        parent.NextDouble(); // advance parent state a bit before forking, like a real branch point would

        var childA = parent.Fork();
        var childB = parent.Fork();

        var parentNext = parent.NextDouble();
        var childANext = childA.NextDouble();
        var childBNext = childB.NextDouble();

        Assert.NotEqual(parentNext, childANext);
        Assert.NotEqual(parentNext, childBNext);
        Assert.NotEqual(childANext, childBNext);
    }

    [Fact]
    public void Forking_is_itself_deterministic()
    {
        var parentA = new DeterministicRandom(seed: 7);
        var parentB = new DeterministicRandom(seed: 7); // identical starting state

        var childA = parentA.Fork();
        var childB = parentB.Fork();

        Assert.Equal(childA.NextDouble(), childB.NextDouble());
    }

    [Fact]
    public void FixedStepSimulationClock_advances_by_the_same_amount_every_tick_regardless_of_real_time()
    {
        var clock = new FixedStepSimulationClock(Start, TimeSpan.FromSeconds(1));

        var elapsed1 = clock.Tick();
        var elapsed2 = clock.Tick();

        Assert.Equal(TimeSpan.FromSeconds(1), elapsed1);
        Assert.Equal(TimeSpan.FromSeconds(1), elapsed2);
        Assert.Equal(Start + TimeSpan.FromSeconds(2), clock.UtcNow);
    }

    [Fact]
    public void DependencyGraph_clone_is_independent_of_its_source()
    {
        var original = new DependencyGraph();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var c = Guid.NewGuid();
        original.AddDependency(a, b); // a depends on b

        var clone = original.Clone();
        clone.AddDependency(c, a); // only on the clone

        Assert.Empty(original.GetDirectDependents(a));
        Assert.Single(clone.GetDirectDependents(a));
    }

    [Fact]
    public void ApplyIntervention_schedules_relative_to_now_not_scenario_start()
    {
        var (world, provider, _) = CreateWorldWithFailedPlant(); // already ticked once, elapsed = 1s
        var clock = new FixedStepSimulationClock(world.Clock.UtcNow, TimeSpan.FromSeconds(1));
        var clone = world.Clone(clock);
        var clonedPlant = Assert.IsType<PowerPlant>(Assert.Single(clone.Entities));

        // "begin recovery 2 ticks from now" — not yet due on the very next tick.
        clone.ApplyIntervention(PlantName, ScheduledEventAction.BeginRecovery, TimeSpan.FromSeconds(2));

        clone.Tick();
        Assert.Equal(EntityState.Critical, clonedPlant.Status); // not due yet

        clone.Tick();
        Assert.Equal(EntityState.Recovering, clonedPlant.Status); // due now
    }
}
