using Atlas.Modules.Scenarios;

namespace Atlas.Modules.Simulation;

/// <summary>Registered singleton — see <see cref="ILiveInterventionApplier"/>'s doc comment.</summary>
public sealed class LiveInterventionApplier(ActiveSimulation activeSimulation) : ILiveInterventionApplier
{
    public void Apply(string targetEntityName, string action, TimeSpan relativeDelay)
    {
        if (!Enum.TryParse<ScheduledEventAction>(action, ignoreCase: true, out var parsedAction))
        {
            throw new ArgumentException($"Unknown intervention action '{action}'. Valid values: {string.Join(", ", Enum.GetNames<ScheduledEventAction>())}.", nameof(action));
        }

        var world = activeSimulation.CurrentWorld
            ?? throw new InvalidOperationException("No scenario is currently running — nothing to apply the intervention to.");

        world.ApplyIntervention(targetEntityName, parsedAction, relativeDelay);
    }
}
