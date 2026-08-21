namespace Atlas.SharedKernel;

/// <summary>
/// Implemented by anything that reacts to a specific domain event type.
/// Registered explicitly per handler in DI (<c>services.AddScoped&lt;IDomainEventHandler&lt;TEvent&gt;, THandler&gt;()</c>)
/// rather than via assembly scanning — Stage 2 has one handler; scanning
/// is a complexity worth adding only once manual registration is
/// genuinely painful (CLAUDE.md rule 3).
/// </summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    public Task HandleAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
