namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// The full reconstructed history of one run — <c>GET
/// /api/replay/runs/{runId}/timeline</c>'s response. Deliberately the
/// *whole* run's <see cref="Frames"/> in one payload rather than one
/// frame per request: at this project's scale (a scenario runs for
/// minutes, producing tens of ticks — see ROADMAP.md's performance
/// targets, still unbenchmarked and explicitly not to be promised early)
/// prefetching every frame lets the client scrub/play/step entirely
/// in-memory, with no per-frame round trip during playback. Revisit only
/// if a real (benchmarked) scenario duration makes that payload too big
/// to prefetch — not pre-emptively.
/// </summary>
public sealed record ReplayTimeline(Guid RunId, string ScenarioName, IReadOnlyList<ReplayFrame> Frames);
