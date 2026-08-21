namespace Atlas.Modules.AI;

/// <summary>The module's public facade (docs/ARCHITECTURE.md §6) — what <c>Atlas.Api</c>'s AI endpoint calls.</summary>
public interface IIncidentCommanderService
{
    /// <summary>
    /// Ask the AI Incident Commander a free-form question about the
    /// current simulation — it decides which tools to call (see
    /// <see cref="IncidentCommanderTools"/>) to gather real facts before
    /// answering, and returns docs/ARCHITECTURE.md §10's structured
    /// <see cref="IncidentAnalysis"/> shape rather than free text.
    /// </summary>
    public Task<IncidentAnalysis> AnalyzeAsync(string question, CancellationToken cancellationToken = default);
}
