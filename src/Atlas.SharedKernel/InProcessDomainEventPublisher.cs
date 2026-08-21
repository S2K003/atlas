using Microsoft.Extensions.DependencyInjection;

namespace Atlas.SharedKernel;

/// <summary>
/// Resolves <see cref="IDomainEventHandler{TEvent}"/> instances from DI and
/// invokes each in registration order. Deliberately hand-rolled instead of
/// pulling in a mediator library (docs/ARCHITECTURE.md §2 names no such
/// package): this is the whole mechanism a library like that provides for
/// this use case, and writing it once is more instructive than importing
/// it opaquely. Revisit only if this genuinely stops being enough — not
/// pre-emptively.
/// </summary>
public sealed class InProcessDomainEventPublisher(IServiceProvider serviceProvider) : IDomainEventPublisher
{
    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default) where TEvent : IDomainEvent
    {
        var handlers = serviceProvider.GetServices<IDomainEventHandler<TEvent>>();

        foreach (var handler in handlers)
        {
            await handler.HandleAsync(domainEvent, cancellationToken).ConfigureAwait(false);
        }
    }
}
