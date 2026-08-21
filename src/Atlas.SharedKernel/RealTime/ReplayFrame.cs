namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// Reconstructed world state as of one past tick — every entity's
/// <see cref="EntitySnapshotDto"/> and every incident open or already
/// resolved by that point, reusing the exact DTOs the live dashboard
/// (Stage 3/6) already renders. That reuse is deliberate: a replay view
/// showing the same shapes as the live view means "what the dashboard
/// would have looked like at tick N" is literally true, not an
/// approximation with a different schema.
/// </summary>
public sealed record ReplayFrame(
    int Tick,
    DateTimeOffset Timestamp,
    IReadOnlyList<EntitySnapshotDto> Entities,
    IReadOnlyList<IncidentBroadcast> Incidents);
