using Atlas.Modules.Simulation;

namespace Atlas.Api;

/// <summary>
/// Stage 7's replay surface — list of past runs, and full reconstructed
/// timeline for one of them. Unlike Stage 4/5's scenario/incident APIs,
/// this one *does* get a dashboard page (<c>Atlas.Web</c>'s
/// <c>/replay</c>) from day one — "time navigation" is inherently
/// interactive, there's no meaningful curl-only version of it worth
/// shipping first.
/// </summary>
public static class ReplayApi
{
    public static void MapReplayEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/replay");

        group.MapGet("/runs", async (IReplayService replay, CancellationToken cancellationToken) =>
            Results.Ok(await replay.ListRunsAsync(cancellationToken).ConfigureAwait(false)));

        group.MapGet("/runs/{runId:guid}/timeline", async (Guid runId, IReplayService replay, CancellationToken cancellationToken) =>
        {
            var timeline = await replay.BuildTimelineAsync(runId, cancellationToken).ConfigureAwait(false);
            return timeline is null ? Results.NotFound() : Results.Ok(timeline);
        });
    }
}
