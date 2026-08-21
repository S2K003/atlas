namespace Atlas.Modules.Simulation;

/// <summary>
/// The simulation's notion of time, decoupled from wall-clock time
/// (ADR-003). This is the *only* place simulation code is allowed to
/// derive time from — nothing else in Modules.Simulation reads
/// <see cref="DateTimeOffset.UtcNow"/> or <see cref="DateTime.UtcNow"/>
/// directly. Acceleration, pause, and replay are all the same mechanism:
/// they change what <see cref="Tick"/> reports, not how the tick loop
/// itself works.
/// </summary>
public interface ISimulationClock
{
    public SimulationClockMode Mode { get; }

    public double AccelerationFactor { get; }

    /// <summary>The current simulated time. Stamp every entity/event timestamp from this, never from the system clock.</summary>
    public DateTimeOffset UtcNow { get; }

    /// <summary>Advances the clock by one host tick and returns how much simulated time passed.</summary>
    public TimeSpan Tick();

    public void Pause();

    /// <summary>Resumes at 1x (Real) or the last acceleration factor set via <see cref="SetAcceleration"/>.</summary>
    public void Resume();

    public void SetAcceleration(double factor);

    /// <summary>Switches to <see cref="SimulationClockMode.Replayed"/> and jumps <see cref="UtcNow"/> to <paramref name="timestamp"/> — used by tests now, and by real event replay from Stage 7.</summary>
    public void ReplayTo(DateTimeOffset timestamp);
}
