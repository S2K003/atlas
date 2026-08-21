using Atlas.Modules.Incidents;
using Atlas.Modules.Incidents.ResilienceLab;
using MassTransit;

namespace Atlas.Api.ResilienceLab;

/// <summary>
/// Consumes <see cref="CommandCenterNotification"/> — MassTransit's
/// resilience surface for this message type is configured on its
/// receive endpoint (Program.cs: retry+backoff, bulkhead via
/// <c>ConcurrentMessageLimit</c>, backpressure via <c>PrefetchCount</c>),
/// while the finer-grained per-call resilience (timeout, circuit
/// breaker, fallback) lives in <see cref="CommandCenterResiliencePipeline"/>
/// — see its doc comment for exactly how those two layers divide the
/// work without fighting each other.
///
/// A new instance per message (MassTransit's default consumer
/// lifetime) — everything that needs to be *shared* across messages
/// (the resilience pipeline's circuit state, the idempotency store) is
/// injected as an already-registered singleton, not held here.
/// </summary>
public sealed class CommandCenterNotificationConsumer(
    CommandCenterClient client,
    IIdempotencyStore idempotencyStore,
    CommandCenterResiliencePipeline resilience,
    ResilienceLabStatusTracker status) : IConsumer<CommandCenterNotification>
{
    public async Task Consume(ConsumeContext<CommandCenterNotification> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var notification = context.Message;

        // Idempotent consumer (ROADMAP.md's Stage 9 checklist): keyed on
        // the *domain* IncidentId, not MassTransit's transport-level
        // MessageId — a redelivery of the exact same broker message and
        // two independent publishes for the same incident should both be
        // recognized as "already notified", and only the domain key
        // means both.
        if (!idempotencyStore.TryBeginProcessing(notification.IncidentId))
        {
            ResilienceLabTelemetry.DuplicatesSkipped.Add(1);
            status.RecordDuplicateSkipped();
            return;
        }

        try
        {
            var outcome = await resilience.Pipeline.ExecuteAsync(
                async cancellationToken =>
                {
                    await client.NotifyAsync(notification, cancellationToken).ConfigureAwait(false);
                    return CommandCenterCallOutcome.Notified;
                },
                context.CancellationToken).ConfigureAwait(false);

            // Reaching here means the pipeline didn't throw — either a
            // real success, or the fallback path (circuit open), both of
            // which count as "handled": mark completed either way so a
            // *later, genuine* duplicate delivery for this same incident
            // is correctly skipped, not silently retried into it.
            idempotencyStore.MarkCompleted(notification.IncidentId);

            if (outcome == CommandCenterCallOutcome.Notified)
            {
                ResilienceLabTelemetry.NotificationsSucceeded.Add(1);
                status.RecordNotificationSucceeded();
            }

            // CommandCenterCallOutcome.FallbackEscalation already recorded
            // its own telemetry (ResilienceLabTelemetry.FallbacksTriggered)
            // inside the pipeline's OnFallback callback.
        }
        catch
        {
            // The pipeline exhausted its own recovery (this is a genuine
            // transient failure, not a circuit-open fallback — see
            // CommandCenterResiliencePipeline's doc comment for why only
            // BrokenCircuitException gets swallowed into a fallback).
            // Clear the in-progress mark so MassTransit's retry of this
            // *same* delivery (UseMessageRetry, Program.cs) is actually
            // allowed to retry instead of being skipped as "already
            // processed" — the bug this three-state store exists to
            // avoid (see IIdempotencyStore's doc comment).
            idempotencyStore.MarkFailed(notification.IncidentId);
            throw;
        }
    }
}
