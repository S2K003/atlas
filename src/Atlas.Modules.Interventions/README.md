# Atlas.Modules.Interventions

Owns: the intervention lifecycle, the human approval workflow, and
applying an intervention's effect against the *live*, running
simulation (as opposed to Stage 8's disposable what-if branches).
Structurally, `Modules.AI` can only create interventions in `Proposed`
state — everything past that requires going through this module's
broader interface, `IInterventionStore` (ADR-007).

## What's here (Stage 10)

Scoped down from `docs/DOMAIN_SPEC.md`'s full 7-state lifecycle
(`Proposed → Simulated → Reviewed → Approved → Applied → Measured →
Completed`, or `Rejected`/`Failed`) to what this stage actually needs —
`InterventionStatus`'s doc comment has the full reasoning, same
precedent as `Atlas.Modules.Incidents.IncidentStatus`:

- **`Intervention`** — the lifecycle object itself
  (`Proposed → Approved/Rejected`, then `Approved → Applied`), each
  transition guarded so an out-of-order call (e.g. approving something
  already applied) throws rather than silently corrupting state.
- **`ProposedIntervention`** — the immutable proposal shape a caller
  hands in; `Intervention` wraps one with an `Id`, timestamps, and
  status.
- **`IInterventionProposer`** — a single `ProposeAsync` method. This is
  the *only* interface `Atlas.Modules.AI` may depend on — it cannot
  create an `Intervention` past `Proposed` through it, structurally,
  because the interface has no methods capable of doing so.
- **`IInterventionStore : IInterventionProposer`** — the full surface
  (list, find, approve, reject, **apply**) that `Atlas.Api`'s human
  review endpoints use. `Atlas.Modules.AI` is forbidden from
  referencing this interface or its implementation — enforced by
  `Atlas.ArchitectureTests/InterventionAiBoundaryTests.cs`, which reads
  `Atlas.Modules.AI.dll`'s own type-reference metadata and fails the
  build if it ever names `IInterventionStore` or
  `InMemoryInterventionStore`. This is ADR-007's human-in-the-loop
  guarantee made structural, not just a DI-wiring convention nobody
  happens to have violated yet.
- **`InMemoryInterventionStore`** — in-memory, not EF-persisted, same
  "this stage's ask is the lifecycle/workflow, not durable history"
  reasoning `Atlas.Modules.Incidents.InMemoryIncidentStore` already
  used in Stage 5. Durable storage (and a real audit trail —
  interventions are exactly the kind of action Stage 13's audit
  logging will want) is a better-motivated addition once a stage
  actually needs it.

**Applying** an intervention reuses Stage 8's own machinery rather than
reinventing it: `InMemoryInterventionStore.ApplyAsync` calls
`Atlas.Modules.Simulation.ILiveInterventionApplier`, which itself calls
`SimulationWorld.ApplyIntervention` — the exact primitive Stage 8's
`WhatIfService` uses on a disposable clone, just against
`ActiveSimulation.CurrentWorld` instead. If the live world rejects the
action (no scenario running, unknown entity, unsupported action for
that entity type), the intervention stays `Approved` rather than being
falsely marked `Applied` — verified by
`InMemoryInterventionStoreTests.ApplyAsync_leaves_the_intervention_Approved_not_Applied_when_the_live_applier_throws`.

## Two revisions worth recording honestly

The original plan expected this module's first real content at
**Stage 8** — revised once Stage 8 (What-If Simulations) was actually
built: cloning/branching a `SimulationWorld` and applying a hypothetical
action to a branch turned out to need none of this module's machinery —
no lifecycle, no approval workflow, nothing to persist, since a what-if
branch is a pure, isolated computation that never touches real state.
That's genuinely `Modules.Simulation`'s territory (ADR-010 files it
under Simulation Architecture), so it lived there instead — and this
module now depends on `Modules.Simulation` (the reverse of what a naive
reading of the bounded-context table might suggest), specifically for
`ILiveInterventionApplier`.

**Stage 9 (Resilience Lab) also turned out not to need this module** —
it ended up demonstrating retry/circuit-breaker/bulkhead/backpressure/
idempotency/fallback/DLQ against a real message
(`CommandCenterNotification`), which lives in `Atlas.Modules.Incidents`
— the module that actually detects the incident being escalated — not
here.

"Failure injection for testing interventions" specifically
(chaos-testing an *applied* intervention's effect on the live world) is
a real, still-open idea for a future stage, now that a real intervention
finally exists to inject failure into.
