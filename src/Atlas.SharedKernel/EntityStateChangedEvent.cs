namespace Atlas.SharedKernel;

/// <summary>
/// Fired whenever any entity's <see cref="EntityState"/> transitions,
/// regardless of entity type — the generic signal <see cref="ICascadeReactive"/>-style
/// consumers and Modules.Incidents react to, as opposed to a specific
/// business event like PowerFailureEvent. Living in SharedKernel (not
/// Modules.Simulation, where the entities that emit it live) is what lets
/// Modules.Incidents consume entity state changes without a direct
/// reference to Modules.Simulation — it only needs SharedKernel, matching
/// ADR-002's "events are the only channel other modules use to learn what
/// a module did."
///
/// Carries <see cref="EntityName"/> and <see cref="Criticality"/> rather
/// than making consumers look the entity up — a downstream module
/// shouldn't need a live reference back into the producing module just to
/// render a title or compute severity.
///
/// <see cref="Health"/> joins the payload in Stage 7: state reconstruction
/// (replay) needs the same two fields the live dashboard shows
/// (docs/ARCHITECTURE.md §5's `Status`/`Health` pair on every entity), and
/// only `NewState` was carried before now. This is an additive payload
/// change, not a breaking one (docs/ARCHITECTURE.md §8) — existing
/// handlers that don't read it are unaffected, so <see cref="EventEnvelope.Version"/>
/// stays 1.
/// </summary>
public sealed record EntityStateChangedEvent(
    EventEnvelope Envelope,
    Guid EntityId,
    string EntityType,
    string EntityName,
    EntityState PreviousState,
    EntityState NewState,
    CriticalityScore Criticality,
    double Health) : IDomainEvent;
