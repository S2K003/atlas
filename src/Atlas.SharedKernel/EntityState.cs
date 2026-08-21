namespace Atlas.SharedKernel;

/// <summary>
/// The common state-machine states every simulated entity moves through
/// (docs/DOMAIN_SPEC.md "Entity States", docs/ARCHITECTURE.md §5). Valid
/// transitions between these are governed by <see cref="EntityStateTransitions"/>,
/// not by callers checking this enum directly.
/// </summary>
public enum EntityState
{
    Healthy,
    Degraded,
    Warning,
    Critical,
    Offline,
    Recovering,
}
