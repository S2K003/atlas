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

- [x] Executive summary
- [x] Recommended technology stack (confirm or revise `CLAUDE.md`'s
      defaults, with reasons)
- [x] Complete architecture diagram
- [x] Bounded contexts
- [x] Domain model
- [x] Repository structure (confirm or revise the suggested `/src` layout)
- [x] Data model
- [x] Event model
- [x] Simulation architecture
- [x] AI architecture
- [x] Security architecture
- [x] Observability architecture
- [x] Testing strategy
- [x] CI/CD strategy
- [x] Development roadmap (should match/refine this file)
- [x] Learning roadmap (map stages → .NET/architecture concepts learned)
- [x] First vertical slice definition
- [x] Acceptance criteria for the first vertical slice
- [x] Risks and mitigations
- [x] First 10 ADRs, at minimum:
  - [x] ADR-001: Modular Monolith
  - [x] ADR-002: Event-Driven Simulation
  - [x] ADR-003: Simulation Clock
  - [x] ADR-004: SignalR for Real-Time Updates
  - [x] ADR-005: Database Choice
  - [x] ADR-006: Messaging Choice
  - [x] ADR-007: AI Human-in-the-Loop
  - [x] ADR-008: Observability
  - [x] ADR-009: Deterministic Simulation
  - [x] ADR-010: State Branching for What-If Analysis

**STOP HERE.** Document produced — see summary below. Waiting for
explicit approval before touching Stage 0.

---

## STAGE 0 — Repository Setup
- [x] Solution + projects matching approved structure
- [x] Formatting (`.editorconfig`) + analyzers
- [x] README
- [x] CI skeleton (restore, build, format, static analysis)

## STAGE 1 — Basic ASP.NET Core Application
- [x] API skeleton
- [x] Database + EF Core wired up
- [x] Migrations
- [x] Health checks
- [x] Basic frontend skeleton

## STAGE 2 — Simulation Engine
- [x] Simulation clock (real/accelerated/paused/replayed)
- [x] Core entities + state model
- [x] Event model
- [x] Deterministic seeding

## STAGE 3 — Real-Time Dashboard
- [x] SignalR wiring
- [x] Live event stream
- [x] City view (stylised map acceptable initially)
- [x] Entity inspector

## STAGE 4 — Scenario System
- [x] Scenario model
- [x] Scenario runner
- [x] Built-in scenarios (Normal Day, Heatwave, Flood, Major Traffic
      Accident, Power Grid Failure, Payment Network Failure, Network
      Outage, Hospital Surge, Supply Chain Disruption, Unknown Failure)
- [x] Scenario builder (user-defined, saved, reusable)

## STAGE 5 — Failure Propagation
- [x] Dependency graph (forward/reverse traversal, critical node / SPOF
      identification)
- [x] Cascading failure model (deterministic enough to test)
- [x] Incident detection (deterministic rules)

## STAGE 6 — Observability
- [x] OpenTelemetry across API, DB, simulation engine, SignalR
      (messaging and AI aren't built yet — Stage 6-9/10 will wire those
      in when those modules exist; nothing to instrument today)
- [x] Metrics, logs, traces
- [x] Incident timeline view

## STAGE 7 — Incident Replay
- [x] Durable historical event storage
- [x] Replay (play/pause/step forward/step backward where supported,
      variable speed)
- [x] Time navigation + state reconstruction

## STAGE 8 — What-If Simulations
- [x] Simulation state cloning
- [x] Branching (multiple hypothetical interventions from one state)
- [x] Comparison view across branches
- [x] Counterfactual question support

## STAGE 9 — Resilience Lab
- [x] Failure injection (latency, failures, timeouts, queue overload,
      duplicate/out-of-order messages, DB unavailability, dependency
      failure) — simulation/local scope only
- [x] Retries, circuit breakers, timeouts, bulkheads, backpressure
      demonstrated against real induced failures

## STAGE 10 — AI Incident Commander
- [x] Context-selection layer (curated, not unlimited context) — each
      tool returns a small, purpose-built DTO (Atlas.Modules.AI/ToolResults.cs),
      never a raw domain object graph
- [x] Typed AI tools (ListEntities, InspectEntity, GetDependencyGraph,
      GetIncidentTimeline, GetRecentEvents, GetMetrics, RunSimulation,
      CompareSimulations, FindHistoricalIncidents, ProposeIntervention,
      EvaluateIntervention) — ListEntities added mid-stage after a live
      run showed the model had no way to discover entity names on its own
- [x] Structured AI output (Summary, LikelyRootCause, Evidence,
      RecommendedActions, PredictedImpact, Risks, Confidence,
      Assumptions)
- [x] Human approval gate before any intervention executes — ADR-007's
      IInterventionProposer/IInterventionStore split, structurally
      enforced by Atlas.ArchitectureTests/InterventionAiBoundaryTests.cs,
      not just a DI-wiring convention
- [x] AI evaluation harness (scenarios with expected answers, tracked
      results) — tests/Atlas.EndToEndTests/AIIncidentCommanderEvalTests.cs,
      opt-in via ATLAS_LIVE_EVAL=1 (needs the live stack, never runs as
      part of the fast `dotnet test` loop)

Pivoted mid-stage from the original plan (Anthropic's cloud API) to a
fully local model via Ollama — see ADR-012. Confirmed live end-to-end
against a real cascading failure (Power Grid Failure scenario): correct
root-cause analysis, accurate tool-sourced metrics, and a working
propose → human-review → approve → apply loop. One real limitation found
and fixed live: Ollama's OpenAI-compatible endpoint with qwen3:8b doesn't
reliably call tools once a JSON-schema response format is also set on the
same request (it narrates intending to call a tool, then fabricates
content matching the schema instead) — fixed by splitting each turn into
a tool-enabled phase and a separate tool-free structured-output phase
(IncidentCommanderService.cs's doc comment has the full story).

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
