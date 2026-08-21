namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>
/// Stage 9's failure-injection modes (ROADMAP.md: "latency, failures,
/// timeouts... — simulation/local scope only"), applied to
/// <see cref="CommandCenterClient"/>'s simulated call — this app never
/// touches real infrastructure (CLAUDE.md), so "failure injection" here
/// means toggling this in-process switch, not attacking anything real.
/// </summary>
public enum ResilienceFaultMode
{
    /// <summary>The simulated call succeeds normally.</summary>
    None,

    /// <summary>The call throws <see cref="CommandCenterUnavailableException"/> with probability <see cref="IResilienceFaultInjector.FailureRate"/> — the "dependency failure" case, and what feeds the circuit breaker.</summary>
    Exception,

    /// <summary>The call never returns — Polly's timeout strategy is what actually cuts it off.</summary>
    Timeout,

    /// <summary>The call succeeds but only after <see cref="IResilienceFaultInjector.Latency"/> — useful for seeing backpressure/bulkhead limits bite without full failures.</summary>
    Latency,
}
