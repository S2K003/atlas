using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Atlas.Modules.Simulation;

/// <summary>
/// The simulation engine's OpenTelemetry sources (docs/ARCHITECTURE.md
/// §12: "simulation engine" is explicitly one of the things OTel must
/// cover). Names are registered with the tracer/meter providers in
/// Atlas.ServiceDefaults, by string literal — see that project's doc
/// comment for why it doesn't reference this one directly.
///
/// <see cref="ActivitySource"/> and <see cref="Meter"/> are BCL types
/// (<c>System.Diagnostics</c> / <c>System.Diagnostics.Metrics</c>) — no
/// NuGet package needed here; only the host project that actually
/// exports telemetry (Atlas.ServiceDefaults) needs the OpenTelemetry SDK
/// packages.
/// </summary>
public static class SimulationTelemetry
{
    public const string Name = "Atlas.Simulation";

    public static readonly ActivitySource ActivitySource = new(Name);
    private static readonly Meter Meter = new(Name);

    /// <summary>docs/DOMAIN_SPEC.md "Metrics to Track": simulation events/sec (aggregate this counter's rate; tagged by event type).</summary>
    public static readonly Counter<long> EventsPublished = Meter.CreateCounter<long>(
        "atlas.simulation.events_published", description: "Domain events published from the tick loop, by event type.");

    /// <summary>docs/DOMAIN_SPEC.md "Metrics to Track": average processing latency (p50/p95/p99 — a histogram is what makes percentiles possible).</summary>
    public static readonly Histogram<double> TickDuration = Meter.CreateHistogram<double>(
        "atlas.simulation.tick_duration", unit: "ms", description: "Wall-clock time to process one simulation tick, including cascade propagation.");
}
