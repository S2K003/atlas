namespace Atlas.Modules.Simulation;

/// <summary>
/// A clock that advances by exactly the same fixed simulated duration
/// every <see cref="Tick"/> call, regardless of how much real wall-clock
/// time actually passed between calls. Every other <see cref="ISimulationClock"/>
/// mode derives simulated elapsed time from a real wall-clock delta
/// (<see cref="SimulationClock"/>'s doc comment) — correct for a live
/// world ticked once a real second, wrong for Stage 8's what-if branches
/// (<see cref="WhatIfService"/>), which tick a cloned world forward N
/// times in a tight synchronous loop, as fast as the CPU allows, with no
/// real waiting at all. Under a real-elapsed-based clock that loop would
/// report near-zero simulated time per tick, and — worse — exactly how
/// close to zero would depend on CPU speed and scheduling, breaking
/// ADR-009's determinism contract for branches specifically. This class
/// is what makes "tick a branch forward 20 times" mean exactly the same
/// thing every time it's asked, on any machine.
/// </summary>
public sealed class FixedStepSimulationClock(DateTimeOffset start, TimeSpan stepPerTick) : ISimulationClock
{
    private DateTimeOffset _simulatedUtcNow = start;

    public SimulationClockMode Mode => SimulationClockMode.Accelerated;

    public double AccelerationFactor => 1.0;

    public DateTimeOffset UtcNow => _simulatedUtcNow;

    public TimeSpan Tick()
    {
        _simulatedUtcNow += stepPerTick;
        return stepPerTick;
    }

    public void Pause() => throw new NotSupportedException($"{nameof(FixedStepSimulationClock)} doesn't support Pause — what-if branches run to completion synchronously, not on a host timer.");

    public void Resume() => throw new NotSupportedException($"{nameof(FixedStepSimulationClock)} doesn't support Resume — see {nameof(Pause)}.");

    public void SetAcceleration(double factor) => throw new NotSupportedException($"{nameof(FixedStepSimulationClock)} already advances at a fixed, deterministic rate per tick — acceleration doesn't apply.");

    public void ReplayTo(DateTimeOffset timestamp) => throw new NotSupportedException($"{nameof(FixedStepSimulationClock)} is for forward what-if branches, not replay — see Stage 7's ReplayTimelineBuilder for reconstructing past state instead.");
}
