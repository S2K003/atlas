namespace Atlas.SharedKernel;

/// <summary>
/// Governs which <see cref="EntityState"/> transitions are legal
/// (docs/ARCHITECTURE.md §5: "transitions are governed by a per-entity-type
/// policy object... invalid transitions throw a domain exception rather
/// than silently clamping"). This is the shared default policy every
/// entity type uses unless it has a genuine reason to override it — the
/// "per-entity-type" hook is <see cref="SimulatedEntity.TransitionTo"/>
/// being virtual, not a rule that every type must reimplement this logic.
///
/// The model: Healthy/Degraded/Warning/Critical/Offline sit on a severity
/// scale (0-4). Worsening can jump straight to any higher severity — a
/// sudden failure realistically skips Degraded/Warning and goes straight
/// to Critical — but improvement can only happen by passing through
/// Recovering, which is what makes Recovering meaningful rather than
/// decorative: Critical -> Degraded directly is invalid; Critical ->
/// Recovering -> Healthy (or back to any bad state, if recovery stalls) is
/// how an entity actually gets better.
/// </summary>
public static class EntityStateTransitions
{
    private static readonly Dictionary<EntityState, int> Severity = new()
    {
        [EntityState.Healthy] = 0,
        [EntityState.Degraded] = 1,
        [EntityState.Warning] = 2,
        [EntityState.Critical] = 3,
        [EntityState.Offline] = 4,
    };

    public static bool IsValid(EntityState from, EntityState to)
    {
        if (from == to)
        {
            return false;
        }

        if (to == EntityState.Recovering)
        {
            // Only a state with something to recover from may enter Recovering.
            return from != EntityState.Healthy;
        }

        if (from == EntityState.Recovering)
        {
            // Recovery either succeeds (-> Healthy) or reveals the entity is
            // still (or newly) in a bad state (-> anything on the severity scale).
            return to == EntityState.Healthy || Severity.ContainsKey(to);
        }

        // Both endpoints are on the severity scale: only worsening is a
        // direct transition. Improvement must go through Recovering.
        return Severity.TryGetValue(from, out var fromSeverity)
            && Severity.TryGetValue(to, out var toSeverity)
            && toSeverity > fromSeverity;
    }
}
