using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Builds <see cref="EventEnvelope"/> instances the way every simulation
/// entity must: <see cref="EventEnvelope.EventId"/> from the deterministic
/// PRNG (never <see cref="Guid.NewGuid"/> — ADR-009) and
/// <see cref="EventEnvelope.Timestamp"/> from the simulated clock (never
/// the system clock — ADR-003). Centralized so every entity type doesn't
/// re-derive this correctly (or incorrectly) on its own.
/// </summary>
public static class SimulationEventEnvelopeFactory
{
    /// <summary>Starts a new causal chain — <see cref="EventEnvelope.CorrelationId"/> is set to the new event's own ID and <see cref="EventEnvelope.CausationId"/> is null. Use when nothing external triggered this event (the common case until Stage 4/5 introduce scenario- and cascade-driven causation).</summary>
    public static EventEnvelope CreateRoot(IDeterministicRandom random, DateTimeOffset simulatedNow, string eventType, string source)
    {
        ArgumentNullException.ThrowIfNull(random);

        var eventId = random.NextGuid();
        return new EventEnvelope(eventId, eventId, null, simulatedNow, eventType, 1, source);
    }
}
