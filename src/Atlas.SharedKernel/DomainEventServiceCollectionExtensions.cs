using Microsoft.Extensions.DependencyInjection;

namespace Atlas.SharedKernel;

public static class DomainEventServiceCollectionExtensions
{
    /// <summary>Registers the in-process domain event publisher. Call once from the composition root; individual modules register their own <see cref="IDomainEventHandler{TEvent}"/> implementations.</summary>
    public static IServiceCollection AddInProcessDomainEvents(this IServiceCollection services)
    {
        services.AddSingleton<IDomainEventPublisher, InProcessDomainEventPublisher>();
        return services;
    }
}
