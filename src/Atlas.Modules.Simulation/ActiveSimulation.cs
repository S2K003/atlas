using Atlas.Modules.Scenarios;

namespace Atlas.Modules.Simulation;

/// <summary>
/// The currently-running simulation, if any. Replaces Stage 2/3's fixed
/// <c>SimulationWorld</c> singleton (built once at startup with a
/// hardcoded PowerPlant) — Stage 4 needs the world to be swappable, since
/// which scenario is running is now a runtime choice, not a DI-container-
/// build-time constant.
///
/// <see cref="SimulationTickService"/> reads <see cref="CurrentWorld"/> on
/// every tick and does nothing if it's null (no scenario started yet).
/// <see cref="Simulation.ScenarioRunner"/> is the only writer.
/// </summary>
public sealed class ActiveSimulation
{
    private readonly Lock _lock = new();
    private SimulationWorld? _currentWorld;
    private Scenario? _currentScenario;

    public SimulationWorld? CurrentWorld
    {
        get { lock (_lock) { return _currentWorld; } }
    }

    public Scenario? CurrentScenario
    {
        get { lock (_lock) { return _currentScenario; } }
    }

    public void Start(SimulationWorld world, Scenario scenario)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(scenario);

        lock (_lock)
        {
            _currentWorld = world;
            _currentScenario = scenario;
        }
    }
}
