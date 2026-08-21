using Atlas.Modules.Simulation.Infrastructure;
using Atlas.SharedKernel.RealTime;
using Microsoft.EntityFrameworkCore;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Registered scoped (<see cref="SimulationModule.AddSimulationEngine"/>) —
/// unlike <see cref="EventLogHandler{TEvent}"/>, this is resolved from a
/// real per-request DI scope (Minimal API endpoints get one automatically),
/// so a plain constructor-injected <see cref="SimulationDbContext"/> is
/// safe here; no manual scope management needed.
/// </summary>
public sealed class ReplayService(SimulationDbContext dbContext) : IReplayService
{
    public async Task<IReadOnlyList<ReplayRunSummary>> ListRunsAsync(CancellationToken cancellationToken = default)
    {
        // A GroupBy with a predicated Count() alongside Min()/Max() in the
        // same projection doesn't translate through Npgsql's EF provider
        // (confirmed live — EF throws "could not be translated" rather
        // than silently producing wrong SQL, which is the failure mode
        // you'd actually want here). Pulling just the columns this needs
        // and grouping in memory sidesteps the translation gap entirely;
        // fine at this project's scale (see EventLogEntry's doc comment —
        // no separate "runs" table either), revisit only once a real,
        // measured row count makes materializing this much too slow.
        var rows = await dbContext.EventLog
            .Select(row => new { row.RunId, row.ScenarioId, row.ScenarioName, row.OccurredAt, row.EventType })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. rows
            .GroupBy(row => new { row.RunId, row.ScenarioId, row.ScenarioName })
            .Select(group => new ReplayRunSummary(
                group.Key.RunId,
                group.Key.ScenarioId,
                group.Key.ScenarioName,
                group.Min(row => row.OccurredAt),
                group.Max(row => row.OccurredAt),
                group.Count(row => row.EventType == "simulation.world.ticked")))
            .OrderByDescending(summary => summary.StartedAt)];
    }

    public async Task<ReplayTimeline?> BuildTimelineAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        var entries = await dbContext.EventLog
            .Where(row => row.RunId == runId)
            .OrderBy(row => row.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (entries.Count == 0)
        {
            return null;
        }

        return ReplayTimelineBuilder.Build(runId, entries[0].ScenarioName, entries);
    }

    public async Task<IReadOnlyList<RecentEventSummary>> GetRecentEventsAsync(Guid runId, int count, CancellationToken cancellationToken = default)
    {
        var rows = await dbContext.EventLog
            .Where(row => row.RunId == runId)
            .OrderByDescending(row => row.Id)
            .Take(count)
            .Select(row => new RecentEventSummary(row.EventType, row.OccurredAt, row.Source, row.CorrelationId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        rows.Reverse(); // oldest-of-the-recent-N first — reads chronologically
        return rows;
    }
}
