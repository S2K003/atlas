using Atlas.Modules.Simulation;

namespace Atlas.UnitTests.Testing;

/// <summary>Records every <see cref="Apply"/> call instead of touching a real <see cref="SimulationWorld"/> — lets tests assert on what an <see cref="Atlas.Modules.Interventions.IInterventionStore.ApplyAsync"/> call actually did without a live simulation running.</summary>
public sealed class FakeLiveInterventionApplier : ILiveInterventionApplier
{
    private readonly Exception? _throwOnApply;

    public FakeLiveInterventionApplier(Exception? throwOnApply = null)
    {
        _throwOnApply = throwOnApply;
    }

    public List<(string TargetEntityName, string Action, TimeSpan RelativeDelay)> Calls { get; } = [];

    public void Apply(string targetEntityName, string action, TimeSpan relativeDelay)
    {
        if (_throwOnApply is not null)
        {
            throw _throwOnApply;
        }

        Calls.Add((targetEntityName, action, relativeDelay));
    }
}
