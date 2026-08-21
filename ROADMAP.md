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

## STAGE 11 — Expanded City Content
- [x] Three new entity types beyond the original vertical slice:
      TrafficSignal (Transport), CommsHub (Communications), PaymentGateway
      (Commerce) — docs/DOMAIN_SPEC.md
- [x] `IFailable` — extracted from PowerPlant's own three methods so a
      scenario can act on more than one entity type directly; every
      implementation guards against a duplicate/overlapping trigger
      being a no-op instead of throwing
- [x] `UpstreamDependencyTracker` — extracted once Hospital needed a
      second real dependency (CommsHub, alongside PowerGrid); immutable-
      by-replacement so `SimulatedEntity.Clone()` stays correct without
      per-entity deep-copy overrides
- [x] Real content for three previously-empty scenario catalog entries:
      Network Outage (CommsHub), Major Traffic Accident (TrafficSignal),
      Payment Network Failure (PaymentGateway) — plus the original four
      energy scenarios extended to the full six-entity roster
- [x] NOVA's dependency graph is now a genuine multi-hop, multi-fan-in
      graph (PowerPlant → PowerGrid → CommsHub → PaymentGateway three
      hops deep; Hospital fans in from both PowerGrid and CommsHub) —
      not just one linear chain

Requested directly by the user, reprioritized ahead of the original
Stage 11 (renumbered to Stage 15 below, unstarted) as part of a four-part
push: expanded city content (this stage) → UI overhaul → performance/code
quality pass → cloud deployment. Verified live end-to-end: Network Outage
correctly took down Hospital and PaymentGateway while PowerPlant/
PowerGrid/TrafficSignal never left Healthy (confirming the failure mode
is genuinely independent of the power chain, not a relabeled outage),
and incidents correctly auto-resolved once CommsHub's scheduled recovery
completed. One real gap caught live before it shipped: the first draft
scheduled these three scenarios' events in simulated *minutes*
(`ISimulationClock` runs 1:1 with wall-clock time — no acceleration
exists yet), which would have taken 20–45 real minutes to observe;
rescaled to seconds, matching Power Grid Failure's existing fast-demo
pacing.

## STAGE 12 — UI Overhaul
- [x] A real design system (`wwwroot/app.css`) — dark operations-console
      palette, CSS custom properties, consistent typography/spacing,
      replacing the untouched Blazor template defaults (no framework CSS
      was ever loaded — just template leftovers over a bare data table)
- [x] A shared page shell (`MainLayout.razor`) — a real header/nav bar
      using Blazor's `NavLink` for automatic active-state highlighting,
      replacing six pages' worth of copy-pasted inline nav links
- [x] `CityMap.razor` — a deliberate schematic topology diagram (not
      auto-scaled `GeoLocation` coordinates — a hand-placed layout reads
      far better for a 6-node graph, the same choice a Kubernetes/cloud-
      architecture dashboard makes), color-coded live by `EntityState`,
      reused on City View, Replay, and What-If (per-branch)
- [x] `StatusBadge` — one shared status→color mapping (entity state,
      incident severity, incident status, intervention status) instead
      of plain text everywhere
- [x] All six pages restyled consistently; What-If's intervention target
      picker widened from PowerPlant-only to every `IFailable` entity
      type (a real functional gap Stage 11's `IFailable` generalization
      had left behind, caught while touching this page)

Verified live end-to-end: triggered Network Outage against the real
stack and confirmed the city map's SVG rings and the entity table's
badges both switched to critical (red) for CommsHub/Hospital/
PaymentGateway while PowerPlant/PowerGrid/TrafficSignal stayed healthy
(green) — the visual state genuinely tracks live simulation data, not
static markup.

