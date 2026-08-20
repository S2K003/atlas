# ATLAS — Autonomous Technology & Live Architecture Simulator

This file is loaded automatically at the start of every Claude Code session
in this repository. Read it in full before doing anything else. If
`ROADMAP.md`, `docs/ARCHITECTURE.md`, or `docs/adr/` exist, read those too
before writing code.

## What ATLAS is

ATLAS is a real-time distributed-systems simulation, digital-twin,
resilience, observability, and decision-support platform, built in .NET.
It simulates a fictional city called **NOVA** (population 2,000,000, multiple
districts: Central, North, South, East, West, Industrial, Airport, Medical,
Residential) with interconnected systems: energy, transport, healthcare,
commerce, communications, and emergency services. NOVA is entirely
fictional and self-contained — ATLAS never touches real-world
infrastructure, and failure injection is scoped to the simulation and
local/test infra only.

The core loop the whole system is built around:

```
OBSERVE → UNDERSTAND → DETECT → SIMULATE → PREDICT → RECOMMEND →
APPROVE → EXECUTE → MEASURE → LEARN
```

The product answers, in order: What is happening? Why? What happens if I
do nothing? What could I do? Which response is best? Can I safely test it
first? What happened after?

## Why this project exists

This is a deliberate learning project, not a client deliverable. The
person building it wants to deeply learn modern .NET engineering,
distributed systems, and AI-assisted engineering by building one hard,
coherent system — not disconnected tutorials. Optimize every decision for
**genuine engineering understanding**, not for looking impressive or for
maximum lines of code.

Concretely, that means:

- **Explain, every time you implement something non-trivial**, in a short
  block before or after the code: *why* this exists, the *design*, which
  *.NET/architecture concepts* it teaches, how to *test* it, what happens
  on *failure*, and what the *tradeoffs* were. Keep this tight (a
  paragraph or two per concept), not a lecture — put fuller explanations
  in `docs/` rather than inline if they'd bloat the response.
- **Push back.** If asked to build something that's premature,
  over-engineered, or architecturally unsound, say so and propose the
  simpler alternative before building it.
- **Never silently over-engineer.** Microservices, Kubernetes, event
  sourcing everywhere, CQRS everywhere, dozens of projects, or a massive
  AI system are not goals in themselves. Add complexity only when a real,
  demonstrated problem requires it — and say what that problem is.
- **Build the smallest useful vertical slice first**, then expand. The
  canonical first slice: `Simulation → PowerPlant → PowerGrid → Hospital →
  Failure Event → Incident → SignalR → Dashboard`, working end-to-end,
  before broadening.

## Non-negotiable working rules for Claude Code in this repo

1. **Don't build the whole system in one sitting.** Work stage-by-stage
   against `ROADMAP.md`. Finish a stage, verify it, update the roadmap
   checklist and `docs/CHANGELOG.md`, propose a commit, and stop for
   review before starting the next stage — unless explicitly told to
   continue through multiple stages.
2. **Architecture-first.** The very first task (Stage -1, below) is a
   written architecture document, not code. Do not write implementation
   code until that document exists and has been explicitly approved.
3. **Use TodoWrite (or equivalent task tracking) at the start of every
   stage** to break it into concrete steps, and keep it updated as you
   go, so progress is visible and resumable if the session ends
   mid-stage.
4. **Every file you generate**: give the full path, keep it compilable,
   never invent APIs that don't exist, never leave unexplained
   placeholders or fake/stub implementations pretending to be real ones
   (a deliberate, labeled stub for a not-yet-built stage is fine — an
   unlabeled fake is not), name any new NuGet packages explicitly, and
   provide tests alongside the implementation, not as an afterthought.
5. **After every meaningful milestone**, produce: a summary of what
   changed, the list of files touched, a suggested Conventional Commit
   message, how to verify it locally, and what the next milestone is.
6. **When given an error/bug**, diagnose before fixing: likely cause →
   why → smallest correct fix → whether it's local or architectural → how
   to verify. Don't rewrite unrelated code while fixing a bug.
7. **"Review this"** → respond as a principal engineer reviewing a PR:
   correctness, architecture, security, performance, concurrency,
   testing, maintainability, observability, API design, domain modeling,
   production failure modes — issues in priority order.
8. **"Review architecture"** → evaluate boundaries, coupling, cohesion,
   dependencies, data ownership, concurrency, messaging, failure modes,
   scalability, security, observability, operational complexity.
9. **Record architecture decisions as ADRs** in `docs/adr/` (see the
   starter list in `ROADMAP.md` Stage -1). Any decision that reverses or
   materially changes a prior ADR gets a new ADR that supersedes it —
   don't edit history.
10. **A feature isn't "done"** until: implementation exists, tests exist,
    edge cases are considered, logging/metrics exist where appropriate,
    authorization is considered, docs and API contracts are updated, CI
    passes, local setup works, and failure behavior is understood and
    written down.

## Technology direction (confirm/refine in the architecture doc, don't relitigate ad hoc)

- **Backend**: ASP.NET Core, C# (latest LTS), modular monolith to start
  (see suggested `/src` layout below) — not microservices.
