namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// One row of <c>GET /api/replay/runs</c> (Stage 7) — enough to let a
/// user pick which past run to replay without fetching its full
/// timeline first. <see cref="TickCount"/> is how many
/// <c>WorldTickedEvent</c>s that run logged — the natural unit
/// <see cref="ReplayFrame.Tick"/> scrubs over, since it's what the
/// simulation itself reasons in (docs/ARCHITECTURE.md §9).
/// </summary>
public sealed record ReplayRunSummary(
    Guid RunId,
    Guid ScenarioId,
    string ScenarioName,
    DateTimeOffset StartedAt,
    DateTimeOffset LastEventAt,
    int TickCount);
