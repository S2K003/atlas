using Microsoft.Extensions.Logging;
using Polly;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>What a pipeline execution actually did — <see cref="CommandCenterNotificationConsumer"/> uses this to decide which telemetry counter to bump.</summary>
public enum CommandCenterCallOutcome
{
    Notified,
    FallbackEscalation,
}

/// <summary>
/// Registered singleton, deliberately — MassTransit constructs a fresh
/// <see cref="CommandCenterNotificationConsumer"/> instance *per message*
/// (its default lifetime), but a circuit breaker only means anything if
/// its failure count is shared *across* messages. Injecting this
/// singleton (holding the one long-lived <see cref="ResiliencePipeline{TResult}"/>)
/// into a transient consumer is what makes "N consecutive failures trips
/// the circuit for the next M seconds" actually true across the whole
/// message stream, not reset back to zero on every delivery.
///
/// Layering, outermost to innermost (Polly composes strategies in the
/// order they're added to the builder — first added is outermost):
/// <list type="number">
/// <item><b>Fallback</b> — only for <see cref="BrokenCircuitException"/>: when the
/// circuit is open, degrade instead of failing. Deliberately does <i>not</i>
/// handle the underlying <see cref="CommandCenterUnavailableException"/> —
/// a transient failure needs to propagate out so MassTransit's own
/// <c>UseMessageRetry</c> middleware (configured in Program.cs) can retry
/// it; swallowing every failure here would mean retry never triggers.</item>
/// <item><b>Circuit breaker</b> — counts failures (any exception, including
/// a timeout from the strategy below); opens after a threshold, giving
/// every message a fast, cheap failure instead of each one paying the
/// full timeout during a real outage.</item>
/// <item><b>Timeout</b> — wraps the actual <see cref="CommandCenterClient"/>
/// call so <see cref="ResilienceFaultMode.Timeout"/> (a call that never
/// returns) can't hang a message indefinitely.</item>
/// </list>
///
/// <b>Live-verified emergent behavior worth knowing</b>: because
/// <c>UseMessageRetry</c>'s retries (Program.cs) happen in-process, one
/// message's own retry attempts feed this same shared circuit breaker —
/// with <c>MinimumThroughput = 4</c> against a 5-retry policy, a single
/// persistently-failing message is *usually* enough to trip the circuit
/// partway through its own retry sequence, after which its remaining
/// attempts are rescued by the fallback instead of exhausting into
/// MassTransit's dead-letter (<c>_error</c>) queue. Confirmed live both
/// ways: with this threshold, sustained failure essentially never
/// reaches the DLQ; temporarily raising <c>MinimumThroughput</c> far
/// above the retry count (disabling the circuit breaker's rescue) let a
/// message exhaust its retries and land in <c>command-center-notifications_error</c>
/// exactly as MassTransit's own dead-lettering promises, confirming the
/// underlying mechanism is real, not just unreachable given how these
/// two patterns compose here. Read as a division of labor, not a
/// conflict: the circuit breaker is tuned to catch a *sustained* outage
/// fast (its actual job); a message that fails only *sometimes*, without
/// ever pushing the shared failure ratio over the threshold, is exactly
/// the poison-message case the DLQ is for instead.
/// </summary>
public sealed class CommandCenterResiliencePipeline
{
    public ResiliencePipeline<CommandCenterCallOutcome> Pipeline { get; }

    public CommandCenterResiliencePipeline(ResilienceLabStatusTracker status, ILogger<CommandCenterResiliencePipeline> logger)
    {
        Pipeline = new ResiliencePipelineBuilder<CommandCenterCallOutcome>()
            .AddFallback(new Polly.Fallback.FallbackStrategyOptions<CommandCenterCallOutcome>
            {
                ShouldHandle = new PredicateBuilder<CommandCenterCallOutcome>().Handle<BrokenCircuitException>(),
                FallbackAction = _ => Outcome.FromResultAsValueTask(CommandCenterCallOutcome.FallbackEscalation),
                OnFallback = args =>
                {
                    ResilienceLabTelemetry.FallbacksTriggered.Add(1);
                    status.RecordFallbackTriggered();
                    logger.LogWarning(
                        "Command Center circuit is open — notification handled via fallback (manual escalation needed).");
                    return default;
                },
            })
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<CommandCenterCallOutcome>
            {
                ShouldHandle = new PredicateBuilder<CommandCenterCallOutcome>().Handle<Exception>(),
                FailureRatio = 0.5,
                MinimumThroughput = 4,
                SamplingDuration = TimeSpan.FromSeconds(30),
                BreakDuration = TimeSpan.FromSeconds(15),
                OnOpened = args =>
                {
                    ResilienceLabTelemetry.CircuitOpened.Add(1);
                    status.RecordCircuitOpened();
                    logger.LogWarning("Command Center circuit breaker opened for {BreakDuration}.", args.BreakDuration);
                    return default;
                },
                OnClosed = _ =>
                {
                    ResilienceLabTelemetry.CircuitClosed.Add(1);
                    status.RecordCircuitClosed();
                    logger.LogInformation("Command Center circuit breaker closed — calls resuming normally.");
                    return default;
                },
            })
            .AddTimeout(TimeSpan.FromSeconds(3))
            .Build();
    }
}
