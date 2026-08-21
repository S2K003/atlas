# ATLAS Architecture Document

Status: **Draft — awaiting approval** (Stage -1, see `ROADMAP.md`)

This document is the single source of truth for how ATLAS is built. It
confirms or revises the defaults in `CLAUDE.md`, and every non-obvious
decision here has a corresponding ADR in `docs/adr/`. Nothing in Stage 0
or later should contradict this document without a new ADR that
supersedes the relevant one.

---

## 1. Executive Summary

ATLAS is a modular-monolith .NET application that runs a deterministic,
seeded, tick-based simulation of a fictional city (NOVA), detects and
propagates failures across a dependency graph of city systems, streams
live state to a Blazor dashboard over SignalR, and layers an AI
"Incident Commander" on top that can explain incidents, propose
interventions, and simulate their effect — but never execute anything
without human approval.

The build order is deliberately conservative: get a single vertical
slice (one power plant → one grid → one hospital → one incident → one
dashboard) working end-to-end before broadening to the full domain in
`docs/DOMAIN_SPEC.md`. Every stage in `ROADMAP.md` adds one axis of
complexity (real-time, scenarios, cascading failure, observability,
replay, what-if branching, resilience, AI, optimization, knowledge,
security, scale, production) and each is justified by something the
system actually needs by that point, not by "distributed systems
resume bingo."

The two things this document optimizes for, in order: (1) genuine
understanding of *why* each piece exists, and (2) a system that stays
buildable and testable by one person across many sessions.

## 2. Recommended Technology Stack

Confirms or revises `CLAUDE.md`'s defaults. Full reasoning for the
starred (★) decisions lives in the matching ADR.

| Concern | Default in `CLAUDE.md` | Decision | Notes |
|---|---|---|---|
| Runtime | ASP.NET Core, latest LTS | **Confirmed** — .NET 10 (LTS) | Minimal APIs + hosted services, nullable reference types on everywhere, `Microsoft.Extensions.*` throughout |
| Process topology | Modular monolith ★ | **Confirmed** (ADR-001) | One deployable, hard module boundaries enforced by architecture tests |
| Database | EF Core over Postgres or SQL Server ★ | **PostgreSQL** (ADR-005) | Npgsql provider, JSONB for event payloads, cross-platform, free, matches broader industry usage today |
| Cache | Redis where it earns its place | **Confirmed** | StackExchange.Redis; cache-aside for world summary / topology / hot metrics; every use documents its invalidation trigger |
| Messaging | Azure Service Bus or RabbitMQ ★ | **RabbitMQ via MassTransit** (ADR-006) | Local-first (Docker), introduced when Stage 5–9 actually need durable async fan-out and DLQ/retry semantics — not before |
| In-process events | *(not specified)* | **In-process mediator** (ADR-002) | Module-to-module domain events dispatched in-proc by default; broker is for durability/replay/cross-process, not every event |
| Real-time | SignalR, no polling | **Confirmed** (ADR-004) | Hubs per concern (`WorldHub`, `IncidentHub`) rather than one god-hub |
| Frontend | Blazor by default | **Confirmed** | Blazor Web App, Interactive Server render mode (shares the SignalR circuit ATLAS already needs; revisit WASM only if a concrete offline/client-compute need appears) |
| Observability | OpenTelemetry throughout | **Confirmed**, + **.NET Aspire for local orchestration** (ADR-008) | Aspire AppHost wires Postgres/Redis/RabbitMQ/API/Web + OTel collector/dashboard locally instead of hand-rolled `docker-compose` |
| AI | Structured, tool-calling, human-in-the-loop | **Confirmed** (ADR-007), **local via Ollama** (ADR-012) | `Microsoft.Extensions.AI` abstraction over Ollama's OpenAI-compatible endpoint (qwen3:8b), so the model — vendor, local or cloud — is swappable via DI/config and mockable in tests |
| Resilience | Timeout/retry/backoff/breaker/bulkhead/fallback | **Polly** | Applied at real integration points (HTTP/AI calls, broker consumers), demonstrated deliberately in Stage 9, not sprinkled everywhere pre-emptively |
| Testing | xUnit, NetArchTest, BenchmarkDotNet, E2E | **Confirmed**, + **Testcontainers** for Postgres/Redis/RabbitMQ integration tests, **bUnit** for Blazor components, **Playwright** for the thin E2E layer | |
| CI/CD | *(not specified)* | **GitHub Actions** | restore/build/format/analyze/unit/arch on every PR; integration (with Testcontainers) on merge to `main`; container build + deploy from Stage 15 |

