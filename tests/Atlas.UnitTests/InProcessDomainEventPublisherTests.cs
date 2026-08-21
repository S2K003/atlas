using Atlas.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace Atlas.UnitTests;

public class InProcessDomainEventPublisherTests
{
    private sealed record TestEvent(EventEnvelope Envelope, int Payload) : IDomainEvent;

    private sealed class RecordingHandler : IDomainEventHandler<TestEvent>
    {
        public List<int> Received { get; } = [];

        public Task HandleAsync(TestEvent domainEvent, CancellationToken cancellationToken)
        {
            Received.Add(domainEvent.Payload);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task PublishAsync_invokes_every_registered_handler_for_the_events_type()
    {
        var handler = new RecordingHandler();
        var services = new ServiceCollection();
        services.AddSingleton<IDomainEventHandler<TestEvent>>(handler);
        services.AddInProcessDomainEvents();
        await using var provider = services.BuildServiceProvider();

        var publisher = provider.GetRequiredService<IDomainEventPublisher>();
        var envelope = new EventEnvelope(Guid.NewGuid(), Guid.NewGuid(), null, DateTimeOffset.UtcNow, "test.event", 1, "test");

        await publisher.PublishAsync(new TestEvent(envelope, 42));

        Assert.Equal([42], handler.Received);
    }

    [Fact]
    public async Task PublishAsync_with_no_registered_handler_completes_without_error()
    {
        var services = new ServiceCollection();
        services.AddInProcessDomainEvents();
        await using var provider = services.BuildServiceProvider();

        var publisher = provider.GetRequiredService<IDomainEventPublisher>();
        var envelope = new EventEnvelope(Guid.NewGuid(), Guid.NewGuid(), null, DateTimeOffset.UtcNow, "test.event", 1, "test");

        await publisher.PublishAsync(new TestEvent(envelope, 1));
    }
}
