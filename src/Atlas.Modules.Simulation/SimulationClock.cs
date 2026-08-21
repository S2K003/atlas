namespace Atlas.Modules.Simulation;

/// <summary>
/// Default <see cref="ISimulationClock"/>. Built on <see cref="System.TimeProvider"/>
/// (the BCL's testable time abstraction, no extra package needed) rather
/// than reading <see cref="DateTimeOffset.UtcNow"/> directly — tests inject
/// a fake <see cref="TimeProvider"/> and advance it explicitly, so clock
/// behavior is asserted deterministically without <c>Task.Delay</c>
/// (ADR-003's stated consequence).
/// </summary>
public sealed class SimulationClock : ISimulationClock
{
    private readonly TimeProvider _timeProvider;
    private DateTimeOffset _simulatedUtcNow;
    private DateTimeOffset _lastRealUtcNow;

    public SimulationClock(TimeProvider? timeProvider = null, DateTimeOffset? start = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _simulatedUtcNow = start ?? _timeProvider.GetUtcNow();
        _lastRealUtcNow = _timeProvider.GetUtcNow();
    }

    public SimulationClockMode Mode { get; private set; } = SimulationClockMode.Real;

    public double AccelerationFactor { get; private set; } = 1.0;

    public DateTimeOffset UtcNow => _simulatedUtcNow;

    public TimeSpan Tick()
    {
        var realNow = _timeProvider.GetUtcNow();
        var realElapsed = realNow - _lastRealUtcNow;
        _lastRealUtcNow = realNow;

        if (realElapsed < TimeSpan.Zero)
        {
            // Defensive: a TimeProvider going backwards should never
            // un-advance the simulation.
            realElapsed = TimeSpan.Zero;
        }

        var simulatedElapsed = Mode switch
        {
            SimulationClockMode.Paused => TimeSpan.Zero,
            SimulationClockMode.Replayed => TimeSpan.Zero, // driven by ReplayTo, not wall-clock delta
            SimulationClockMode.Real => realElapsed,
            SimulationClockMode.Accelerated => realElapsed * AccelerationFactor,
            _ => throw new InvalidOperationException($"Unknown simulation clock mode: {Mode}."),
        };

        _simulatedUtcNow += simulatedElapsed;
        return simulatedElapsed;
    }

    public void Pause() => Mode = SimulationClockMode.Paused;

    public void Resume()
    {
        Mode = AccelerationFactor == 1.0 ? SimulationClockMode.Real : SimulationClockMode.Accelerated;
        // Don't count the paused wall-clock duration as elapsed simulated time.
        _lastRealUtcNow = _timeProvider.GetUtcNow();
    }

    public void SetAcceleration(double factor)
    {
        if (factor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(factor), factor, "Acceleration factor must be positive.");
        }

        AccelerationFactor = factor;

        if (Mode is not (SimulationClockMode.Paused or SimulationClockMode.Replayed))
        {
            Mode = factor == 1.0 ? SimulationClockMode.Real : SimulationClockMode.Accelerated;
        }
    }

    public void ReplayTo(DateTimeOffset timestamp)
    {
        Mode = SimulationClockMode.Replayed;
        _simulatedUtcNow = timestamp;
    }
}
