using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

/// <summary>Stage 8's what-if comparison engine (ADR-010) against the full PowerPlant → PowerGrid → Hospital vertical slice.</summary>
public class WhatIfServiceTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string PlantName = "PowerPlant-01";
    private const string GridName = "PowerGrid-01";
    private const string HospitalName = "Hospital-01";

    /// <summary>
    /// Fails PowerPlant via a real <see cref="ScheduledEvent"/> (processed
    /// by <see cref="SimulationWorld.Tick"/> itself), not by calling
    /// <c>plant.Fail(...)</c> directly — a direct call bypasses the
    /// world's own cascade bookkeeping (<c>_pendingCascadeSources</c>,
    /// SimulationWorld's doc comment), so the failure would never
    /// actually cascade to Grid/Hospital. Same pattern
    /// <see cref="SimulationWorldCascadeTests"/> uses.
    /// </summary>
    private static SimulationWorld CreateFailedVerticalSlice()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var random = new DeterministicRandom(seed: 1);
        var scenario = new Scenario(
            Guid.NewGuid(), "Test", "Test", Seed: 1,
            InitialConditions: [], [new ScheduledEvent(TimeSpan.FromSeconds(1), PlantName, ScheduledEventAction.Fail)],
            FailureRules: [], TimeSpan.FromHours(1), Objectives: []);
        var world = new SimulationWorld(clock, random, scenario);

        var plant = new PowerPlant(Guid.NewGuid(), PlantName, null, 500, Start);
        var grid = new PowerGrid(Guid.NewGuid(), GridName, null, 500, Start);
        var hospital = new Hospital(Guid.NewGuid(), HospitalName, null, Start);
        world.AddEntity(plant);
        world.AddEntity(grid);
        world.AddEntity(hospital);
        world.DependencyGraph.AddDependency(grid.Id, plant.Id);
        world.DependencyGraph.AddDependency(hospital.Id, grid.Id);

        for (var i = 0; i < 3; i++) // t=1: plant fails; t=2: grid reacts; t=3: hospital reacts
        {
            provider.Advance(TimeSpan.FromSeconds(1));
            world.Tick();
        }

        return world;
    }

    // BeginRecovery alone leaves an entity permanently stuck in
    // Recovering — PowerPlant's own lifecycle (mirrored by the built-in
    // Heatwave scenario) always pairs it with a later CompleteRecovery.
    private static IReadOnlyList<WhatIfIntervention> RecoveryIntervention() =>
    [
        new WhatIfIntervention(PlantName, ScheduledEventAction.BeginRecovery, TimeSpan.Zero),
        new WhatIfIntervention(PlantName, ScheduledEventAction.CompleteRecovery, TimeSpan.FromSeconds(1)),
    ];

    [Fact]
    public void Do_nothing_branch_stays_critical_while_an_intervention_branch_recovers()
    {
        var source = CreateFailedVerticalSlice();
        var service = new WhatIfService();

        var comparison = service.Compare(
            source,
            [
                new WhatIfBranchSpec("Do Nothing", []),
                new WhatIfBranchSpec("Begin Recovery Now", RecoveryIntervention()),
            ],
            tickCount: 15);

        Assert.Equal(2, comparison.Branches.Count);

        var doNothing = comparison.Branches.Single(b => b.Label == "Do Nothing");
        var lastDoNothingFrame = doNothing.Frames[^1];
        Assert.All(lastDoNothingFrame.Entities, e => Assert.Equal("Critical", e.Status));

        var recovered = comparison.Branches.Single(b => b.Label == "Begin Recovery Now");
        var lastRecoveredFrame = recovered.Frames[^1];
        Assert.All(recovered.Frames[^1].Entities, e => Assert.Equal("Healthy", e.Status));
        Assert.Equal(3, lastRecoveredFrame.Entities.Count);
    }

    [Fact]
    public void Frame_count_matches_the_requested_tick_count()
    {
        var source = CreateFailedVerticalSlice();
        var service = new WhatIfService();

        var comparison = service.Compare(source, [new WhatIfBranchSpec("Do Nothing", [])], tickCount: 5);

        Assert.Equal(5, comparison.Branches[0].Frames.Count);
        Assert.Equal([1, 2, 3, 4, 5], comparison.Branches[0].Frames.Select(f => f.Tick));
    }

    [Fact]
    public void Running_a_comparison_never_mutates_the_source_world()
    {
        var source = CreateFailedVerticalSlice();
        var plant = Assert.IsType<PowerPlant>(source.Entities.Single(e => e.Name == PlantName));
        var service = new WhatIfService();

        service.Compare(
            source,
            [new WhatIfBranchSpec("Begin Recovery Now", RecoveryIntervention())],
            tickCount: 15);

        Assert.Equal(EntityState.Critical, plant.Status); // untouched by the branch
    }

    [Fact]
    public void Branches_from_the_same_source_do_not_influence_each_others_outcome()
    {
        var source = CreateFailedVerticalSlice();
        var service = new WhatIfService();

        var comparison = service.Compare(
            source,
            [
                new WhatIfBranchSpec("Do Nothing A", []),
                new WhatIfBranchSpec("Begin Recovery Now", RecoveryIntervention()),
                new WhatIfBranchSpec("Do Nothing B", []),
            ],
            tickCount: 15);

        // Both "Do Nothing" branches are independent even though the
        // intervened branch ran between them — no shared mutable state.
        foreach (var label in new[] { "Do Nothing A", "Do Nothing B" })
        {
            var branch = comparison.Branches.Single(b => b.Label == label);
            Assert.All(branch.Frames[^1].Entities, e => Assert.Equal("Critical", e.Status));
        }
    }
}
