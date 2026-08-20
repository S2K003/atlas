# ATLAS Development Roadmap

Rules for using this file:

- Work top to bottom. Don't start a stage until the previous one is
  checked off (or you've been explicitly told to skip ahead).
- Check off items as they're genuinely done (implementation + tests +
  docs — see "Definition of Done" in `CLAUDE.md`), not when code merely
  compiles.
- At the end of each stage: update this file, add a `docs/CHANGELOG.md`
  entry, propose a commit message, and **stop for review** unless told
  otherwise.
- If a stage reveals that an earlier decision needs to change, write a
  new ADR that supersedes the old one — don't silently redo it.

---

## STAGE -1 — Architecture Document (REQUIRED FIRST, NO CODE YET)

Do not write any implementation code until this stage is complete and
explicitly approved. Output a single document (`docs/ARCHITECTURE.md`,
plus ADR files) containing:

- [ ] Executive summary
- [ ] Recommended technology stack (confirm or revise `CLAUDE.md`'s
      defaults, with reasons)
- [ ] Complete architecture diagram
- [ ] Bounded contexts
- [ ] Domain model
- [ ] Repository structure (confirm or revise the suggested `/src` layout)
- [ ] Data model
- [ ] Event model
- [ ] Simulation architecture
- [ ] AI architecture
- [ ] Security architecture
- [ ] Observability architecture
- [ ] Testing strategy
- [ ] CI/CD strategy
- [ ] Development roadmap (should match/refine this file)
- [ ] Learning roadmap (map stages → .NET/architecture concepts learned)
- [ ] First vertical slice definition
- [ ] Acceptance criteria for the first vertical slice
- [ ] Risks and mitigations
- [ ] First 10 ADRs, at minimum:
  - [ ] ADR-001: Modular Monolith
  - [ ] ADR-002: Event-Driven Simulation
  - [ ] ADR-003: Simulation Clock
  - [ ] ADR-004: SignalR for Real-Time Updates
  - [ ] ADR-005: Database Choice
  - [ ] ADR-006: Messaging Choice
  - [ ] ADR-007: AI Human-in-the-Loop
  - [ ] ADR-008: Observability
  - [ ] ADR-009: Deterministic Simulation
  - [ ] ADR-010: State Branching for What-If Analysis

**STOP HERE.** Present the architecture document and wait for explicit
approval before touching Stage 0.

---

## STAGE 0 — Repository Setup
- [ ] Solution + projects matching approved structure
- [ ] Formatting (`.editorconfig`) + analyzers
- [ ] README
- [ ] CI skeleton (restore, build, format, static analysis)

## STAGE 1 — Basic ASP.NET Core Application
- [ ] API skeleton
- [ ] Database + EF Core wired up
- [ ] Migrations
- [ ] Health checks
- [ ] Basic frontend skeleton

## STAGE 2 — Simulation Engine
- [ ] Simulation clock (real/accelerated/paused/replayed)
- [ ] Core entities + state model
- [ ] Event model
- [ ] Deterministic seeding

## STAGE 3 — Real-Time Dashboard
- [ ] SignalR wiring
- [ ] Live event stream
- [ ] City view (stylised map acceptable initially)
- [ ] Entity inspector

## STAGE 4 — Scenario System
- [ ] Scenario model
- [ ] Scenario runner
- [ ] Built-in scenarios (Normal Day, Heatwave, Flood, Major Traffic
      Accident, Power Grid Failure, Payment Network Failure, Network
      Outage, Hospital Surge, Supply Chain Disruption, Unknown Failure)
- [ ] Scenario builder (user-defined, saved, reusable)

## STAGE 5 — Failure Propagation
- [ ] Dependency graph (forward/reverse traversal, critical node / SPOF
      identification)
- [ ] Cascading failure model (deterministic enough to test)
- [ ] Incident detection (deterministic rules)

## STAGE 6 — Observability
- [ ] OpenTelemetry across API, DB, messaging, simulation engine, AI,
      SignalR
- [ ] Metrics, logs, traces
- [ ] Incident timeline view

## STAGE 7 — Incident Replay
- [ ] Durable historical event storage
- [ ] Replay (play/pause/step forward/step backward where supported,
      variable speed)
- [ ] Time navigation + state reconstruction

## STAGE 8 — What-If Simulations
- [ ] Simulation state cloning
- [ ] Branching (multiple hypothetical interventions from one state)
- [ ] Comparison view across branches
- [ ] Counterfactual question support

## STAGE 9 — Resilience Lab
- [ ] Failure injection (latency, failures, timeouts, queue overload,
      duplicate/out-of-order messages, DB unavailability, dependency
      failure) — simulation/local scope only
- [ ] Retries, circuit breakers, timeouts, bulkheads, backpressure
      demonstrated against real induced failures

## STAGE 10 — AI Incident Commander
- [ ] Context-selection layer (curated, not unlimited context)
- [ ] Typed AI tools (InspectEntity, GetDependencyGraph,
      GetIncidentTimeline, GetRecentEvents, GetMetrics, RunSimulation,
      CompareSimulations, FindHistoricalIncidents, ProposeIntervention,
      EvaluateIntervention)
- [ ] Structured AI output (Summary, LikelyRootCause, Evidence,
      RecommendedActions, PredictedImpact, Risks, Confidence,
      Assumptions)
- [ ] Human approval gate before any intervention executes
- [ ] AI evaluation harness (scenarios with expected answers, tracked
      results)

## STAGE 11 — Optimization
- [ ] Objectives/constraints model
- [ ] Intervention search
- [ ] Scenario comparison tooling

## STAGE 12 — Knowledge System
- [ ] Historical incident store
- [ ] Knowledge graph (Entity–Event–Incident–Cause–Intervention–Outcome–
      Scenario)
- [ ] Lessons-learned capture
- [ ] AI memory (similar-incident retrieval feeding AI context)

## STAGE 13 — Security & Enterprise
- [ ] RBAC (Viewer, Engineer, Operator, IncidentCommander, Administrator)
- [ ] Audit logging (logins, scenario CRUD/exec, intervention
      simulate/approve/execute, config changes, admin actions)
- [ ] Tenant support (if justified — document the decision)
- [ ] Security hardening pass (HTTPS, secrets, rate limiting, input
      validation, dependency scanning)

## STAGE 14 — Scale
- [ ] Performance improvements driven by actual benchmark data
- [ ] Load testing
- [ ] Large simulation support
- [ ] Distributed workers — only if benchmarks justify it, with the
      justification documented

## STAGE 15 — Cloud Production
- [ ] Docker (`docker compose up`: API, frontend, DB, Redis, broker)
- [ ] Infrastructure as code
- [ ] Deployment pipeline
- [ ] Monitoring
- [ ] Backup + disaster recovery (backup, restore, event replay,
      simulation recovery, config recovery)

---

## Performance targets (do not promise before benchmarking)

- Initial: 1,000 entities, 10,000 events/minute
- Then: 10,000 entities, 100,000 events/minute
- Then: progressively increase, each backed by a BenchmarkDotNet result
  in `docs/PERFORMANCE.md`

## Final demonstration (build toward this)

A ~10–15 minute demo: normal NOVA running → trigger Power Grid Failure →
automatic anomaly detection → causal graph shown → ask AI Incident
Commander "what is happening?" → ask "what if we activate backup
generation?" → compare Do Nothing vs. Backup Generation branches → human
approves the intervention → simulated recovery → full incident replay →
AI-generated root cause + lessons learned + a concrete preventive
recommendation (e.g., eliminating a single point of failure in power
distribution), verified by running the improved topology through
simulation again.
