using Atlas.Modules.Simulation;
using Atlas.SharedKernel.RealTime;

namespace Atlas.UnitTests.Testing;

/// <summary>A minimal, in-memory <see cref="IReplayService"/> for tests that need one wired up (e.g. <see cref="Atlas.Modules.AI.IncidentCommanderTools"/>) but aren't exercising replay itself — no Postgres, no <c>Atlas.Modules.Simulation.Infrastructure</c> dependency.</summary>
public sealed class FakeReplayService : IReplayService
{
    private readonly IReadOnlyList<RecentEventSummary> _events;

    public FakeReplayService(IReadOnlyList<RecentEventSummary>? events = null)
    {
        _events = events ?? [];
    }

    public Task<IReadOnlyList<ReplayRunSummary>> ListRunsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ReplayRunSummary>>([]);

    public Task<ReplayTimeline?> BuildTimelineAsync(Guid runId, CancellationToken cancellationToken = default) =>
        Task.FromResult<ReplayTimeline?>(null);

    public Task<IReadOnlyList<RecentEventSummary>> GetRecentEventsAsync(Guid runId, int count, CancellationToken cancellationToken = default) =>
        Task.FromResult(_events);
}
