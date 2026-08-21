using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Implemented by simulated entities that do something on every tick.
/// Deliberately separate from <see cref="ISimulatedEntity"/> — tick
/// behavior is simulation-engine-specific plumbing, not part of the
/// common cross-module shape other modules consume.
/// </summary>
public interface ISimulationTickable
{
    /// <summary>Advances the entity's own state by <paramref name="elapsed"/> simulated time and returns whatever domain events resulted (possibly none).</summary>
    public IReadOnlyList<IDomainEvent> Tick(TimeSpan elapsed, IDeterministicRandom random, DateTimeOffset simulatedNow);
}
