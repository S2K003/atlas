using System.ClientModel;
using Atlas.Api;
using Atlas.Api.Hubs;
using Atlas.Api.ResilienceLab;
using Atlas.Modules.AI;
using Atlas.Modules.Incidents;
using Atlas.Modules.Incidents.ResilienceLab;
using Atlas.Modules.Interventions;
using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;
using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;
using Atlas.SharedKernel.RealTime;
using MassTransit;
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
builder.Services.AddAIModule();

// Stage 10 (AI, ADR-012) — Ollama's OpenAI-compatible endpoint, entirely
// local: no external API key, no per-token cost, no data leaving this
// machine, at the cost of a less capable model than a frontier cloud one
// (mitigated by the eval harness — see docs/adr/0012-local-llm-via-ollama.md's
// Consequences). Both the endpoint and model name come from configuration
// (appsettings.Development.json's "Ollama" section), never hardcoded — the
// ADR is explicit that swapping models is meant to be a config change.
var ollamaBaseUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/v1";
var ollamaModel = builder.Configuration["Ollama:Model"] ?? "qwen3:8b";

var ollamaChatClient = new OpenAIClient(
        new ApiKeyCredential("ollama"), // Ollama ignores the key's value, but the SDK requires a non-empty one — this is not a secret.
        new OpenAIClientOptions { Endpoint = new Uri(ollamaBaseUrl) })
    .GetChatClient(ollamaModel)
    .AsIChatClient();

builder.Services
    .AddChatClient(ollamaChatClient)
    // Lets the model actually call IncidentCommanderTools' methods when it
    // asks to — without this middleware, tool_calls would come back in the
    // response for Atlas.Api to (not) do anything with.
    .UseFunctionInvocation()
    // docs/ARCHITECTURE.md §12 — AI calls get traced like every other
    // cross-cutting concern (Atlas.ServiceDefaults' "Atlas.AI" source).
    .UseOpenTelemetry(sourceName: "Atlas.AI");

// ADR-011 (interim): the tick loop runs here, in the same process as the
// SignalR hub, since there's no broker yet to carry events between
// processes. AddSimulationEngine also registers the hosted service that
// actually ticks the world.
builder.Services.AddSimulationEngine(builder.Configuration);

builder.Services.AddSignalR();

// WorldHubBroadcastHandler depends on WorldHub (an Atlas.Api type), so it
// registers here rather than inside AddSimulationEngine — see its own
// doc comment for why that boundary matters.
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
