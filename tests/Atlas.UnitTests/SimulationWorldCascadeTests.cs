using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

/// <summary>
/// End-to-end proof of docs/ARCHITECTURE.md §17's vertical slice cascade:
/// PowerPlant fails -> PowerGrid reacts -> Hospital reacts, one graph hop
/// per tick, uniformly including the first hop (docs/ARCHITECTURE.md §9
/// step 3, ICascadeReactive's doc comment). This exact bug — propagation
/// silently stopping after one hop because a step-3 reaction wasn't fed
/// back into a later tick's cascade check — was caught by live end-to-end
/// verification (Hospital never got an incident), not by the original
/// version of these tests, which only asserted the *negative* case
/// (Hospital hadn't reacted yet) and never the positive one (it
/// eventually does). Fixed in SimulationWorld via `_pendingCascadeSources`.
/// </summary>
public class SimulationWorldCascadeTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string PlantName = "PowerPlant-01";
    private const string GridName = "PowerGrid-01";
    private const string HospitalName = "Hospital-01";

    private static (SimulationWorld World, ManualTimeProvider Provider, PowerPlant Plant, PowerGrid Grid, Hospital Hospital) CreateVerticalSlice(IReadOnlyList<ScheduledEvent> scheduledEvents)
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var scenario = new Scenario(
            Guid.NewGuid(), "Test", "Test", Seed: 1,
            InitialConditions: [], scheduledEvents, FailureRules: [], TimeSpan.FromHours(1), Objectives: []);
        var world = new SimulationWorld(clock, random, scenario);

        var plant = new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start);
        var grid = new PowerGrid(Guid.NewGuid(), GridName, null, 500, Start);
        var hospital = new Hospital(Guid.NewGuid(), HospitalName, null, Start);
        world.AddEntity(plant);
        world.AddEntity(grid);
        world.AddEntity(hospital);
        world.DependencyGraph.AddDependency(grid.Id, plant.Id);
        world.DependencyGraph.AddDependency(hospital.Id, grid.Id);

        return (world, provider, plant, grid, hospital);
    }

    private static void Tick(SimulationWorld world, ManualTimeProvider provider)
    {
        provider.Advance(TimeSpan.FromSeconds(1));
        world.Tick();
    }

    [Fact]
    public void A_scheduled_plant_failure_cascades_through_the_whole_chain_one_hop_per_tick()
    {
        var (world, provider, plant, grid, hospital) = CreateVerticalSlice(
            [new ScheduledEvent(TimeSpan.FromSeconds(1), PlantName, ScheduledEventAction.Fail)]);

        // Tick 1: the scheduled Fail fires -> Plant Critical. Nothing
        // downstream reacts yet — a change is only visible to dependents
        // starting the *next* tick.
        Tick(world, provider);
        Assert.Equal(EntityState.Critical, plant.Status);
        Assert.Equal(EntityState.Healthy, grid.Status);
        Assert.Equal(EntityState.Healthy, hospital.Status);

        // Tick 2: Grid reacts to Plant's tick-1 change. Hospital still hasn't
        // seen anything — Grid's change doesn't exist until *this* tick.
        Tick(world, provider);
        Assert.Equal(EntityState.Critical, grid.Status);
        Assert.Equal(EntityState.Healthy, hospital.Status);

        // Tick 3: Hospital reacts to Grid's tick-2 change. The whole chain
        // has now settled — this is the assertion the original bug
        // (propagation silently stopping after one hop) would have failed.
        Tick(world, provider);
        Assert.Equal(EntityState.Critical, hospital.Status);
    }

    [Fact]
    public void Cascading_recovery_eventually_reverses_through_the_whole_chain()
    {
        var (world, provider, plant, grid, hospital) = CreateVerticalSlice(
        [
            new ScheduledEvent(TimeSpan.FromSeconds(1), PlantName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromSeconds(5), PlantName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromSeconds(6), PlantName, ScheduledEventAction.CompleteRecovery),
        ]);

        // t=1..3: failure cascades all the way to Hospital (see the other test for the play-by-play).
        for (var i = 0; i < 3; i++)
        {
            Tick(world, provider);
        }

        Assert.Equal(EntityState.Critical, plant.Status);
        Assert.Equal(EntityState.Critical, grid.Status);
        Assert.Equal(EntityState.Critical, hospital.Status);

        // t=4..10: BeginRecovery (t=5) then CompleteRecovery (t=6) bring
        // Plant back to Healthy, which then has to cascade back down the
        // same chain, one hop per tick, same as the failure did. A handful
        // of extra quiet ticks comfortably covers the full round trip.
        for (var i = 0; i < 7; i++)
        {
            Tick(world, provider);
        }

        Assert.Equal(EntityState.Healthy, plant.Status);
        Assert.Equal(EntityState.Healthy, grid.Status);
        Assert.Equal(EntityState.Healthy, hospital.Status);
    }
}