New NuGet packages introduced beyond the CLAUDE.md defaults, named
explicitly per rule 4: `MassTransit` + `MassTransit.RabbitMQ`,
`Microsoft.Extensions.AI` + `Microsoft.Extensions.AI.OpenAI` (pointed at
Ollama's OpenAI-compatible endpoint, not OpenAI itself — ADR-012),
`StackExchange.Redis`, `Polly`, `NetArchTest.Rules`, `BenchmarkDotNet`,
`Testcontainers` (+ `Testcontainers.PostgreSql`, `.Redis`, `.RabbitMq`),
`bUnit`, `Microsoft.Playwright`, `Aspire.Hosting.AppHost` and the
relevant `Aspire.Hosting.*` integration packages.

## 3. Complete Architecture Diagram

```mermaid
flowchart TB
    subgraph Client
        Blazor[Blazor Web App<br/>Interactive Server]
    end

    subgraph API["Atlas.Api (ASP.NET Core)"]
        REST[Minimal API endpoints]
        Hubs[SignalR Hubs<br/>WorldHub / IncidentHub]
    end

    subgraph Modules["Modules (in-process, own DbContext schema each)"]
        Sim[Modules.Simulation]
        Scn[Modules.Scenarios]
        Inc[Modules.Incidents]
        Ivt[Modules.Interventions]
        Obs[Modules.Observability]
        Ana[Modules.Analytics]
        AI[Modules.AI]
        Kno[Modules.Knowledge]
    end

    Mediator[[In-process mediator<br/>domain events]]

    subgraph Infra[Infrastructure]
        PG[(PostgreSQL<br/>schema per module)]
        Redis[(Redis<br/>cache-aside)]
        MQ{{RabbitMQ<br/>via MassTransit<br/>introduced Stage 5-9}}
        Otel[OpenTelemetry<br/>Collector]
    end

    Worker[Atlas.Workers<br/>simulation tick loop<br/>IHostedService]

    Blazor <--> Hubs
    Blazor --> REST
    REST --> Modules
    Hubs --> Modules
    Worker --> Sim
    Sim <--> Mediator
    Scn <--> Mediator
    Inc <--> Mediator
    Ivt <--> Mediator
    Obs <--> Mediator
    Ana <--> Mediator
    AI <--> Mediator
    Kno <--> Mediator
    Mediator -. durable/replayable events .-> MQ
    Modules --> PG
    Modules --> Redis
    Modules -. traces/metrics/logs .-> Otel
    AI --> LLM[Claude API<br/>via Microsoft.Extensions.AI]
```

Key property this diagram is meant to convey: **the mediator is the
seam**. Modules never call each other's internals directly — only
through published domain events (in-proc) or public application-service
interfaces registered in DI. That seam is what makes "modular monolith
today, extract a service later if a benchmark demands it" (Stage 14)
possible without a rewrite.

## 4. Bounded Contexts

One bounded context per `Atlas.Modules.*` project, owning its own data
and publishing events other contexts react to — never reaching into
another module's tables.

| Context | Owns | Depends on (via events/interfaces only) |
|---|---|---|
| **Simulation** | Entity state, the dependency graph, the simulation clock, tick processing | Scenarios (initial conditions) |
| **Scenarios** | Scenario definitions, scheduled events, failure rules | — |
| **Incidents** | Incident lifecycle, severity computation, root-cause record | Simulation (entity/health events) |
| **Interventions** | Intervention lifecycle, approval workflow, effect application | Simulation (to apply effects), Incidents (context) |
| **Observability** | Metrics/log/trace read-models surfaced to the dashboard | All modules (via OTel, not domain coupling) |
| **Analytics** | Aggregations, historical rollups, optimization search (Stage 11) | Incidents, Simulation (read-only) |
| **AI** | Tool orchestration, context curation, structured recommendations | Simulation, Incidents, Interventions, Knowledge (read-only, via typed tools) |
| **Knowledge** | Historical incident store, knowledge graph, lessons learned, similar-incident retrieval | Incidents, Interventions (read models) |

`Simulation` is the only context every other context ultimately depends
on (directly or transitively) — it is the closest thing ATLAS has to a
"core domain." Everything else is built to consume it, never the
reverse. This is enforced later by architecture tests, not just
convention.

## 5. Domain Model

Conceptual, not literal classes — see `docs/DOMAIN_SPEC.md` for the raw
per-system entity/event lists this is built from.

- **Entity** — the common shape (`Id`, `Type`, `Name`, `Location`,
  `Status`, `Health`, `CreatedAt`, `UpdatedAt`, `Version`) is a
  **shared value contract**, not a base class every entity inherits
  implementation from. Each concrete entity (`PowerPlant`, `Hospital`,
  `TrafficSignal`, ...) is its own aggregate with domain-specific
  behavior; they implement a small `ISimulatedEntity` interface that
  exposes that common shape for cross-cutting code (dependency graph,
  criticality scoring, dashboards) to consume polymorphically.
- **State machine** — `Healthy → Degraded → Warning → Critical →
  Offline`, with `Recovering` as a transitional state back toward
  `Healthy`. Transitions are governed by a per-entity-type policy
  object (not a giant switch), and invalid transitions throw a domain
  exception rather than silently clamping.
- **Dependency graph** — a directed graph over entities
  (`DependsOn` / `Feeds`) supporting forward traversal (what does this
  affect?), reverse traversal (what does this rely on?), and
  single-point-of-failure identification (articulation points / min-cut
  over the criticality-weighted graph). Lives in `Modules.Simulation`;
  everyone else reads it through a query interface.
- **Criticality** — a 0–1 score per entity, computed from a documented,
  versioned scoring function (not hardcoded per instance), feeding
  severity computation, prioritization, and AI context.
- **Event envelope** — `EventId`, `CorrelationId`, `CausationId`,
  `Timestamp`, `EventType`, `Version`, `Source`, `Payload`. Every
  simulation/domain event carries this, which is what makes causal
  chains (and later, replay) reconstructable. See §8.
- **Incident** and **Intervention** — modeled per `DOMAIN_SPEC.md`;
  severity and status are always *computed*, never hand-set by a caller.

## 6. Repository Structure

Revises the `CLAUDE.md` suggestion slightly: `Atlas.Domain` becomes a
**shared kernel** (small, stable, rarely-changing types only), and each
module owns a full internal layering rather than sharing one big
`Atlas.Domain`/`Atlas.Application`. This is what lets `NetArchTest`
actually enforce "modules don't reach into each other."

```
/src
  Atlas.Api                     # composition root: minimal APIs, SignalR hubs, DI wiring
  Atlas.SharedKernel             # ISimulatedEntity, EntityState, EventEnvelope, CriticalityScore,
                                  #   Result<T>, base value objects — small and stable
  Atlas.Modules.Simulation
    /Domain                      # entities, state machine, dependency graph
    /Application                 # use cases, event handlers
    /Infrastructure              # EF Core config, repositories (module-private DbContext)
  Atlas.Modules.Scenarios        # same internal shape
  Atlas.Modules.Incidents
  Atlas.Modules.Interventions
  Atlas.Modules.Observability
  Atlas.Modules.Analytics
  Atlas.Modules.AI
  Atlas.Modules.Knowledge
  Atlas.Workers                  # IHostedService: simulation tick loop, outbox dispatcher
  Atlas.Web                      # Blazor Web App project (or folded into Atlas.Api — decide in Stage 3)
  Atlas.AppHost                  # .NET Aspire orchestration for local dev
  Atlas.ServiceDefaults           # shared OTel/health-check/resilience wiring (Aspire convention)
/tests
  Atlas.UnitTests
  Atlas.IntegrationTests          # Testcontainers-backed
  Atlas.ArchitectureTests         # NetArchTest boundary rules
  Atlas.PerformanceTests          # BenchmarkDotNet
  Atlas.EndToEndTests             # Playwright, thin
/docs
  ARCHITECTURE.md  DEVELOPMENT.md  DEPLOYMENT.md  SECURITY.md
  TESTING.md  OBSERVABILITY.md  PERFORMANCE.md  AI.md  OPERATIONS.md
  CHANGELOG.md  DOMAIN_SPEC.md  adr/
```

Rule enforced from Stage 0 onward: a module project may reference
`Atlas.SharedKernel` and abstractions it needs from `Atlas.Api`'s
composition, but never another `Atlas.Modules.*` project directly.
Cross-module interaction happens through the mediator (events) or
through an explicit `IXModuleFacade` interface registered in DI and
owned by the *providing* module.

## 7. Data Model

- **Single PostgreSQL database, one schema per module** to start
  (`simulation.*`, `scenarios.*`, `incidents.*`, ...). Each module owns
  its own `DbContext` pointed at its schema only — no cross-schema
  joins from application code. This keeps operations simple (one
  connection string, one backup) while still making the module
  boundary real at the data layer. Splitting into separate databases is
  deferred until a real operational reason (e.g. independent scaling,
  Stage 14) demands it — see ADR-001.
- **JSONB** for event `Payload` and for scenario `InitialConditions` /
  `FailureRules` — these are inherently variable-shaped and versioned,
  which relational columns fight rather than help.
- **Outbox table per module** (`{schema}.outbox_messages`) for reliable
  publish: a domain event is written to the outbox in the same
  transaction as the state change, and a background dispatcher
  (`Atlas.Workers`) publishes it to the mediator and, once introduced,
  to RabbitMQ — guaranteeing "state changed" and "event published"
  never disagree.
- **Migrations** via EF Core, one migration project per module,
  applied at startup in local/dev and via an explicit release step in
  Stage 15.
- Historical/append-only data (events for replay, Stage 7; incidents
  for knowledge, Stage 12) is never physically deleted; retention
  policy is a Stage 15 operations concern, not a schema concern now.

## 8. Event Model

- **Envelope** as in §5. `EventType` is a stable string
  (`"energy.power-plant.failure"`), never a CLR type name, so events
  remain deserializable across refactors.
- **Versioning**: envelope carries an integer `Version`. Payload
  changes are additive where possible; breaking changes ship a new
  `EventType` (e.g. `...failure.v2`) with an explicit upcaster
  registered for anything that still needs to read the old shape
  (relevant once Stage 7 replay makes "read an old event" a real
  requirement).
- **Two publication paths**, chosen per event, not globally:
  1. **In-process** (mediator) — the default. Same-process handlers
     react synchronously or via a lightweight in-proc queue. Cheap,
     ordered, no infrastructure.
  2. **Broker-published** (RabbitMQ via MassTransit, from Stage 5/9
     onward) — for events that must survive a process restart, fan out
     to multiple independent consumers, or deliberately demonstrate
     broker-level resilience patterns (Stage 9). Published from the
     outbox, never published inline in a request path.
- `CorrelationId` is assigned once per causal chain (e.g. one scenario
  run, or one user action) and propagated by every handler that emits
  further events as a result; `CausationId` points at the specific
  event that triggered this one. This pair is what makes incident
  timelines and replay reconstructable without a separate tracing
  system, though it's also mirrored into OTel spans for
  operational visibility (§12).

## 9. Simulation Architecture

- **Tick-based, single-threaded core loop** owned by an
  `IHostedService` in `Atlas.Workers`. Single-threaded by design (see
  ADR-009) — determinism is a hard requirement (replay, what-if
  branching, and test reproducibility all depend on it), and a
  single-writer loop is the simplest way to get it, full stop.
- **Simulation clock** decoupled from wall-clock time: `Real`,
  `Accelerated(factor)`, `Paused`, `Replayed`. The clock is an injected
  abstraction (`ISimulationClock`) so tests can step it deterministically
  without `Task.Delay`.
- Each tick: (1) apply any `ScheduledEvents` due this tick, (2) run
  each entity's per-type update policy, (3) propagate state changes
  along the dependency graph up to a bounded number of hops per tick
  (prevents infinite cascades in one tick and makes propagation
  observable step-by-step), (4) emit domain events for anything that
  changed, (5) advance the clock. Stage 7 added a step 0 ahead of all
  of this — announce (`EntityRegisteredEvent`) any entity not yet
  announced — purely so the durable event log has a "this entity
  exists" fact to replay from, even for an entity that never changes
  state; it carries no simulation behavior of its own.
- **Deterministic seeding**: a single seeded PRNG
  (`System.Random` wrapped behind `IDeterministicRandom`) is owned by
  the simulation world and threaded explicitly through anything that
  needs randomness — no ambient `Random.Shared`, ever, inside the
  simulation core. Two runs with the same seed and the same scheduled
  events must produce byte-identical event sequences; this is a
  contract, tested directly (hash the event stream, compare).
- The **world** (all entity state + the graph + the clock + the PRNG
  state) is a single aggregate root the tick loop mutates. Stage 8's
  what-if branching works by cloning this aggregate, not by replaying
  history from scratch each time — see ADR-010.

## 10. AI Architecture

- Abstraction: `Microsoft.Extensions.AI`'s `IChatClient`. Registered
  provider is a **local Ollama model** (`qwen3:8b`), not the originally-named
  Anthropic Claude — revised at Stage 10 (ADR-012) once a real API key
  turned out to be the one piece of infrastructure in this whole project
  that would have broken the "fully local and free" pattern every other
  choice (Postgres, RabbitMQ) already committed to. `IChatClient` stays
  the actual abstraction boundary either way — provider is swappable and
  mockable in tests without touching application code, exactly as
  originally specified; only which concrete provider is registered
  changed.
- **Context curation layer**: the AI module never receives a raw data
  dump. It calls typed tools that query the same application services
  everything else uses: `ListEntities`, `InspectEntity`,
  `GetDependencyGraph`, `GetIncidentTimeline`, `GetRecentEvents`,
  `GetMetrics`, `RunSimulation`, `CompareSimulations`,
  `FindHistoricalIncidents`, `ProposeIntervention`,
  `EvaluateIntervention`. Each tool has a bounded result size
  (pagination/summarization at the source, not truncation after the
  fact). `ListEntities` was added mid-Stage-10, after a live run showed
  the model had no way to discover an entity's exact name (every other
  tool requires one) without it.
