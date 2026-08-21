using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.AI;

/// <summary>
/// The module's composition entry point (docs/ARCHITECTURE.md §6, same
/// pattern as every other module's AddXModule). Deliberately does NOT
/// register <c>IChatClient</c> — building one means picking a concrete
/// provider (Ollama, via <c>Microsoft.Extensions.AI.OpenAI</c> pointed at
/// its OpenAI-compatible endpoint, per ADR-012) and reading host
/// configuration for its base URL and model name, neither of which this
/// module should know about. <c>Atlas.Api</c>'s composition root registers
/// <c>IChatClient</c> itself (wrapped with <c>UseFunctionInvocation()</c>)
/// before calling <see cref="AddAIModule"/> — this module just consumes
/// whatever <c>IChatClient</c> it finds in the container, the same way it
/// already only knows Modules.Simulation/Incidents/Interventions by their
/// interfaces, never their concrete backing stores.
/// </summary>
public static class AIModule
{
    public static IServiceCollection AddAIModule(this IServiceCollection services)
    {
        // Scoped, not singleton: IncidentCommanderTools depends on
        // IReplayService, which is itself scoped (see its own doc comment
        // — it takes a plain constructor-injected DbContext, safe only
        // from a real per-request scope). A singleton here would either
        // capture a scoped dependency (a DI validation error in
        // Development, per Atlas.ServiceDefaults) or silently hold a
        // stale DbContext forever. One Incident Commander conversation
        // naturally maps to one HTTP request anyway.
        services.AddScoped<IncidentCommanderTools>();
        services.AddScoped<IIncidentCommanderService, IncidentCommanderService>();
        return services;
    }
}
