namespace Atlas.SharedKernel;

/// <summary>
/// The metadata every domain event carries, regardless of its own payload
/// shape — docs/ARCHITECTURE.md §8. <see cref="EventType"/> is a stable
/// string, never a CLR type name, so events stay deserializable across
/// refactors once they're persisted (a later stage's concern; Stage 2
/// only needs them in-process, but the shape is designed for that future
/// without inventing a second envelope later).
///
/// <see cref="EventId"/> and any other "random" value on an event must
/// come from the simulation's <c>IDeterministicRandom</c>, never
/// <see cref="Guid.NewGuid"/> — otherwise two runs of the same seed would
/// produce different event streams and break the determinism contract in
/// ADR-009, even though nothing about the simulation's actual behavior
/// changed.
/// </summary>
public sealed record EventEnvelope(
    Guid EventId,
    Guid CorrelationId,
    Guid? CausationId,
    DateTimeOffset Timestamp,
    string EventType,
    int Version,
    string Source);
