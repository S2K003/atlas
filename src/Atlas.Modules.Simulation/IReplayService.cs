using Atlas.SharedKernel.RealTime;

namespace Atlas.Modules.Simulation;

/// <summary>The module's public facade for Stage 7's replay read-side (docs/ARCHITECTURE.md §6) — what <c>Atlas.Api</c>'s replay endpoints call.</summary>
public interface IReplayService
{
    public Task<IReadOnlyList<ReplayRunSummary>> ListRunsAsync(CancellationToken cancellationToken = default);

    /// <summary>Null if <paramref name="runId"/> has no logged events — nothing to replay, not an error.</summary>
    public Task<ReplayTimeline?> BuildTimelineAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>The most recent <paramref name="count"/> logged events for one run, oldest first — Stage 10's <c>GetRecentEvents</c> AI tool.</summary>
    public Task<IReadOnlyList<RecentEventSummary>> GetRecentEventsAsync(Guid runId, int count, CancellationToken cancellationToken = default);
}
