using System.ClientModel;
using Atlas.Api;
using Atlas.Api.Hubs;
using Atlas.Api.ResilienceLab;
using Atlas.Modules.AI;
using Atlas.Modules.Incidents;
using Atlas.Modules.Incidents.ResilienceLab;
using Atlas.Modules.Interventions;
using Atlas.Modules.Scenarios;
using Atlas.Modules.Scenarios.Infrastructure;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Events;
using Atlas.Modules.Simulation.Infrastructure;
using Atlas.SharedKernel;
using Atlas.SharedKernel.RealTime;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using OpenAI;

var builder = WebApplication.CreateBuilder(args);

// OpenTelemetry, health checks, service discovery, HTTP resilience —
// docs/ARCHITECTURE.md §12, ADR-008. Call this before any module
// registration so instrumentation is in place for everything that follows.
builder.AddServiceDefaults();

// Add services to the container.
// Each module owns its own composition entry point (AddXModule) and is
// wired up here, in the composition root, per docs/ARCHITECTURE.md §6 —
// Atlas.Api never reaches into a module's internals directly.
builder.Services.AddSimulationModule(builder.Configuration);
builder.Services.AddScenariosModule(builder.Configuration);
builder.Services.AddIncidentsModule();
builder.Services.AddInterventionsModule();

// Stage 10 (AI, ADR-012) picked Ollama's local OpenAI-compatible endpoint
// as the concrete provider for local dev: no external API key, no
// per-token cost, no data leaving this machine (mitigated tradeoff: a
// less capable model than a frontier cloud one — see
// docs/adr/0012-local-llm-via-ollama.md's Consequences).
//
// Stage 14 (docs/adr/0013-hosted-ai-configuration.md) generalizes the
// *configuration* one level further: "Ai:BaseUrl" is deliberately blank
// by default (present only in appsettings.Development.json, never in
// appsettings.json or committed anywhere for a hosted environment) —
// CLAUDE.md's "assume AI will not be used in the hosted version". If
// it's blank, no IChatClient is registered at all, and AddAIModule's
// aiEnabled:false path takes over so /api/ai/ask fails with a clear
// message instead of an opaque DI error or a hung request against an
// unreachable localhost. Filling in "Ai:BaseUrl" (plus "Ai:Model" and,
// for a real cloud provider, "Ai:ApiKey") later — Ollama's, or any other
// OpenAI-compatible chat completions endpoint — is a configuration
// change only, exactly as ADR-012 originally promised: nothing above the
// IChatClient boundary changes.
var aiBaseUrl = builder.Configuration["Ai:BaseUrl"];
var aiEnabled = !string.IsNullOrWhiteSpace(aiBaseUrl);

if (aiEnabled)
{
    var aiModel = builder.Configuration["Ai:Model"] ?? "qwen3:8b";
    // Ollama ignores the key's value but the SDK requires a non-empty
    // one; a real cloud provider needs its actual key here instead —
    // "Ai:ApiKey" is the slot for it (docs/adr/0013-hosted-ai-configuration.md).
    var aiApiKey = builder.Configuration["Ai:ApiKey"] ?? "unused-local-placeholder";

    var chatClient = new OpenAIClient(
            new ApiKeyCredential(aiApiKey),
            new OpenAIClientOptions { Endpoint = new Uri(aiBaseUrl!) })
        .GetChatClient(aiModel)
        .AsIChatClient();

    builder.Services
        .AddChatClient(chatClient)
        // Lets the model actually call IncidentCommanderTools' methods
        // when it asks to — without this middleware, tool_calls would
        // come back in the response for Atlas.Api to (not) do anything with.
        .UseFunctionInvocation()
        // docs/ARCHITECTURE.md §12 — AI calls get traced like every other
        // cross-cutting concern (Atlas.ServiceDefaults' "Atlas.AI" source).
        .UseOpenTelemetry(sourceName: "Atlas.AI");
}

builder.Services.AddAIModule(aiEnabled);

// ADR-011 (interim): the tick loop runs here, in the same process as the
// SignalR hub, since there's no broker yet to carry events between
// processes. AddSimulationEngine also registers the hosted service that
// actually ticks the world.
builder.Services.AddSimulationEngine(builder.Configuration);

// Stage 14 follow-up (docs/CHANGELOG.md) — same reasoning as Atlas.Web's
// own circuit hub tightening: WorldHub/IncidentHub connections cross the
// same public-internet-plus-hosting-proxy hop, and IncidentHub in
// particular can go quiet for long stretches between incidents with no
// server-to-client traffic at all, the same idle profile that turned out
// to matter for Atlas.Web's own connection.
builder.Services.AddSignalR(options =>
{
    options.KeepAliveInterval = TimeSpan.FromSeconds(5);
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(15);
});

// WorldHubBroadcastHandler depends on WorldHub (an Atlas.Api type), so it
// registers here rather than inside AddSimulationEngine — see its own
// doc comment for why that boundary matters. RecentEventBuffer (Stage 14)
// is shared, singleton state between WorldHubBroadcastHandler (writer)
// and WorldHub.GetRecentEvents (reader) — a single shared instance
// regardless of the fact WorldHubBroadcastHandler itself is registered
// (and thus constructed) once per IDomainEventHandler<T> interface below.
builder.Services.AddSingleton<RecentEventBuffer>();
builder.Services.AddSingleton<IDomainEventHandler<PowerGeneratedEvent>, WorldHubBroadcastHandler>();
builder.Services.AddSingleton<IDomainEventHandler<PowerFailureEvent>, WorldHubBroadcastHandler>();
builder.Services.AddSingleton<IDomainEventHandler<PowerRestoredEvent>, WorldHubBroadcastHandler>();
builder.Services.AddSingleton<IDomainEventHandler<EntityStateChangedEvent>, WorldHubBroadcastHandler>();

