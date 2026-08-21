using Atlas.Modules.Incidents.ResilienceLab;
using Microsoft.Extensions.Logging.Abstractions;

namespace Atlas.UnitTests;

/// <summary>
/// Verifies the actual composition <see cref="CommandCenterResiliencePipeline"/>'s
/// doc comment claims: a transient failure propagates out (so
/// MassTransit's own retry middleware can act on it), while a *circuit-open*
/// failure is caught by the fallback and never reaches the delegate at
/// all. This is the riskiest hand-assembled part of Stage 9 — worth
/// verifying directly against Polly rather than only trusting it works
/// via a live end-to-end run.
/// </summary>
public class CommandCenterResiliencePipelineTests
{
    private static CommandCenterResiliencePipeline CreatePipeline(out ResilienceLabStatusTracker status)
    {
        status = new ResilienceLabStatusTracker();
        return new CommandCenterResiliencePipeline(status, NullLogger<CommandCenterResiliencePipeline>.Instance);
    }

    [Fact]
    public async Task A_single_transient_failure_propagates_out_uncaught()
    {
        var pipeline = CreatePipeline(out _);

        await Assert.ThrowsAsync<CommandCenterUnavailableException>(() =>
            pipeline.Pipeline.ExecuteAsync<CommandCenterCallOutcome>(_ => throw new CommandCenterUnavailableException("simulated")).AsTask());
    }

    [Fact]
    public async Task A_successful_call_returns_Notified_and_never_trips_the_circuit()
    {
        var pipeline = CreatePipeline(out var status);

        var outcome = await pipeline.Pipeline.ExecuteAsync(_ => ValueTask.FromResult(CommandCenterCallOutcome.Notified));

        Assert.Equal(CommandCenterCallOutcome.Notified, outcome);
        Assert.Equal("Closed", status.CircuitState);
    }

    [Fact]
    public async Task Repeated_failures_open_the_circuit_and_subsequent_calls_fall_back_without_invoking_the_delegate()
    {
        var pipeline = CreatePipeline(out var status);

        // MinimumThroughput=4, FailureRatio=0.5 (CommandCenterResiliencePipeline's
        // config) — 4 straight failures is throughput 4 at ratio 1.0, enough to trip it.
        for (var i = 0; i < 4; i++)
        {
            await Assert.ThrowsAsync<CommandCenterUnavailableException>(() =>
                pipeline.Pipeline.ExecuteAsync<CommandCenterCallOutcome>(_ => throw new CommandCenterUnavailableException("simulated")).AsTask());
        }

        Assert.Equal("Open", status.CircuitState);
        Assert.Equal(1, status.CircuitOpenedCount);

        // The delegate must not even run once the circuit is open — a
        // sentinel that would fail the test if ExecuteAsync reached it.
        var delegateInvoked = false;
        var outcome = await pipeline.Pipeline.ExecuteAsync(_ =>
        {
            delegateInvoked = true;
            return ValueTask.FromResult(CommandCenterCallOutcome.Notified);
        });

        Assert.False(delegateInvoked);
        Assert.Equal(CommandCenterCallOutcome.FallbackEscalation, outcome);
        Assert.Equal(1, status.FallbacksTriggered);
    }
}