**Two follow-up rounds of direct user feedback, both addressed before
this stage closed**:
1. *"The map is really bad, fix the issue of map being zoomed, make it
   3d."* The zoom bug: the SVG's `viewBox` was `0 0 100 80` with
   pixel-scale magic numbers (font-size 9-11, node radius 6-7.5) inside
   it — not pixels in an SVG, viewBox *units*, so an 11-unit label was
   ~14% of the entire canvas. Rebuilt `CityMap.razor` as a real
   isometric projection (precise SVG polygon math — three extruded
   faces per entity, chosen over CSS 3D transforms specifically because
   every coordinate is verifiable without a browser to eyeball a live
   `perspective`/`rotateX` render in) on a properly-scaled `0 0 420 300`
   viewBox. Caught and fixed a second clipping bug in the same pass: the
   tallest building's label rendered at `y=7.5`, almost exactly on the
   canvas edge.
2. *"Make sure it is not in the claude default template form of UI,
   make it extremely unique."* The first design-system pass (dark
   background, blue accent, rounded pill badges, soft cards) was
   functionally fine but is the generic look most AI-generated
   dashboards default to. Replaced with something actually motivated by
   what ATLAS models — a SCADA/industrial-control-room terminal
   aesthetic (monospace throughout via a real JetBrains Mono webfont,
   phosphor amber/green duotone, sharp corners, bracketed HUD-style
   panel corners, a scanline overlay, a blinking terminal cursor on the
   brand mark) — the literal thing "power grid + hospital + comms hub
   dependency monitoring" is modeling, not a SaaS product.

## STAGE 13 — Performance & Code Quality Pass — done
- [x] **Code quality**: extracted `SimulatedCityEntity` (abstract base,
      `Atlas.Modules.Simulation.Entities`) to eliminate 6x duplicated
      `StateChangedEvent` helper methods across PowerPlant, PowerGrid,
      Hospital, CommsHub, TrafficSignal, PaymentGateway. Placed in
      Modules.Simulation, not Atlas.SharedKernel, because it needs
      `SimulationEventEnvelopeFactory` and SharedKernel must never depend
      on a Modules.* project. Verified behavior-preserving: 199/199 unit
      tests, 2/2 architecture tests, plus a live run of the Power Grid
      Failure scenario confirming all 6 entities still cascade correctly
      through the shared code path.
- [x] **Performance**: new `Atlas.PerformanceTests` project wired up with
      BenchmarkDotNet 0.15.8. Benchmarked `SimulationWorld.Tick()`
      against NOVA's real 6-entity city (steady state and mid-cascade)
      and `DependencyGraph.FindSinglePointsOfFailure()`/`GetAllDownstream()`
      against synthetic chain topologies (12/60/150 nodes) to see growth
      the real 6-node graph is too small to expose. Full methodology and
      results in `docs/PERFORMANCE.md`.
- [x] **Finding, honestly reported**: no fix was needed. `Tick()` costs
      340 ns steady-state / ~3.6 µs mid-cascade on the real city — utterly
      negligible against the tick loop's 1-second period.
      `FindSinglePointsOfFailure()` does confirm close-to-O(n³) growth on
      worst-case topology (20 ms at 150 nodes), but at NOVA's real
      6-entity size that's microseconds — CLAUDE.md's "no fix without a
      demonstrated problem" rule means this stays as a documented growth
      curve (`docs/PERFORMANCE.md`, plus a doc-comment pointer on
      `DependencyGraph.FindSinglePointsOfFailure`), not a rewrite.

## STAGE 14 — Cloud Deployment — done
- [x] **AI made conditional** (ADR-013): `Ai:BaseUrl` (renamed from
      `Ollama:BaseUrl`) is blank by default outside local dev. When
      blank, `Atlas.Api` registers no `IChatClient` at all, and
      `AIModule.AddAIModule(aiEnabled: false)` wires in a new
      `AIUnavailableIncidentCommanderService` — `/api/ai/ask` returns a
      clear 503 instead of an opaque DI error or a hung request, and a
      new `GET /api/ai/status` lets `Atlas.Web`'s `/ai` page show "AI
      isn't enabled here" up front. The same config slot accepts Ollama
      reachable elsewhere, or a real cloud LLM's OpenAI-compatible
      endpoint, later — a config-only change, no code change.
