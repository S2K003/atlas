namespace Atlas.SharedKernel;

/// <summary>
/// Marker + envelope accessor for every domain event published through
/// <see cref="IDomainEventPublisher"/> (ADR-002: events are the only
/// channel other modules use to learn what a module did). A concrete
/// event's own record fields carry its payload — there's no generic
/// <c>object Payload</c> here; that loose-typing only shows up once events
/// are serialized for persistence (a later stage), not in the in-process
/// C# model.
/// </summary>
public interface IDomainEvent
{
    public EventEnvelope Envelope { get; }
}
