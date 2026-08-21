namespace Atlas.Modules.Scenarios;

/// <summary>
/// The module's public facade (docs/ARCHITECTURE.md §6) — combines the
/// built-in catalog (code, in-memory) with custom scenarios (data,
/// EF-persisted) behind one interface, so a caller never needs to know
/// which kind a given scenario is.
/// </summary>
public interface IScenarioRepository
{
    public Task<IReadOnlyList<Scenario>> ListAllAsync(CancellationToken cancellationToken = default);

    public Task<Scenario?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Persists a new custom scenario. Throws if <paramref name="scenario"/>'s Id collides with a built-in scenario's Id.</summary>
    public Task<Scenario> SaveAsync(Scenario scenario, CancellationToken cancellationToken = default);
}
