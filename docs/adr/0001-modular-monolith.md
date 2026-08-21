# ADR-001: Modular Monolith

## Status
Accepted

## Context
ATLAS spans eight+ bounded contexts (Simulation, Scenarios, Incidents,
Interventions, Observability, Analytics, AI, Knowledge) across many
domains (energy, transport, healthcare, commerce, communications,
emergency services). It's tempting — especially for a "distributed
systems" learning project — to reach straight for microservices, one
per module.

This is a single-developer learning project, not a team shipping a
product under real independent-scaling or independent-deployment
pressure. `CLAUDE.md` is explicit that microservices are not a goal in
themselves and should only appear once a demonstrated problem requires
them.

## Decision
Build ATLAS as **one deployable modular monolith**: a single
ASP.NET Core process hosting all `Atlas.Modules.*` projects, with hard
in-process module boundaries enforced by architecture tests
(`NetArchTest`), not network boundaries.

Concretely:
- One database (PostgreSQL), one schema per module, one connection
  string.
- Module-to-module interaction only through the in-process mediator
  (domain events) or an explicit facade interface owned by the
  providing module — never direct references between
  `Atlas.Modules.*` projects.
- Distributed workers (Stage 14) are only introduced if a
  BenchmarkDotNet result demonstrates the monolith can't meet a
  performance target, and that justification is written down when it
  happens.

## Consequences
**Positive**: one thing to run and debug locally, no network calls
where a method call suffices, no premature eventual-consistency
problems, refactoring module boundaries is a compiler-checked
operation instead of an API-versioning problem, and the learning
curve stays on .NET/domain modeling rather than on
service-mesh/deployment-topology concerns that aren't the point yet.

**Negative**: a bug in one module can crash the whole process; scaling
is all-or-nothing until Stage 14; team-of-one is fine with this, a real
multi-team org might not be.

**Because module boundaries are enforced by tests, not by process
isolation**, extracting a module into its own service later (if ever
justified) is a bounded, mechanical change — the mediator seam and the
schema-per-module data boundary are exactly what a future service
boundary would need anyway.