- **Structured output**: response schema is a typed record
  (`IncidentAnalysis { Summary, LikelyRootCause, Evidence,
  RecommendedActions, PredictedImpact, Risks, Confidence, Assumptions }`),
  validated on the way in — an AI response that doesn't parse is a
  retried/failed call, never silently coerced. Requested via
  schema-constrained generation in a **separate, tool-free follow-up
  request**, not the same request tools are offered in — confirmed live
  that Ollama/`qwen3:8b` doesn't reliably emit real tool calls once a
  JSON-schema response format is also set on the same request (ADR-012's
  Consequences, `Atlas.Modules.AI/IncidentCommanderService.cs`'s doc
  comment).
- **Human-in-the-loop is structural, not a UI convention**: the AI
  module has no code path that can call an `Interventions` mutation
  directly. It can only create an `Intervention` in `Proposed` state;
  moving it to `Approved`/`Applied` requires an authenticated
  `IncidentCommander` action through the normal application layer. See
  ADR-007.
- **Evaluation harness** (Stage 10): a fixed set of scenarios with
  expected/acceptable answers, run against the AI module in CI-like
  fashion, tracked over time — because "the AI sounds plausible" is not
  a test.

## 11. Security Architecture

- **Roles** (`Viewer`, `Engineer`, `Operator`, `IncidentCommander`,
  `Administrator`) are modeled in the domain from the start (§5,
  `DOMAIN_SPEC.md`) even though enforcement is a Stage 13 concern —
  designing the shape late is how you end up bolting auth on badly.