// IncidentHubBroadcastHandler depends on IncidentHub, same reasoning.
builder.Services.AddSingleton<IDomainEventHandler<IncidentDetectedEvent>, IncidentHubBroadcastHandler>();
builder.Services.AddSingleton<IDomainEventHandler<IncidentResolvedEvent>, IncidentHubBroadcastHandler>();

// Stage 9 (Resilience Lab, ADR-006) — a real broker, not the in-process
// mediator, specifically because this is what the lab demonstrates
// resilience patterns against. See ResilienceLab/CommandCenterResiliencePipeline.cs
// for how MassTransit's own retry/bulkhead/backpressure middleware
// (configured on the receive endpoint below) layers with Polly's
// timeout/circuit-breaker/fallback (configured in that class).
builder.Services.AddSingleton<IResilienceFaultInjector, ResilienceFaultInjector>();
builder.Services.AddSingleton<IIdempotencyStore, IdempotencyStore>();
builder.Services.AddSingleton<ResilienceLabStatusTracker>();
builder.Services.AddSingleton<CommandCenterResiliencePipeline>();
builder.Services.AddSingleton<CommandCenterClient>();

builder.Services.AddMassTransit(x =>
{
    x.AddConsumer<CommandCenterNotificationConsumer>();

    x.UsingRabbitMq((context, cfg) =>
    {
        // Aspire (Stage 6/9's AppHost) injects this via WithReference;
        // docker-compose.yml's own RabbitMQ service matches this exact
        // connection string for anyone running that way instead.
        var connectionString = builder.Configuration.GetConnectionString("RabbitMq")
            ?? "amqp://atlas:atlas_dev@localhost:5672";
        cfg.Host(new Uri(connectionString));

        cfg.ReceiveEndpoint("command-center-notifications", e =>
        {
            // Backpressure: bound how many unacked messages RabbitMQ
            // hands this consumer at once, so a slow Command Center
            // doesn't get an unbounded flood pulled into the process.
            e.PrefetchCount = 8;

            // Bulkhead: bound concurrent processing independent of
            // prefetch, so a burst of notifications can't starve the
            // rest of Atlas.Api's thread pool.
            e.ConcurrentMessageLimit = 2;

            // Retry + exponential backoff for transient failures —
            // MassTransit's own middleware, not hand-rolled (ADR-006).
            // A message that still fails after these retries moves to
            // the "command-center-notifications_error" queue —
            // MassTransit/RabbitMQ's built-in dead-letter queue.
            e.UseMessageRetry(r => r.Exponential(5, TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(200)));

            e.ConfigureConsumer<CommandCenterNotificationConsumer>(context);
        });
    });
});

var app = builder.Build();

// Stage 14 (docs/CHANGELOG.md) — a hosted container has no shell to run
// README's local-dev `dotnet ef database update` commands by hand, so
// migrations for both modules' schemas apply automatically at startup
// instead. Best-effort, not fatal: a dev machine with no Postgres running
// yet (the common case for most of this project's history — README's
// manual-migration instructions still work too, unchanged) must still
// start up exactly as before, just with an unhealthy /health, not a
// crashed process — the same "fail closed, don't crash" philosophy
// Stage 1's health check already established.
using (var scope = app.Services.CreateScope())
{
    var migrationLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    try
    {
        await scope.ServiceProvider.GetRequiredService<SimulationDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<ScenariosDbContext>().Database.MigrateAsync();
    }
    catch (Exception ex)
    {
        migrationLogger.LogWarning(ex, "Could not apply database migrations at startup — the database may be unreachable yet. /health will report this until it is; migrations will be retried on the next restart.");
    }
}

// Configure the HTTP request pipeline.
app.UseHttpsRedirection();

app.MapGet("/", () => "Atlas.Api is running.");

// /health (every registered check — modules' DB connections included)
// and /alive (bare liveness) — Atlas.ServiceDefaults.MapDefaultEndpoints,
// not a manual app.MapHealthChecks call (that would double-register the
// route now that AddServiceDefaults already wires health checks).
app.MapDefaultEndpoints();

app.MapHub<WorldHub>(WorldHubContract.HubRoute);
app.MapHub<IncidentHub>(IncidentHubContract.HubRoute);
app.MapScenarioEndpoints();
app.MapIncidentEndpoints();
app.MapReplayEndpoints();
app.MapWhatIfEndpoints();
app.MapResilienceLabEndpoints();
app.MapAIEndpoints();
app.MapInterventionEndpoints();

// Auto-starts "Normal Day" so the dashboard shows something live
// immediately, same as Stage 2/3 did with their hardcoded PowerPlant —
// except now it's a real scenario running through the real scenario
// system, not a special-cased startup path. Looking it up by Id never
// touches Postgres (it's a built-in, matched before any query runs — see
// ScenarioRepository.FindByIdAsync), so this works even without a live
// database.
using (var scope = app.Services.CreateScope())
{
    var scenarioRepository = scope.ServiceProvider.GetRequiredService<IScenarioRepository>();
    var normalDay = await scenarioRepository.FindByIdAsync(BuiltInScenarios.NormalDay.Id)
        ?? throw new InvalidOperationException("Built-in scenario 'Normal Day' was not found.");
    scope.ServiceProvider.GetRequiredService<ScenarioRunner>().Start(normalDay);
}

app.Run();

// Exposes the top-level-statement-generated Program class to
// Atlas.IntegrationTests via WebApplicationFactory<Program> — the
// standard ASP.NET Core pattern for testing minimal-API hosts in-process.
public partial class Program { }
