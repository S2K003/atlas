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

Next real content: Stage 4 (Scenario System) replaces the hardcoded
single-PowerPlant world with real scenario-driven initial conditions;
Stage 5 (Failure Propagation) adds the dependency graph and more
entity types.