- ASP.NET Core Identity (or a minimal custom user store early on) +
  cookie auth for the Blazor Server circuit; APIs consumed outside that
  circuit use bearer JWTs. Exact provider decided in Stage 13, not
  guessed at here.
- **Authorization is capability-checked at the application-service
  boundary**, not just `[Authorize]` attributes on endpoints — e.g.
  "approve intervention" is a method that itself asserts the caller is
  `IncidentCommander` or above, so the rule holds regardless of which
  entry point calls it (API, background job, future automation).
- **Audit logging** (Stage 13): logins, scenario CRUD/exec,
  intervention simulate/approve/execute, config changes, admin actions
  — append-only, same "never physically delete" rule as event history.
- Secrets: user-secrets locally, environment variables / a vault in
  deployed environments (Stage 15) — never in source or `appsettings.json`.
- NOVA is entirely fictional and self-contained; ATLAS never touches
  real infrastructure and failure injection is scoped to
  simulation/local-test infra only (already stated in `CLAUDE.md`,
  restated here because it's a security boundary, not just flavor
  text) — this materially shrinks the compliance surface (no real PII,
  no real infra credentials to protect against exfiltration) but input
  validation, rate limiting on AI/intervention endpoints, and dependency
  scanning still apply at full strength.

## 12. Observability Architecture

