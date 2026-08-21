using Atlas.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Atlas.Modules.Incidents;

/// <summary>Composition entry point for the Incidents module (docs/ARCHITECTURE.md §6).</summary>
public static class IncidentsModule
{
    public static IServiceCollection AddIncidentsModule(this IServiceCollection services)
    {
        services.AddSingleton<IIncidentStore, InMemoryIncidentStore>();
        services.AddSingleton<IncidentDetector>();

        // Same handler instance registered against both event types it
        // reacts to — matches SimulationModule's reasoning for why this
        // is singleton, not scoped: the publisher resolves handlers from
        // the root provider outside any request/DI scope.
        services.AddSingleton<IDomainEventHandler<EntityStateChangedEvent>>(sp => sp.GetRequiredService<IncidentDetector>());
        services.AddSingleton<IDomainEventHandler<WorldTickedEvent>>(sp => sp.GetRequiredService<IncidentDetector>());

        // Stage 9's Resilience Lab (ADR-006) — singleton for the same
        // root-provider reason as everything else registered here;
        // IPublishEndpoint itself is safe to hold long-term (MassTransit
        // registers it as a lightweight singleton facade over the bus).
        services.AddSingleton<CommandCenterNotificationCounter>();
        services.AddSingleton<ICommandCenterNotificationCounter>(sp => sp.GetRequiredService<CommandCenterNotificationCounter>());
        services.AddSingleton<IDomainEventHandler<IncidentDetectedEvent>, CommandCenterNotificationPublisher>();

        return services;
    }
}
