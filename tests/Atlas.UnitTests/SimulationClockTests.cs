using Atlas.Modules.Simulation;
using Atlas.UnitTests.Testing;

namespace Atlas.UnitTests;

public class SimulationClockTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Real_mode_advances_by_exactly_the_wall_clock_delta()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);

        provider.Advance(TimeSpan.FromSeconds(5));
        var elapsed = clock.Tick();

        Assert.Equal(TimeSpan.FromSeconds(5), elapsed);
        Assert.Equal(Start + TimeSpan.FromSeconds(5), clock.UtcNow);
    }

    [Fact]
    public void Accelerated_mode_multiplies_the_wall_clock_delta()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        clock.SetAcceleration(10);

        provider.Advance(TimeSpan.FromSeconds(1));
        var elapsed = clock.Tick();

        Assert.Equal(TimeSpan.FromSeconds(10), elapsed);
        Assert.Equal(SimulationClockMode.Accelerated, clock.Mode);
    }

    [Fact]
    public void Paused_mode_never_advances_simulated_time()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        clock.Pause();

        provider.Advance(TimeSpan.FromHours(1));
        var elapsed = clock.Tick();

        Assert.Equal(TimeSpan.Zero, elapsed);
        Assert.Equal(Start, clock.UtcNow);
        Assert.Equal(SimulationClockMode.Paused, clock.Mode);
    }

    [Fact]
    public void Resume_does_not_count_time_that_passed_while_paused()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        clock.Pause();
        provider.Advance(TimeSpan.FromHours(1)); // time passes while paused
        clock.Resume();

        provider.Advance(TimeSpan.FromSeconds(2)); // time passes after resuming
        var elapsed = clock.Tick();

        Assert.Equal(TimeSpan.FromSeconds(2), elapsed);
    }

    [Fact]
    public void ReplayTo_jumps_directly_to_the_given_timestamp()
    {
        var provider = new ManualTimeProvider(Start);
        var clock = new SimulationClock(provider, Start);
        var replayTarget = Start.AddDays(3);

        clock.ReplayTo(replayTarget);

        Assert.Equal(SimulationClockMode.Replayed, clock.Mode);
        Assert.Equal(replayTarget, clock.UtcNow);
    }
}