- **OpenTelemetry** across the API, EF Core, the message broker, the
  simulation loop, the AI module, and SignalR — traces, metrics, and
  logs, correlated via `CorrelationId`/`CausationId` propagated into
  span attributes.
- **Local dev**: **.NET Aspire** AppHost orchestrates Postgres, Redis,
  RabbitMQ, the API, and the Blazor app, and provides the Aspire
  dashboard (traces/metrics/logs/structured console) out of the box —
  this replaces a hand-maintained `docker-compose.yml` +
  Jaeger/Prometheus/Grafana stack for local development with something
  that's both less to maintain and itself a modern .NET concept worth
  learning. See ADR-008.
- **Deployed environments** (Stage 15): OTLP exporter to whatever
  backend is chosen at that point (left open deliberately — real
  choice, real tradeoffs, decided when it's actually needed).
- Metrics tracked from `DOMAIN_SPEC.md`: simulation events/sec, p50/p95/p99
  processing latency, queue depth, failed events, active workers, CPU,
  memory, GC, DB latency, API latency, SignalR connection count, AI
  call latency.
- Incident timeline view (Stage 6) is a read-model built from the same
  event stream everything else uses — not a separate logging pipeline
  someone has to keep in sync.

## 13. Testing Strategy

Pyramid, heavy at the bottom:

- **Unit** (xUnit): domain logic — state transitions, criticality
  scoring, severity computation, dependency-graph traversal, event
  envelope handling. No I/O, fast, the majority of the suite.
- **Integration** (xUnit + **Testcontainers**): real Postgres, Redis,
  and RabbitMQ containers per test run — module repositories, outbox
  dispatch, EF migrations against a real engine, MassTransit consumers
  against a real broker. Mocking the database is explicitly avoided
  here; the point is to catch what mocks hide.
- **Architecture** (**NetArchTest**): "module X may not reference
  module Y directly", "Domain projects may not reference
  Infrastructure", "no module references `Atlas.Api`" — these rules
  are what make §6's boundaries real instead of aspirational.
- **Performance** (**BenchmarkDotNet**): tick-loop throughput,
  dependency-graph traversal cost at N entities — numbers land in
  `docs/PERFORMANCE.md`, and performance targets in `ROADMAP.md` are
  never promised before they're measured.
- **Component** (**bUnit**): Blazor components in isolation (entity
  inspector, incident banner, world map) without a full browser.
- **End-to-end** (**Playwright**): thin — the vertical-slice demo flow
  and a handful of critical paths, not exhaustive UI coverage.

## 14. CI/CD Strategy

- **GitHub Actions**, every PR: `dotnet restore`, `dotnet build`,
  `dotnet format --verify-no-changes`, analyzers (build warnings as
  errors on `Directory.Build.props`), unit tests, architecture tests.
- **Merge to `main`**: additionally run integration tests
  (Testcontainers needs Docker-in-Docker on the runner) and
  BenchmarkDotNet in a non-blocking "informational" job that appends to
  a tracked results file.
- **Stage 15**: container build (one image per deployable — likely just
  `Atlas.Api` hosting the Blazor Server app, given the modular
  monolith), push to a registry, deploy step against whatever target is
  chosen there.
- No secrets, no deploy credentials exist in this repo before Stage 15
  — there is nothing to deploy yet.

## 15. Development Roadmap

`ROADMAP.md` is the authoritative stage-by-stage plan and matches this
document; this document explains the *why* behind its shape, `ROADMAP.md`
tracks the *what's done*. Don't let the two drift — if a stage's scope
changes, update both in the same change.

## 16. Learning Roadmap

Mapping each stage to what it's meant to teach, so progress against
`ROADMAP.md` is also legible as a learning log:

| Stage | Primarily teaches |
|---|---|
| 0 | Solution/project structure, analyzers, `.editorconfig`, CI skeletons |
| 1 | Minimal APIs, EF Core + migrations, health checks, DI composition |
| 2 | Background services, deterministic simulation design, domain/state modeling |
| 3 | SignalR, real-time architecture, Blazor Server render model |
| 4 | Strategy/builder patterns, scenario/rules design |
| 5 | Graph algorithms (traversal, SPOF/articulation points), cascading-failure modeling, rules-based detection |
| 6 | OpenTelemetry, distributed tracing/metrics/logs, read-model design |
| 7 | Event history, temporal replay, state reconstruction |
| 8 | Aggregate cloning/branching, comparison/counterfactual design |
| 9 | Resilience patterns (timeout, retry, backoff, breaker, bulkhead, fallback, idempotency, DLQ, backpressure) against real induced failures, Polly, MassTransit |
| 10 | AI tool-calling, structured output, context curation, human-in-the-loop design, eval harnesses |
| 11 | Search/optimization over constrained spaces |
| 12 | Knowledge graphs, similarity retrieval |
| 13 | AuthN/AuthZ, RBAC, audit logging, multi-tenancy tradeoffs |
| 14 | Performance engineering, benchmarking-driven decisions |
| 15 | IaC, containers, deployment pipelines, backup/DR |

## 17. First Vertical Slice Definition

`Simulation → PowerPlant → PowerGrid → Hospital → Failure Event →
Incident → SignalR → Dashboard`, concretely:

1. One seeded scenario: `PowerPlant-01 → PowerGrid-01 → Hospital-01`
   (a `Feeds`/`DependsOn` chain of exactly three entities).
2. The tick loop runs; at a scheduled tick, a `PowerFailure` event fires
   at `PowerPlant-01`.
3. Propagation: `PowerGrid-01` transitions `Healthy → Degraded →
   Critical` per its dependency-loss policy; `Hospital-01` follows the
   same path per its own policy once its power dependency is unmet for
   the configured grace period.
4. Incident detection (deterministic rule): "an entity with criticality
   ≥ threshold has been below `Warning` for ≥ N ticks" fires, creating
   an `Incident` with severity computed from affected-entity count and
   criticality (not hardcoded).
5. The incident and the entity state changes are pushed over SignalR
   (`WorldHub` for entity state, `IncidentHub` for the incident) to a
   minimal Blazor dashboard: an entity list with live status/health,
   and an incident banner.

This is deliberately small: three entities, one failure type, one
detection rule, one dashboard view. Breadth comes later.

## 18. Acceptance Criteria for the First Vertical Slice

- Running the same scenario seed twice produces an identical event
  stream (verified by hashing the ordered event sequence in a test —
  determinism is asserted, not assumed).
- `PowerFailure` at `PowerPlant-01` results in `Hospital-01` reaching
  at least `Warning` within the scenario's configured propagation
  window, via `PowerGrid-01` — i.e. propagation actually traverses the
  graph, it isn't hardcoded to the three specific entities.
- An `Incident` is created automatically, with `Severity` computed (not
  set by the test), `AffectedEntities` containing all three entities,
  and a `Timeline` that reconstructs the causal chain from
  `CorrelationId`/`CausationId`.
- The Blazor dashboard reflects the state change and the incident
  without a page reload or polling — verified by a Playwright test
  watching the DOM update after the SignalR push.
- Unit tests cover the state-machine transitions and severity
  computation; an integration test covers the full tick → propagate →
  detect → persist path against a real (Testcontainers) Postgres;
  one E2E test covers the full flow through the dashboard.
- Health checks report healthy; OTel emits at least one trace spanning
  tick → event → incident creation → SignalR push.

## 19. Risks and Mitigations

| Risk | Mitigation |
|---|---|
| Nondeterminism creeps into the simulation (multi-threading, ambient `Random`, wall-clock reads) | Single-threaded tick loop, `IDeterministicRandom` threaded explicitly, `ISimulationClock` abstraction, determinism asserted by test (§18) |
| Scope creep — building breadth before the vertical slice works | Stage gates in `ROADMAP.md`, explicit stop-and-review after each stage, this document's §17 slice as the forcing function |
| Premature distributed-systems complexity (broker/microservices before there's a real reason) | Modular monolith + in-proc mediator by default; RabbitMQ introduced only at the stage that needs durable fan-out/DLQ semantics (ADR-001, ADR-006) |
| AI cost/latency/flakiness blocking dev loop | Context curation keeps calls small; `IChatClient` is mockable in tests; eval harness tracks quality over time instead of eyeballing it |
| Module boundaries erode over time ("just this one direct reference") | `NetArchTest` boundary rules run in CI from Stage 0, not added later |
| Learning-goal drift into "impressive over understood" | `CLAUDE.md`'s explain-every-time rule, ADRs for every non-obvious decision, this document reviewed/approved before code |
| Performance targets promised before measured | `ROADMAP.md` explicitly forbids this; BenchmarkDotNet results required in `docs/PERFORMANCE.md` first |
| Aspire/Testcontainers/MassTransit add real learning curve on top of core .NET | Each is scoped to where it earns its place (§2) and introduced at the stage that needs it, not all in Stage 0 |

## 20. Architecture Decision Records

The first 10 ADRs required by `ROADMAP.md` Stage -1 live in
`docs/adr/`:

- [ADR-001: Modular Monolith](adr/0001-modular-monolith.md)
- [ADR-002: Event-Driven Simulation](adr/0002-event-driven-simulation.md)
- [ADR-003: Simulation Clock](adr/0003-simulation-clock.md)
- [ADR-004: SignalR for Real-Time Updates](adr/0004-signalr-for-real-time-updates.md)
- [ADR-005: Database Choice](adr/0005-database-choice.md)
- [ADR-006: Messaging Choice](adr/0006-messaging-choice.md)
- [ADR-007: AI Human-in-the-Loop](adr/0007-ai-human-in-the-loop.md)
- [ADR-008: Observability](adr/0008-observability.md)
- [ADR-009: Deterministic Simulation](adr/0009-deterministic-simulation.md)
- [ADR-010: State Branching for What-If Analysis](adr/0010-state-branching-for-what-if-analysis.md)
- [ADR-011: Interim Tick-Loop Hosting](adr/0011-interim-tick-loop-hosting.md)
- [ADR-012: Local LLM via Ollama, Not a Cloud Provider](adr/0012-local-llm-via-ollama.md)
- [ADR-013: AI Is Optional and Blank by Default in a Hosted Deployment](adr/0013-hosted-ai-configuration.md)

Any future decision that reverses or materially changes one of these
gets a new, higher-numbered ADR that supersedes it — history here is
never edited in place.
