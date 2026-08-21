using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.Interventions;

/// <summary>Composition entry point for the Interventions module (docs/ARCHITECTURE.md §6).</summary>
public static class InterventionsModule
{
    /// <summary>
    /// Registers <see cref="IInterventionStore"/> as itself; callers that
    /// should only ever propose (<c>Atlas.Modules.AI</c>) must be given
    /// <see cref="IInterventionProposer"/> specifically at their own
    /// registration/injection site, not resolved generically from here —
    /// see <see cref="IInterventionProposer"/>'s doc comment.
    /// </summary>
    public static IServiceCollection AddInterventionsModule(this IServiceCollection services)
    {
        services.AddSingleton<IInterventionStore, InMemoryInterventionStore>();
        services.AddSingleton<IInterventionProposer>(sp => sp.GetRequiredService<IInterventionStore>());

        return services;
    }
}
