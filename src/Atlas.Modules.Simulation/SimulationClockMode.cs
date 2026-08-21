namespace Atlas.Modules.Simulation;

/// <summary>The four clock modes required by ADR-003. Real and Accelerated both derive elapsed simulated time from wall-clock time; Paused always reports zero; Replayed is driven externally via <see cref="ISimulationClock.ReplayTo"/> (full use arrives with Stage 7).</summary>
public enum SimulationClockMode
{
    Real,
    Accelerated,
    Paused,
    Replayed,
}
