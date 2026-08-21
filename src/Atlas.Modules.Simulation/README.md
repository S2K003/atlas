# Atlas.Modules.Simulation

Owns: entity state, the simulation clock, tick processing, and — from
Stage 5 — the dependency graph (docs/ARCHITECTURE.md §4, §9). The
closest thing ATLAS has to a core domain — every other module
ultimately depends on what this one publishes, never the reverse.

## Stage 1 (data)

`Infrastructure/SimulationDbContext` — schema `simulation`, no entities
yet (nothing to persist until there's a real reason to — see its own
doc comment). `SimulationModule.AddSimulationModule` registers it plus
a health check.

## Stage 2 (engine)

- `ISimulationClock` / `SimulationClock` (ADR-003) — real/accelerated/
  paused/replayed, built on `System.TimeProvider` for testability.
- `IDeterministicRandom` / `DeterministicRandom` (ADR-009) — the only
  source of randomness in this module, including event IDs.
- `SimulationWorld` — the tick-loop aggregate root (docs/ARCHITECTURE.md
  §9); Stage 8's what-if branching will clone this (ADR-010).
- `Entities/PowerPlant` — the vertical slice's first entity
  (docs/ARCHITECTURE.md §17), standalone for now; dependency-graph
  wiring to PowerGrid/Hospital is Stage 5.
- `Events/` — `PowerGeneratedEvent`, `PowerFailureEvent`,
  `PowerRestoredEvent` (docs/DOMAIN_SPEC.md Energy events).
- `SimulationModule.AddSimulationEngine` — registers the clock, PRNG,
  world, and event handlers for whichever host runs the tick loop
  (Atlas.Workers, not Atlas.Api).

Stage 4 (Scenario System) replaced the hardcoded single-PowerPlant world
with real scenario-driven initial conditions; Stage 5 (Failure
Propagation) added the dependency graph, `PowerGrid`/`Hospital`
(`ICascadeReactive`), and cascading failure.

## Stage 11 (city content)

Three new entity types beyond the original PowerPlant/PowerGrid/Hospital
vertical slice — `Entities/TrafficSignal`, `Entities/CommsHub`,
`Entities/PaymentGateway` (docs/DOMAIN_SPEC.md Transport/Communications/
Commerce) — filling in three of `Atlas.Modules.Scenarios.BuiltInScenarios`'
previously-empty "not yet modeled" catalog entries with real behavior.

- **`IFailable`** — extracted from `PowerPlant`'s own three methods once
  `CommsHub` needed the same "a scenario can act on this directly"
  capability; `SimulationWorld.ApplyScheduledEvent` dispatches to any
  `IFailable` entity now, not just `PowerPlant`. Every implementation
  guards against a duplicate/overlapping trigger (a real cascade *and* a
  direct schedule both reaching the same entity) being a no-op instead
  of throwing `InvalidEntityStateTransitionException` — see
  `PowerPlant.Fail`'s doc comment for the full reasoning.
- **`UpstreamDependencyTracker`** — extracted once `Hospital` needed a
  second real dependency (`CommsHub`, alongside `PowerGrid`): critical
  the moment *either* fails, healthy again only once *both* have
  recovered. Immutable-by-replacement, not a mutated `HashSet` in
  place, specifically so `SimulatedEntity.Clone()`'s `MemberwiseClone`
  contract stays correct without every entity needing a bespoke deep-copy
  override (the type's own doc comment has the full reasoning). `PowerGrid`
  and the three new entity types all use it too, replacing what used to
  be near-duplicated single-bool reaction logic per entity.
- NOVA's dependency graph is now a real three-hop chain in one path
  (PowerPlant → PowerGrid → CommsHub → PaymentGateway) with a genuine
  fan-in (Hospital depends on both PowerGrid and CommsHub) — see
  `Atlas.Modules.Scenarios.BuiltInScenarios.CityDependencies`.
