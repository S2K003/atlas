# ATLAS

**A**utonomous **T**echnology & **L**ive **A**rchitecture **S**imulator —
a real-time distributed-systems simulation, digital-twin, resilience,
observability, and decision-support platform for a fictional city,
**NOVA**. Built in .NET as a deliberate learning project — see
[`CLAUDE.md`](CLAUDE.md) for the philosophy and working rules, and
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) for the full design.

NOVA is entirely fictional and self-contained. ATLAS never touches
real-world infrastructure, and failure injection is scoped to the
simulation and local/test infra only.

## Status

Stages 0–12 done: repository setup, a basic API + EF Core/Postgres, the
simulation engine, a live SignalR dashboard, the scenario system, failure
propagation (a dependency graph, cascading failures, deterministic
incident detection), observability (real .NET Aspire orchestration,
OpenTelemetry traces/metrics across the API/simulation engine/SignalR, a
live incident timeline dashboard page), incident replay (a durable event
log and a `/replay` dashboard page that reconstructs and scrubs through
any past run's full history), what-if simulations (cloning the live
world into independent branches, applying a hypothetical intervention to
one, and comparing outcomes side by side in `/what-if`), a resilience
lab — a real RabbitMQ-backed message with retry, circuit breaker,
bulkhead, backpressure, idempotency, fallback, and dead-letter-queue
handling demonstrated against controllable, injectable failure in
`/resilience` — an AI Incident Commander (Stage 10, ADR-012) — a fully
**local** Ollama model with typed tools (inspect entities, read the
dependency graph, run what-ifs, check incident history), structured
output, and a human approval gate before any intervention it proposes
can ever take effect, in `/ai` — expanded city content (Stage 11): NOVA
now has six entity types (PowerPlant, PowerGrid, Hospital, TrafficSignal,
CommsHub, PaymentGateway) across Energy, Transport, Communications,
Healthcare, and Commerce, with a real multi-hop, multi-dependency city
graph and 7 of 10 built-in scenarios fully modeled — and a UI overhaul
(Stage 12): a SCADA/industrial-control-room terminal aesthetic (monospace
throughout, phosphor amber/green, sharp-cornered bracketed HUD panels —
deliberately not the generic dark-mode/blue-accent/rounded-card look),
a shared nav shell, and a live isometric SVG city map (color-coded by
real-time entity status) reused across the dashboard, replay, and
what-if pages (Stages 4 and 5 are backend-only by explicit choice — see
`docs/CHANGELOG.md`'s Stage 4 entry for why) — a performance/code-quality
pass (Stage 13): BenchmarkDotNet numbers for the tick loop and dependency
graph (`docs/PERFORMANCE.md` — no bottleneck found at NOVA's real scale)
and a shared entity base class removing 6x duplicated code — and cloud
deployment (Stage 14): AI is off by default and blank-but-fillable
outside local dev (ADR-013), both Atlas.Api and Atlas.Web are
containerized (`docs/DEPLOYMENT.md`), and the app is live on Neon +
Render. See [`ROADMAP.md`](ROADMAP.md) for the stage-by-stage plan and
[`docs/CHANGELOG.md`](docs/CHANGELOG.md) for what's landed so far.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (LTS), **x64 or
  ARM64**. Aspire's AppHost SDK doesn't support x86 — if you only have a
  32-bit SDK installed (this project's dev machine originally did), you
  can still build/run everything except `Atlas.AppHost` with it; install
  an x64 SDK alongside it for that. Both can coexist; see "Running with
  .NET Aspire" below.
- Docker (for Postgres, since Stage 1, and RabbitMQ, since Stage 9 —
  needed if you want migrations/health checks/the resilience lab to
  actually pass and run, not just build; Redis still isn't needed by
  anything). Not required if you use Aspire instead — it provisions both
  itself (see below).
- [Ollama](https://ollama.com) (since Stage 10, ADR-012), with `qwen3:8b`
  pulled — needed only for the AI Incident Commander (`/ai`); everything
  else runs without it.
  ```sh
  ollama pull qwen3:8b
  ollama serve   # if it isn't already running as a background service
  ```
  Confirmed live on a 6GB-VRAM GPU (RTX 3050); a smaller/larger model
  works too — see `Ai:Model` in `appsettings.Development.json` (model
  choice is configuration, not code). Blank by default outside local
  dev — a hosted deployment runs with AI disabled unless `Ai:BaseUrl` is
  explicitly configured (ADR-013).

## Getting started

```sh
dotnet restore
dotnet build
dotnet test
```

`dotnet test` runs `Atlas.ArchitectureTests` (module-boundary
enforcement — ADR-001, plus the one documented exception, ADR-004's
bounded-context-table dependency of Simulation on Scenarios),
`Atlas.IntegrationTests` (the API host boots, its health check fails
closed without a database, and the scenario endpoints that don't need
one work), and `Atlas.UnitTests` (the simulation engine, the ADR-009
determinism contract, the scenario model/runner, the dependency graph
and SPOF algorithm, cascading propagation through the full vertical
slice, incident severity computation, the incident detection rule,
`ReplayTimelineBuilder`'s state-reconstruction logic — an unchanging
entity, a mid-run state change, a full incident lifecycle, and an
unrecognized event type, all against hand-built event log rows — and
Stage 8's branching mechanism: cloning, PRNG forking, the fixed-step
clock, and `WhatIfService` comparing a "Do Nothing" branch against a
recovering one over the full vertical slice; and Stage 9's resilience
pipeline — fault-injector probability/validation, the idempotency
store's three-state semantics, and the Polly circuit-breaker/fallback
composition verified directly, not just trusted from a live run).
None of these need a live Postgres or RabbitMQ — a few paths that
genuinely do (scenario-API listing/saving, the resilience lab's actual
message flow) are verified manually against real infrastructure
instead; see `docs/CHANGELOG.md`'s Stage 4, 5, and 9 entries — Stage 5's
entry in
particular is where a real cascade-propagation bug got caught by *live*
verification after the automated tests had already gone green, which
is worth reading if you're wondering how much to trust "tests pass."
`Atlas.PerformanceTests` is still empty — no benchmarks worth measuring
yet (Stage 13's job). `Atlas.EndToEndTests` isn't empty as of Stage 10 —
it holds `AIIncidentCommanderEvalTests`, opt-in via `ATLAS_LIVE_EVAL=1`
since it needs the full live stack (see the AI Incident Commander
section below) — but still has no Blazor-UI E2E test (a real Playwright
test over the dashboard is a natural next addition, not done here since
it needs a browser this environment doesn't have — though see the
Stage 3/4 changelog entries for how a throwaway Playwright script filled
that gap manually, and this stage's UI verification was done the same
way every prior stage's live-infra behavior was: `curl` against the
real, running app, not a fast automated test). See
[`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) §13 for the intended
testing strategy.

To run the API skeleton locally:

```sh
dotnet run --project src/Atlas.Api
```

Per-tick generation logs at `Debug` (routine, would flood `Information`);
failures/recoveries log at `Warning`/`Information`. Bump the log level to
see it: `Logging__LogLevel__Default=Debug dotnet run --project src/Atlas.Api`.

### Live dashboard (Stage 3)

```sh
dotnet run --project src/Atlas.Api    # hosts the tick loop + WorldHub (ADR-011, interim)
dotnet run --project src/Atlas.Web    # the dashboard, connects to Atlas.Api's hub
```

Open `src/Atlas.Web`'s URL (see its `launchSettings.json`; `http://localhost:5042`
in this repo's checked-in dev settings) — a live SVG city topology map
(Stage 12, `Components/CityMap.razor`) shows all six entities color-coded
by real-time status with the dependency graph drawn between them, the
entity table below it updates live as ticks arrive, click a row for the
inspector panel, and the event stream lists recent events, including
cascading changes (Stage 5) that don't have their own bespoke event type
yet. The incident timeline (Stage 6) is a second page at `/incidents`.

Both pages fetch current state right after connecting (`WorldHub.
GetSnapshot()` / `IncidentHub.GetHistory()`) — opening the dashboard
after a scenario has already settled no longer looks empty, closing the
gap Stage 5's changelog entry flagged.

`Atlas.Workers` can still run the simulation engine standalone (headless,
no dashboard) — see its own comment in `Program.cs` for why not to run
it alongside `Atlas.Api` expecting one shared view:

```sh
dotnet run --project src/Atlas.Workers
```

`GET /` confirms the host is up; `GET /health` reports whether every
registered module's dependencies (Simulation's and Scenarios' Postgres
connections) are reachable — expect `503` until you start Postgres and
run migrations (below).

Atlas.Api auto-starts the "Normal Day" built-in scenario at startup, so
the dashboard has something to show immediately — see the Scenario
system section below for running a different one.

### Local database

```sh
docker compose up -d          # starts Postgres on localhost:5432 (see docker-compose.yml)
dotnet tool restore           # installs dotnet-ef (pinned in .config/dotnet-tools.json)
dotnet ef database update --project src/Atlas.Modules.Simulation --startup-project src/Atlas.Api --context SimulationDbContext
dotnet ef database update --project src/Atlas.Modules.Scenarios --startup-project src/Atlas.Api --context ScenariosDbContext
```

Verified against a real Postgres instance (Stage 4) — both migrations
apply cleanly and `GET /health` returns `200`.

The connection string lives in
[`src/Atlas.Api/appsettings.Development.json`](src/Atlas.Api/appsettings.Development.json)
— it's a throwaway local-only credential for the Docker container above,
not a real secret, so it's committed rather than pushed into user-secrets
(`docs/ARCHITECTURE.md` §11 reserves user-secrets for things that
actually need protecting — moot for Stage 10's AI provider specifically,
since ADR-012's local-Ollama pivot means there's no API key at all).

The Simulation module's `SimulationDbContext` still has no tables of its
own — entity *state* lives in memory (`SimulationWorld`), not EF, for
now. The Scenarios module's `ScenariosDbContext` does have a table:
custom (user-saved) scenarios, as JSONB — see the Scenario system
section below.

### Scenario system (Stage 4, backend-only)

No dashboard UI for this yet — by explicit choice, see
`docs/CHANGELOG.md`'s Stage 4 entry. Drive it via HTTP:

```sh
curl http://localhost:5004/api/scenarios                              # list all (10 built-in + any custom)
curl http://localhost:5004/api/scenarios/{id}                         # inspect one
curl -X POST http://localhost:5004/api/scenarios/{id}/run             # start it running — the dashboard picks it up live
curl -X POST http://localhost:5004/api/scenarios -H "Content-Type: application/json" -d '{...}'   # save a custom one
```

`src/Atlas.Modules.Scenarios/BuiltInScenarios.cs` lists the 10 built-ins
and is honest about which are fully modeled (seven, across NOVA's six
entity types as of Stage 11) versus still awaiting entity types no stage
has built yet (three: Flood, Hospital Surge, Supply Chain Disruption).

### Incidents (Stage 5 detection, Stage 6 live view)

Read-only via HTTP, or live via the `/incidents` dashboard page (Stage 6):

```sh
curl http://localhost:5004/api/incidents        # every detected incident
curl http://localhost:5004/api/incidents/{id}   # one, by Id
```

Run "Power Grid Failure" (above) and wait — an entity has to sit in a
Warning/Critical/Offline state for 3 consecutive ticks before an
incident fires (`Atlas.Modules.Incidents.IncidentDetector`), so expect
the first incident roughly 30-35 seconds after starting the scenario
(30s until the scheduled failure, then a few ticks for detection). Since
Stage 11 the whole six-entity city is wired into this scenario, so
you'll see several incidents land roughly a tick apart as the cascade
spreads outward from PowerPlant — PowerGrid next, then CommsHub/
TrafficSignal/Hospital together (all three depend on PowerGrid directly),
then Hospital's second dependency and PaymentGateway one hop further out.
Try "Network Outage" instead to see a failure mode that *doesn't* touch
PowerPlant/PowerGrid/TrafficSignal at all. Incidents are still in-memory
(reset on restart) — durable history is Stage 7's job.

### Replay (Stage 7)

Every domain event published anywhere in the app is durably logged
(`simulation.event_log`, JSONB payload) as it happens — no separate
step needed. Once a scenario has ticked a few times, its run appears in
the `/replay` dashboard page: pick it from the dropdown, then
Play/Pause/Step/scrub through its full reconstructed history (entity
states + open incidents, per tick) via the range slider. There's also a
read-only REST surface, same as Stage 4/5's:

```sh
curl http://localhost:5004/api/replay/runs                          # every logged run, most recent first
curl http://localhost:5004/api/replay/runs/{runId}/timeline         # that run's full reconstructed timeline
```

The whole timeline is fetched once, up front — playback is pure
client-side scrubbing through an array already in memory, not a
per-frame server call. See `docs/CHANGELOG.md`'s Stage 7 entry for why
that's the simpler design here, not a shortcut.

### What-If comparisons (Stage 8)

Once a scenario is running (and ideally has failed something — try
"Power Grid Failure" and wait ~35s, same as the Replay section above),
`/what-if` lets you compare "Do Nothing" against a hypothetical
intervention on the live world, side by side, with the same
Play/Pause/Step/scrub controls as `/replay`:

```sh
curl -X POST http://localhost:5004/api/what-if/compare \
  -H "Content-Type: application/json" \
  -d '{
    "branches": [
      { "label": "Do Nothing", "interventions": [] },
      { "label": "Recover Now", "interventions": [
          { "targetEntityName": "PowerPlant-01", "action": "BeginRecovery", "relativeDelay": "00:00:00" },
          { "targetEntityName": "PowerPlant-01", "action": "CompleteRecovery", "relativeDelay": "00:00:01" }
        ] }
    ],
    "tickCount": 20
  }'
```

Only `PowerPlant` entities accept an intervention today — the only
entity type `SimulationWorld.ApplyScheduledEvent` supports scheduled
actions for; the `/what-if` page's target picker only offers those,
rather than advertising an action that would just 400. A branch is a
pure, disposable computation — cloned from whatever's currently running,
ticked forward in an instant synchronous loop, never durably logged,
broadcast, or fed into incident detection (it's hypothetical, not
history). See `docs/CHANGELOG.md`'s Stage 8 entry for the cloning
mechanism (`SimulationWorld.Clone`, PRNG forking, `FixedStepSimulationClock`)
behind it.

### Resilience Lab (Stage 9)

Requires RabbitMQ (`docker compose up -d` starts it alongside Postgres,
or use Aspire — see below; either way, its management UI is at
`http://localhost:15672`, user `atlas` / password `atlas_dev` for the
docker-compose path). Every High/Critical incident publishes a
`CommandCenterNotification` through a real broker — `/resilience`
controls the simulated failure its consumer sees and shows retry,
circuit breaker, bulkhead, backpressure, idempotency, fallback, and
dead-letter-queue handling reacting to it live:

```sh
curl -X POST http://localhost:5004/api/resilience/fault -H "Content-Type: application/json" \
  -d '{"mode":"Exception","failureRate":1.0,"latency":"00:00:00"}'  # or "None"/"Timeout"/"Latency"
curl -X POST http://localhost:5004/api/resilience/trigger -H "Content-Type: application/json" -d '{}'
curl http://localhost:5004/api/resilience/status
```

Repeat `/trigger` with the same `incidentId` (from the previous
response) to see the idempotent-consumer pattern skip the duplicate.
Under sustained failure, watch the circuit breaker open and subsequent
calls fall back rather than fail — and see `docs/CHANGELOG.md`'s Stage 9
entry for a genuinely interesting, live-verified consequence: that
fallback rescue usually means messages *don't* reach RabbitMQ's
`command-center-notifications_error` queue under sustained failure,
even though the dead-letter mechanism itself is real and confirmed
working (a message *does* land there once its own retries are allowed
to exhaust without the circuit's rescue).

### AI Incident Commander (Stage 10)

Requires Ollama running locally with `qwen3:8b` pulled (see
Prerequisites above) — no API key, nothing leaves this machine
(ADR-012). Ask it a question and it decides which tools to call
(inspect entities, read the dependency graph, check incidents, run
what-ifs) before answering with structured output, not free text:

```sh
curl -X POST http://localhost:5004/api/ai/ask -H "Content-Type: application/json" \
  -d '{"question":"What entities exist right now, and what is their status?"}'
```

It can *propose* an intervention, but never approve, reject, or apply
one itself (ADR-007 — structurally enforced, not just convention: see
`tests/Atlas.ArchitectureTests/InterventionAiBoundaryTests.cs`). A human
reviews every proposal through `/ai` or directly:

```sh
curl http://localhost:5004/api/interventions
curl -X POST http://localhost:5004/api/interventions/{id}/approve -H "Content-Type: application/json" -d '{"reviewedBy":"you"}'
curl -X POST http://localhost:5004/api/interventions/{id}/apply
```

A local model on modest hardware genuinely takes a while, especially
across several tool-calling round trips — `/ai`'s own HTTP client and
`/api/ai/ask` both allow several minutes before giving up.

**A real limitation, found and fixed live**: Ollama's OpenAI-compatible
endpoint with `qwen3:8b` doesn't reliably call a tool once a JSON-schema
response format is also set on the *same* request — it narrates
intending to call the tool, then just fabricates plausible-looking
content matching the schema instead (confirmed via a raw request to
`/v1/chat/completions` with both `tools` and `response_format` set —
see `IncidentCommanderService.cs`'s doc comment for the full transcript
and the fix: splitting each turn into a tool-enabled phase and a
separate, tool-free structured-output phase).

There's also a small live evaluation harness —
`tests/Atlas.EndToEndTests/AIIncidentCommanderEvalTests.cs` — a handful
of real questions against the live stack with concrete, checkable
expectations (does it name the actual entities, does it identify the
real root cause of a cascading failure, not just a downstream symptom).
It needs the full stack running (Atlas.Api + Postgres + RabbitMQ +
Ollama) so it never runs as part of a plain `dotnet test`:

```sh
# bash
ATLAS_LIVE_EVAL=1 dotnet test tests/Atlas.EndToEndTests

# PowerShell
$env:ATLAS_LIVE_EVAL = "1"; dotnet test tests/Atlas.EndToEndTests
```

### Running with .NET Aspire (Stage 6)

`Atlas.AppHost` is a real Aspire `DistributedApplication` — it
provisions Postgres and RabbitMQ (Docker, both, since Stage 9), then
runs `Atlas.Api` and `Atlas.Web` wired together (Web gets Api's URL
injected, Api waits for both databases), plus the Aspire dashboard for
logs/traces/metrics across all of them:

```sh
cd src/Atlas.AppHost
aspire run
```

(or `dotnet run --project src/Atlas.AppHost` if you don't have the
`aspire` CLI installed — either works.) The dashboard opens with a
one-time login link printed to the console; on Windows the very first
run may pause at "Trusting certificates..." waiting for an interactive
confirmation dialog — run `dotnet dev-certs https --trust` yourself
first if it hangs, then retry.

**Requires an x64 (or ARM64) .NET SDK** — the AppHost SDK doesn't
support x86 (`error ASPIRE009` / "Failed to resolve a RID for Aspire
Dashboard and DCP package references" is that specific problem, not a
general restore failure). This project's dev machine originally had
only a 32-bit SDK and needed a second, x64 one installed alongside it
(`winget install --id Microsoft.DotNet.SDK.10 --architecture x64`) —
everything *except* `Atlas.AppHost` builds and runs fine on either.

Running `Atlas.Api`/`Atlas.Web` directly with `dotnet run` (outside
Aspire) still works exactly as before — `Atlas.ServiceDefaults` only
exports OpenTelemetry data when `OTEL_EXPORTER_OTLP_ENDPOINT` is set,
which Aspire sets automatically and a bare `dotnet run` doesn't.

## Deployment (Stage 14)

Both `Atlas.Api` and `Atlas.Web` have real Dockerfiles and are deployable
to any host that runs an arbitrary Docker image. See
[`docs/DEPLOYMENT.md`](docs/DEPLOYMENT.md) for the full guide — building
the images, verifying the whole stack locally with
`docker-compose.full.yml` before trusting it anywhere else, the complete
environment variable reference, and a concrete, currently-free hosting
path (Neon + CloudAMQP + Render) to a live URL. AI is off by default in
any environment outside local dev (ADR-013) —
`docs/adr/0013-hosted-ai-configuration.md`.

## Repository structure

```
/src    — one project per bounded context (docs/ARCHITECTURE.md §4, §6)
/tests  — Unit / Integration / Architecture / Performance / EndToEnd
/docs   — architecture doc, ADRs, domain spec, changelog
```

Each module under `/src/Atlas.Modules.*` has its own `README.md` stating
what it owns and which `ROADMAP.md` stage populated it (or will).
`Atlas.SharedKernel` holds only the small, shared value contracts every
module needs; it is not a place for shared business logic (see its
`README.md`).

## Where to start reading

1. [`CLAUDE.md`](CLAUDE.md) — why this project exists, and the
   non-negotiable working rules for anyone (human or Claude Code)
   building it.
2. [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — the full
   architecture, confirmed/revised technology stack, and the first
   vertical slice definition.
3. [`docs/adr/`](docs/adr/) — the reasoning behind every non-obvious
   decision.
4. [`ROADMAP.md`](ROADMAP.md) — what's done, what's next.
5. [`docs/DOMAIN_SPEC.md`](docs/DOMAIN_SPEC.md) — the raw domain
   material (entities/events per city system) each module is built
   from.

## License

Not yet decided — this is a personal learning project, not published
for reuse.
