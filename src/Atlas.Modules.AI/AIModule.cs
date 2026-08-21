using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.AI;

/// <summary>
/// The module's composition entry point (docs/ARCHITECTURE.md §6, same
/// pattern as every other module's AddXModule). Deliberately does NOT
/// register <c>IChatClient</c> itself — building one means picking a
/// concrete provider and reading host configuration for its endpoint,
/// model, and (since Stage 14) API key, none of which this module should
/// know about. <c>Atlas.Api</c>'s composition root registers <c>IChatClient</c>
/// (wrapped with <c>UseFunctionInvocation()</c>) before calling
/// <see cref="AddAIModule"/> — this module just consumes whatever
/// <c>IChatClient</c> it finds in the container, the same way it already
/// only knows Modules.Simulation/Incidents/Interventions by their
/// interfaces, never their concrete backing stores.
/// </summary>
public static class AIModule
{
    /// <summary>
    /// <paramref name="aiEnabled"/> is Stage 14's addition
    /// (docs/adr/0013-hosted-ai-configuration.md): the caller has already
    /// decided, from configuration, whether a real <c>IChatClient</c> is
    /// registered — this module never inspects configuration itself
    /// (docs/ARCHITECTURE.md §6, same boundary as every other module).
    /// When <see langword="false"/> — the expected default in a hosted
    /// deployment with no AI endpoint configured — <see cref="IIncidentCommanderService"/>
    /// resolves to <see cref="AIUnavailableIncidentCommanderService"/>
    /// instead of a broken attempt to resolve a real <c>IChatClient</c>
    /// that was never registered (which would surface as an opaque DI
    /// resolution failure at first use, not a clear operator-facing
    /// message).
    /// </summary>
    public static IServiceCollection AddAIModule(this IServiceCollection services, bool aiEnabled)
    {
        if (!aiEnabled)
        {
            services.AddSingleton<IIncidentCommanderService, AIUnavailableIncidentCommanderService>();
            return services;
        }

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