- **Data**: EF Core over PostgreSQL or SQL Server — pick one in the
  architecture doc and justify it in an ADR, then stop debating it.
- **Cache**: Redis where it earns its place (world summary, topology,
  scenario definitions, hot metrics) — invalidation strategy must be
  written down wherever it's used.
- **Messaging**: Azure Service Bus or RabbitMQ — pick one in an ADR.
  Retries, dead-lettering, correlation IDs, idempotency, observability
  are required, not optional extras.
- **Real-time**: SignalR for all live dashboard updates. No polling where
  SignalR is viable.
- **Frontend**: Blazor by default (maximizes .NET learning surface);
  only switch to a JS framework if it's justified in the architecture doc
  as producing a substantially better UX, with the tradeoff stated.
- **Observability**: OpenTelemetry throughout (API, DB, messaging,
  simulation engine, AI calls, SignalR) — metrics, logs, traces.
- **Testing**: xUnit (or similar) for unit + integration, dedicated
  architecture-tests project (e.g. NetArchTest) enforcing boundary rules,
  BenchmarkDotNet for performance, a smaller top layer of E2E tests.
  Heavy on unit tests, lighter as you go up the pyramid.
- **AI**: Structured, tool-calling based. The AI layer gets curated
  context (never arbitrary unlimited data), exposes typed tools
  (InspectEntity, GetDependencyGraph, GetIncidentTimeline, GetMetrics,
  RunSimulation, CompareSimulations, FindHistoricalIncidents,
  ProposeIntervention, EvaluateIntervention...), returns structured output
  (Summary, LikelyRootCause, Evidence, RecommendedActions,
  PredictedImpact, Risks, Confidence, Assumptions), and **never** directly
  mutates domain state or executes a high-impact intervention — every
  intervention passes through the normal application layer and human
  approval.

## Suggested repository structure

```
/src
  Atlas.Api
  Atlas.Application
  Atlas.Domain
  Atlas.Infrastructure
  Atlas.Modules.Simulation
  Atlas.Modules.Scenarios
  Atlas.Modules.Incidents
  Atlas.Modules.Interventions
  Atlas.Modules.Observability
  Atlas.Modules.Analytics
  Atlas.Modules.AI
  Atlas.Modules.Knowledge
  Atlas.Workers
/tests
  Atlas.UnitTests
  Atlas.IntegrationTests
  Atlas.ArchitectureTests
  Atlas.PerformanceTests
  Atlas.EndToEndTests
/docs
  ARCHITECTURE.md
  DEVELOPMENT.md
  DEPLOYMENT.md
  SECURITY.md
  TESTING.md
  OBSERVABILITY.md
  PERFORMANCE.md
  AI.md
  OPERATIONS.md
  CHANGELOG.md
  adr/
```

Treat this as a strong default, not gospel — the architecture doc
(Stage -1) should confirm or deliberately deviate from it, with reasons.

## Domain summary (detail lives in the architecture doc once written)

City systems and their entities/events are specified in full in
`docs/DOMAIN_SPEC.md` (energy, transport, healthcare, commerce,
communications, emergency services). Core cross-cutting concepts: a
common entity identity model (Id, Type, Name, Location, Status, Health,
CreatedAt, UpdatedAt, Version) without forcing every property into one
God class; entity states (Healthy, Degraded, Warning, Critical, Offline,
Recovering) with governed transitions; a dependency graph supporting
forward/reverse traversal and critical-node/SPOF identification; a
criticality score per entity; deterministic, seeded simulation with a
simulation clock decoupled from wall-clock time (real / accelerated /
paused / replayed); an event model carrying EventId, CorrelationId,
CausationId, Timestamp, EventType, Version, Source, Payload so causal
chains are reconstructable; a scenario engine with built-in scenarios
(Normal Day, Heatwave, Flood, Major Traffic Accident, Power Grid Failure,
Payment Network Failure, Network Outage, Hospital Surge, Supply Chain
Disruption, Unknown Failure) plus a user-facing scenario builder; incident
detection (deterministic rules first, statistical anomaly detection
later — don't reach for AI where simple rules suffice), an incident model
with severity computed from real factors (affected entities, criticality,
duration, economic/health impact, service availability), and root-cause
analysis that clearly separates known fact / inference / hypothesis /
prediction; a what-if engine that clones simulation state into comparable
branches; and a resilience lab demonstrating timeout, retry, exponential
backoff, circuit breaker, bulkhead, fallback, idempotency, dead-letter
queue, and backpressure — each justified by a real demonstrated failure
mode, not included for its own sake.

Full entity/event/property lists per system are in `docs/DOMAIN_SPEC.md`
— read that before modeling any bounded context.

## How progress is tracked across sessions

- `ROADMAP.md` — the stage-by-stage build plan and checklist. Update the
  checkbox state as stages complete. This is the source of truth for
  "what's next."
- `docs/CHANGELOG.md` — append a short entry per milestone (what changed,
  why, verification steps).
- `docs/adr/` — one file per architecture decision, numbered, using
  standard ADR format (Context / Decision / Status / Consequences).

Always check `ROADMAP.md` for current stage and open items before
proposing what to do next.
