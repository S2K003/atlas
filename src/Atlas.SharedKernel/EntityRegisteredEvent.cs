namespace Atlas.SharedKernel;

/// <summary>
/// Fired once per entity, the first tick after it's added to a
/// <c>SimulationWorld</c> — announcing "this entity now exists in this
/// run", the one fact about an entity's existence that had no domain
/// event at all through Stage 6 (entities were just silently
/// <c>AddEntity</c>'d, visible only via the live in-memory world).
///
/// Stage 7 needs it for state reconstruction: an entity that never
/// changes state (e.g. everything in the "Normal Day" scenario) also
/// never produces an <see cref="EntityStateChangedEvent"/>, so without
/// this event a replayed run with nothing but healthy entities would
/// reconstruct as if it had none at all. Every entity always starts
/// <c>Healthy</c> at full <c>Health</c> (docs/ARCHITECTURE.md §5,
/// <c>SimulatedEntity</c>'s constructor) — replay assumes that baseline
/// for any entity it's seen registered but never seen change.
/// </summary>
public sealed record EntityRegisteredEvent(
    EventEnvelope Envelope,
    Guid EntityId,
    string EntityType,
    string EntityName,
    CriticalityScore Criticality) : IDomainEvent;