- [x] **Containerized**: real multi-stage Dockerfiles for both
      `Atlas.Api` and `Atlas.Web` (`src/Atlas.Api/Dockerfile`,
      `src/Atlas.Web/Dockerfile`) — build context is the repo root
      (Central Package Management), runs as the non-root `$APP_UID`
      user, listens on 8080. Two fixes this surfaced, both real gaps
      only visible once something actually ran outside this dev machine:
      EF Core migrations now apply automatically at Atlas.Api startup
      (best-effort, non-fatal — a container has no shell for README's
      manual `dotnet ef database update`), and `/alive` (bare liveness,
      no dependency detail) is now mapped in every environment, not just
      Development — `/health` (full dependency detail, a real
      information leak on an unauthenticated production endpoint) stays
      Development-only, unchanged. Verified live end-to-end:
      `docker-compose.full.yml` runs the entire stack (Postgres,
      RabbitMQ, both apps) as containers built from the real
      Dockerfiles — confirmed `/alive` 200, `/health` 404 outside
      Development, `/api/ai/status` correctly `{"enabled":false}`, and
      Atlas.Web's home page rendering the live city through the
      containerized Atlas.Api. Full guide: `docs/DEPLOYMENT.md`.
- [x] Deploy to a real host: live on Neon (Postgres) + Render (both
      apps), per `docs/DEPLOYMENT.md`'s verified-free stack (Railway and
      Fly.io both dropped their free tiers since this project started,
      so neither is recommended despite being the "obvious" names).
- [x] **First live-deployment bug, found and fixed**: the deployed
      dashboard's "Live Event Stream" showed "No events yet"
      indefinitely. Diagnosed from real Render logs, not guessed —
      Atlas.Api's tick loop was confirmed rock-solid (2 durable-event-log
      inserts every second, no gaps), narrowing it to live-push delivery.
      Root cause: `Home.razor`'s event stream only appended events pushed
      *after* connecting, with no equivalent of `GetSnapshot`'s Stage 6
      "fetch current state on connect" fix. Fixed with the same pattern:
      a new `RecentEventBuffer` (in-memory, capacity-20, newest-first)
      that `WorldHubBroadcastHandler` appends to on every broadcast, and
      a new `WorldHub.GetRecentEvents()` RPC a client invokes once on
      connect. Verified live with a throwaway SignalR client, not just
      unit tests (this was a gap unit tests hadn't caught in the first
      place) — see `docs/CHANGELOG.md`'s "Stage 14 follow-up" entry for
      the full diagnosis.

## STAGE 15 — Objectives, Search & Comparison *(originally Stage 11)*
- [ ] Objectives/constraints model
- [ ] Intervention search
- [ ] Scenario comparison tooling

## STAGE 16 — Knowledge System *(originally Stage 12)*
- [ ] Historical incident store
- [ ] Knowledge graph (Entity–Event–Incident–Cause–Intervention–Outcome–
      Scenario)
- [ ] Lessons-learned capture
- [ ] AI memory (similar-incident retrieval feeding AI context)

## STAGE 17 — Security & Enterprise *(originally Stage 13)*
- [ ] RBAC (Viewer, Engineer, Operator, IncidentCommander, Administrator)
- [ ] Audit logging (logins, scenario CRUD/exec, intervention
      simulate/approve/execute, config changes, admin actions)
- [ ] Tenant support (if justified — document the decision)
- [ ] Security hardening pass (HTTPS, secrets, rate limiting, input
      validation, dependency scanning)

## STAGE 18 — Scale *(originally Stage 14)*
- [ ] Performance improvements driven by actual benchmark data
- [ ] Load testing
- [ ] Large simulation support
- [ ] Distributed workers — only if benchmarks justify it, with the
      justification documented

## STAGE 19 — Cloud Production Hardening *(originally Stage 15)*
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
