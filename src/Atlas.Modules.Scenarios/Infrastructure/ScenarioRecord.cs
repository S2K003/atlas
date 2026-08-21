namespace Atlas.Modules.Scenarios.Infrastructure;

/// <summary>
/// EF entity for a custom (user-saved) scenario. The full
/// <see cref="Scenario"/> is stored as JSONB in <see cref="DefinitionJson"/>
/// — it's inherently variable-shaped (docs/ARCHITECTURE.md §7's stated
/// rationale for JSONB), so mapping every nested list/record into
/// relational columns/owned-JSON-column ceremony would buy nothing over
/// storing the aggregate whole and keeping a couple of columns
/// (<see cref="Name"/>) queryable without deserializing everything.
/// Built-in scenarios (<see cref="BuiltInScenarios"/>) are never stored
/// here — they're code, not data.
/// </summary>
public sealed class ScenarioRecord
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string DefinitionJson { get; set; } = "{}";

    public DateTimeOffset CreatedAt { get; set; }
}
