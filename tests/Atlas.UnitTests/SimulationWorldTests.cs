using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

public class SimulationWorldTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly Guid PlantId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static SimulationWorld CreateWorldWithOnePlant(ManualTimeProvider provider, int seed)
    {
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed);
        var world = new SimulationWorld(clock, random);
        world.AddEntity(new PowerPlant(PlantId, "Test Plant", location: null, capacityMegaWatts: 100, Start));
        return world;
    }

    [Fact]
    public void RunId_is_assigned_and_stable_but_not_derived_from_the_seed()
    {
        var provider = new ManualTimeProvider(Start);
        var worldA = CreateWorldWithOnePlant(provider, seed: 42);
        var worldB = CreateWorldWithOnePlant(provider, seed: 42); // same seed

        Assert.NotEqual(Guid.Empty, worldA.RunId);
        // Two runs of an identical seed are still two distinct runs — see
        // SimulationWorld.RunId's doc comment for why this is Guid.NewGuid,
        // not PRNG-derived, unlike everything else ADR-009 governs.
        Assert.NotEqual(worldA.RunId, worldB.RunId);

        var runIdBeforeTick = worldA.RunId;
        provider.Advance(TimeSpan.FromSeconds(1));
        worldA.Tick();
        Assert.Equal(runIdBeforeTick, worldA.RunId);
    }

    [Fact]
    public void Tick_advances_the_clock_and_collects_every_tickable_entitys_events()
    {
        var provider = new ManualTimeProvider(Start);
        var world = CreateWorldWithOnePlant(provider, seed: 1);

        provider.Advance(TimeSpan.FromSeconds(1));
        var events = world.Tick();

        // Step 0's EntityRegisteredEvent (first tick only, Stage 7), the
        // tickable entity's own event, and the always-emitted WorldTickedEvent.
        Assert.Equal(3, events.Count);
        Assert.Contains(events, e => e is EntityRegisteredEvent);
        Assert.Contains(events, e => e is Modules.Simulation.Events.PowerGeneratedEvent);
        Assert.Contains(events, e => e is WorldTickedEvent);
        Assert.Equal(Start + TimeSpan.FromSeconds(1), world.Clock.UtcNow);
    }

    [Fact]
    public void EntityRegisteredEvent_is_emitted_once_per_entity_not_on_every_tick()
    {
        var provider = new ManualTimeProvider(Start);
        var world = CreateWorldWithOnePlant(provider, seed: 1);

        provider.Advance(TimeSpan.FromSeconds(1));
        var firstTick = world.Tick();
        Assert.Contains(firstTick, e => e is EntityRegisteredEvent);

        provider.Advance(TimeSpan.FromSeconds(1));
        var secondTick = world.Tick();
        Assert.DoesNotContain(secondTick, e => e is EntityRegisteredEvent);
    }

    /// <summary>
    /// The determinism contract required by ADR-009: two independently
    /// constructed worlds, same seed, same scripted sequence of ticks and
    /// entity operations, must produce bit-for-bit identical event streams
    /// — including opaque fields like EventId, which come from the seeded
    /// PRNG specifically so this holds (docs/ARCHITECTURE.md §8,
    /// EventEnvelope's doc comment).
    /// </summary>
    [Fact]
    public void The_same_seed_run_twice_produces_an_identical_event_stream()
    {
        var run1 = RunScriptedScenario(seed: 7);
        var run2 = RunScriptedScenario(seed: 7);

        Assert.Equal(run1, run2);
        Assert.NotEmpty(run1);
    }

    [Fact]
    public void Different_seeds_still_agree_on_business_facts_but_not_on_opaque_event_ids()
    {
        var run1 = RunScriptedScenario(seed: 7);
        var run2 = RunScriptedScenario(seed: 8);

        // EventIds differ (they're PRNG-derived) even though nothing about
        // simulated behavior changed — proving the difference is isolated
        // to the deterministic-random-derived fields, not real divergence.
        Assert.NotEqual(run1.Select(e => e.Envelope.EventId), run2.Select(e => e.Envelope.EventId));
        Assert.Equal(run1.Select(e => e.Envelope.EventType), run2.Select(e => e.Envelope.EventType));
    }

    private static List<IDomainEvent> RunScriptedScenario(int seed)
    {
        var provider = new ManualTimeProvider(Start);
        var world = CreateWorldWithOnePlant(provider, seed);
        var plant = Assert.IsType<PowerPlant>(Assert.Single(world.Entities));

        var allEvents = new List<IDomainEvent>();

        // Tick twice while healthy, fail, tick once (no event expected),
        // recover, tick once more — a fixed script run identically for
        // both worlds under test.
        provider.Advance(TimeSpan.FromSeconds(1));
        allEvents.AddRange(world.Tick());

        provider.Advance(TimeSpan.FromSeconds(1));
        allEvents.AddRange(world.Tick());

        allEvents.AddRange(plant.Fail(world.Random, world.Clock.UtcNow));

        provider.Advance(TimeSpan.FromSeconds(1));
        allEvents.AddRange(world.Tick());

        allEvents.AddRange(plant.BeginRecovery(world.Random, world.Clock.UtcNow));
        allEvents.AddRange(plant.CompleteRecovery(world.Random, world.Clock.UtcNow));

        provider.Advance(TimeSpan.FromSeconds(1));
        allEvents.AddRange(world.Tick());

        return allEvents;
    }
}
