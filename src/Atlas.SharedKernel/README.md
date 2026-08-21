# Atlas.SharedKernel

The small, stable, rarely-changing types every module needs to
interoperate (docs/ARCHITECTURE.md §5–§6) — **not** a place for shared
business logic. If two modules need to share behavior (not just a type
shape), that behavior belongs in one module and the other consumes it
via an event or a facade interface, not this project.

Populated in **Stage 2** (Simulation Engine):

- `EntityState`, `EntityStateTransitions`, `InvalidEntityStateTransitionException`
  — the shared state machine (docs/ARCHITECTURE.md §5).
- `ISimulatedEntity`, `SimulatedEntity` — the common entity contract and
  its shared mechanical base (identity, audit stamps, validated
  transitions). Concrete entity types own their own domain behavior.
- `GeoLocation`, `CriticalityScore` — small validated value types.
- `EventEnvelope`, `IDomainEvent`, `IDomainEventHandler<T>`,
  `IDomainEventPublisher`, `InProcessDomainEventPublisher` — the
  in-process event model (ADR-002, docs/ARCHITECTURE.md §8).
