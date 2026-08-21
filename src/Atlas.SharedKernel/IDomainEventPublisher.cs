namespace Atlas.SharedKernel;

/// <summary>
/// The in-process event channel every module publishes domain events
/// through by default (ADR-002). Whether a given event is *also* published
/// durably via a broker is a separate decision made per-event once a
/// broker exists (ADR-006, Stage 5-9) — this interface only covers the
/// in-process path.
/// </summary>
public interface IDomainEventPublisher
{
    public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default) where TEvent : IDomainEvent;
}
