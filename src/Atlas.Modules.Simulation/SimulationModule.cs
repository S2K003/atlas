using Atlas.Modules.Simulation.Events;
using Atlas.Modules.Simulation.Handlers;
using Atlas.Modules.Simulation.Infrastructure;
using Atlas.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Composition entry point for the Simulation module. Atlas.Api (the
/// composition root, docs/ARCHITECTURE.md §6) calls these methods and
/// never reaches into this module's internals directly — this is the
/// module's public surface.
/// </summary>
public static class SimulationModule
{
    /// <summary>Registers the module's data-access + health check (Stage 1). Used by any host that needs to read/write Simulation data or report on its health — currently Atlas.Api.</summary>
    public static IServiceCollection AddSimulationModule(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException(
                "Missing required connection string 'Postgres'. Set it via user-secrets in " +
                "development (docs/ARCHITECTURE.md §11) — see src/Atlas.Api/appsettings.Development.json " +
                "for the placeholder and instructions.");

        services.AddDbContext<SimulationDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                npgsql.MigrationsHistoryTable("__EFMigrationsHistory", SimulationDbContext.Schema)));

        services.AddHealthChecks()
            .AddDbContextCheck<SimulationDbContext>(name: "simulation-db");

        // Stage 7's replay read-side — a query service over the same
        // SimulationDbContext, unrelated to whether the tick engine
        // (AddSimulationEngine) is even running. Scoped, matching
        // SimulationDbContext's own lifetime — safe here because Minimal
        // API endpoints (its only caller) run inside a real per-request
        // DI scope, unlike EventLogHandler's situation (see its doc
        // comment).
        services.AddScoped<IReplayService, ReplayService>();

        return services;
    }

    /// <summary>
    /// Registers the tick-driven simulation engine: <see cref="ActiveSimulation"/>
    /// (Stage 4 — the swappable "currently running world," replacing
    /// Stage 2/3's fixed single-PowerPlant singleton), <see cref="ScenarioRunner"/>,
    /// and the hosted service that ticks whatever's active. Used by
    /// whichever host is running the simulation right now — Atlas.Api
    /// (ADR-011, interim: same process as the SignalR hub) and,
    /// standalone, Atlas.Workers. Not called by hosts that have no need
    /// to run a simulation world at all.
    ///
    /// Registering this alone doesn't start anything — nothing ticks
    /// until something calls <see cref="ScenarioRunner.Start"/> (Atlas.Api
    /// does this once at startup, auto-starting "Normal Day").
    /// </summary>
    public static IServiceCollection AddSimulationEngine(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddInProcessDomainEvents();

        // ISimulationClock and IDeterministicRandom are no longer
        // app-wide DI singletons — each scenario run gets its own fresh
        // clock and PRNG (seeded from that scenario's own Seed), created
        // by ScenarioRunner.Start, not resolved from the container.
        services.AddSingleton<ActiveSimulation>();
        services.AddSingleton<ScenarioRunner>();

        // Stage 8's what-if engine — stateless (WhatIfService itself
        // holds no fields), registered alongside the rest of the engine
        // since its only input is a live SimulationWorld (typically
        // ActiveSimulation.CurrentWorld), not because it touches the tick
        // loop itself.
        services.AddSingleton<IWhatIfService, WhatIfService>();

        // Stage 10 — the live-world counterpart to WhatIfService's
        // disposable clones; see ILiveInterventionApplier's doc comment.
        services.AddSingleton<ILiveInterventionApplier, LiveInterventionApplier>();

        // Singleton, not scoped: IDomainEventPublisher is itself a
        // singleton holding the root IServiceProvider (registered by
        // AddInProcessDomainEvents above), and Atlas.Workers' tick loop has
        // no ambient request/DI scope to resolve a scoped service from —
        // resolving a scoped service from the root provider throws under
        // ASP.NET Core's default (Development-time) scope validation. A
        // future handler that genuinely needs per-operation scoping (e.g.
        // one that opens a DbContext) will need to create its own scope
        // via IServiceScopeFactory rather than being registered scoped
        // here. This one is stateless, so singleton is simply correct.
        services.AddSingleton<IDomainEventHandler<PowerGeneratedEvent>, LogSimulationEventsHandler>();
        services.AddSingleton<IDomainEventHandler<PowerFailureEvent>, LogSimulationEventsHandler>();
        services.AddSingleton<IDomainEventHandler<PowerRestoredEvent>, LogSimulationEventsHandler>();

        // Stage 7's durable event log — one open-generic registration
        // covers every event type published anywhere in the app,
        // including Modules.Incidents' events. Singleton (not scoped) for
        // the same root-provider reason as the handlers above; unlike
        // them it isn't stateless, so it manages its own DbContext scope
        // internally instead — see EventLogHandler's doc comment.
        services.AddSingleton(typeof(IDomainEventHandler<>), typeof(EventLogHandler<>));

        services.AddHostedService<SimulationTickService>();

        return services;
    }
}
