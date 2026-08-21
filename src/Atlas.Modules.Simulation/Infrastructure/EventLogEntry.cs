namespace Atlas.Modules.Simulation.Infrastructure;

/// <summary>
/// One durably-stored domain event (docs/ARCHITECTURE.md §7: "Historical/
/// append-only data (events for replay, Stage 7...) is never physically
/// deleted"). Written by <see cref="EventLogHandler{TEvent}"/>, read by
/// <see cref="Simulation.ReplayService"/>.
///
/// A plain EF entity, not a domain type — nothing in the simulation core
/// depends on this shape, only the replay read-path does. <see cref="Id"/>
/// is a Postgres-assigned identity column, not <see cref="EventId"/>:
/// it's what gives a stable, gap-free *insertion* order to replay against,
/// which matters because several events can share the same
/// <see cref="OccurredAt"/> (simulated) timestamp within one tick — the
/// envelope's own <see cref="EventId"/> is preserved separately, unordered.
///
/// <see cref="PayloadJson"/> is the exact, unmodified JSON serialization
/// of the concrete event record (envelope included) — see
/// <see cref="EventLogHandler{TEvent}"/>'s doc comment for why storing the
/// envelope twice (once in dedicated columns, once inside the JSON) is an
/// intentional simplicity/fidelity tradeoff, not an oversight.
/// </summary>
public sealed class EventLogEntry
{
    public long Id { get; init; }

    public required Guid RunId { get; init; }

    public required Guid ScenarioId { get; init; }

    public required string ScenarioName { get; init; }

    public required Guid EventId { get; init; }

    public required Guid CorrelationId { get; init; }

    public Guid? CausationId { get; init; }

    public required string EventType { get; init; }

    public required int Version { get; init; }

    public required string Source { get; init; }

    /// <summary>Simulated clock time the event carries in its envelope — what replay orders/labels ticks by.</summary>
    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Wall-clock time this row was written. Operational/debugging use only — never used for replay ordering or reconstruction.</summary>
    public required DateTimeOffset RecordedAt { get; init; }

    public required string PayloadJson { get; init; }
}
