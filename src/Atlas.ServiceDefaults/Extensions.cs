using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.ServiceDiscovery;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// Shared OTel/health-check/resilience wiring every hosted project takes
/// a reference to (docs/ARCHITECTURE.md §12, ADR-008) — the standard
/// Aspire `AddServiceDefaults()` pattern (this file started from the
/// `aspire-servicedefaults` template), extended with the sources/meters
/// this project's modules actually emit: EF Core instrumentation (every
/// module's DbContext), and the "Atlas.Simulation"/"Atlas.Incidents"
/// ActivitySource/Meter names Modules.Simulation and Modules.Incidents
/// own (string-literal-matched, not a shared constant — this project
/// deliberately has no reference to either module; see
/// EntityInitialCondition's doc comment for the same reasoning applied
/// elsewhere).
///
/// Namespaced under Microsoft.Extensions.Hosting (Aspire's own
/// convention) so <c>AddServiceDefaults()</c> is available in any
/// Program.cs without an extra <c>using</c> — every project already has
/// this namespace implicit.
/// </summary>
public static class Extensions
{
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();

        // .NET's generic host registers a Windows Event Log logging
        // provider by default on Windows — meant for actual Windows
        // Services, not a local dev/learning web app that already logs
        // through OpenTelemetry + console. Harmless on its own, but
        // Stage 9's MassTransit-hosted bus logs a message while stopping
        // (MassTransitBus.StopAsync), and on this host that can race
        // against the EventLog provider's own shutdown — filtering it
        // out here (not needed for anything ATLAS does) sidesteps that
        // entirely rather than fighting hosted-service disposal order.
        // The by-category-string overload of AddFilter doesn't touch
        // this (it filters *categories*, not providers) — this is the
        // by-provider-type overload, the one that actually works. Only
        // registered on Windows in the first place, so only guarded here
        // on Windows — this project targets every OS Aspire/ASP.NET
        // Core does, not just this one dev machine's.
        if (OperatingSystem.IsWindows())
        {
            builder.Logging.AddFilter<Microsoft.Extensions.Logging.EventLog.EventLogLoggerProvider>(level => false);
        }

        builder.AddDefaultHealthChecks();

        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });

        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    // Custom simulation/incident metrics — docs/DOMAIN_SPEC.md
                    // "Metrics to Track": simulation events/sec, tick
                    // latency, incidents detected.
                    .AddMeter("Atlas.Simulation")
                    .AddMeter("Atlas.Incidents")
                    // Stage 9's Resilience Lab — retry/circuit-breaker/
                    // fallback counters, plus MassTransit's own built-in
                    // meter (message counts, consume duration).
                    .AddMeter("Atlas.ResilienceLab")
                    .AddMeter("MassTransit");
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource(builder.Environment.ApplicationName)
                    // The simulation tick loop's own spans (docs/ARCHITECTURE.md
                    // §12: "simulation engine" is one of the things OTel
                    // must cover here).
                    .AddSource("Atlas.Simulation")
                    // MassTransit's built-in tracing — publish/consume
                    // spans for CommandCenterNotification, correlated
                    // with the causing IncidentDetectedEvent's span via
                    // the same trace context (docs/ARCHITECTURE.md §12:
                    // "the message broker" is explicitly one of the
                    // things OTel must cover).
                    .AddSource("MassTransit")
                    // Stage 10's AI Incident Commander — the source name
                    // passed to Microsoft.Extensions.AI's own
                    // UseOpenTelemetry() chat-client middleware
                    // (Atlas.Api/Program.cs), which emits standard
                    // gen_ai.* spans per model call, tool call included.
                    .AddSource("Atlas.AI")
                    .AddAspNetCoreInstrumentation(tracing =>
                        // Exclude health check requests from tracing — noise, not signal.
                        tracing.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath))
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation();
            });

        builder.AddOpenTelemetryExporters();

        return builder;
    }

    private static TBuilder AddOpenTelemetryExporters<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        if (useOtlpExporter)
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    /// <summary>
    /// Maps /health (every registered check — modules' DB connections
    /// included) and /alive (just the "self" liveness check above).
    /// Replaces a host's own manual <c>app.MapHealthChecks("/health")</c>
    /// call — calling both would double-register the route.
    ///
    /// /alive is mapped in every environment; /health stays
    /// Development-only (the original .NET Aspire ServiceDefaults
    /// template default, unchanged): its response includes each failed
    /// dependency's exception detail (see <see cref="AddDefaultHealthChecks{TBuilder}"/>'s
    /// registered checks — e.g. a DB connection string's host/port),
    /// which is fine to expose to a developer hitting it locally but not
    /// to whoever can reach an unauthenticated production endpoint.
    /// Before Stage 14 (docs/CHANGELOG.md) that same gate also covered
    /// /alive, which meant NEITHER endpoint existed outside Development —
    /// fine while nothing ran anywhere else, but a real gap once
    /// something does: a hosted platform's own health probe (Fly.io/
    /// Railway/Render/Azure Container Apps all support one) needs a
    /// reachable path to point at, and /alive — bare "is the process up",
    /// no dependency detail — is exactly the endpoint meant for that.
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
        {
            Predicate = r => r.Tags.Contains("live"),
        });

        if (app.Environment.IsDevelopment())
        {
            app.MapHealthChecks(HealthEndpointPath);
        }

        return app;
    }
}
