using Atlas.SharedKernel;

namespace Atlas.UnitTests.Testing;

/// <summary>A hand-written test double instead of a mocking library — no mocking library is in the stack yet (docs/ARCHITECTURE.md §2 names none), and this is simple enough not to need one.</summary>
internal sealed class RecordingDomainEventPublisher : IDomainEventPublisher
{
    public List<IDomainEvent> Published { get; } = [];

    public Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default) where TEvent : IDomainEvent
    {
        Published.Add(domainEvent);
        return Task.CompletedTask;
    }
}
