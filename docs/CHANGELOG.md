# Changelog

## Stage 14 follow-up #2 — live-deployment bug: interactive pages went silently unresponsive — 2026-08-21

**What changed**: Reported live from the deployed site: `/replay`'s run
dropdown populated correctly, but selecting a run showed nothing;
`/what-if`'s form populated correctly, but clicking Compare produced
nothing. Diagnosed with direct evidence, not guessed — curled Atlas.Api
directly and confirmed `/api/replay/runs`, `/api/replay/runs/{id}/timeline`,
and `/api/incidents` all returned complete, correctly-shaped data (a
full 85-tick cascade, real incidents with the right DTO shape). The
backend and the data contract were both provably correct, which narrowed
the cause to the client. Three screenshots then confirmed the same
pattern across `/replay`, `/what-if`, and `/resilience` — initial data
loads fine, nothing clicked afterward does anything — while City View
(`/`) stayed fully responsive throughout.

Root cause: City View is the only page that receives a constant stream
of server-push traffic (a `WorldHub` push every second from the live
tick loop). Every other `InteractiveServer` page goes quiet immediately
after its initial data load — exactly the idle profile a hosting
platform's own reverse proxy can silently drop a WebSocket during,
without either end ever seeing a clean close (so Blazor's own
reconnect-detection never fires, and the page just stops responding with
no visible sign why).

**Fix**: tightened SignalR's `KeepAliveInterval`/`ClientTimeoutInterval`
(5s / 15s, from the 15s / 30s defaults) on both hubs that matter here —
Atlas.Web's own Blazor Server circuit (the connection every click and
dropdown-change on every page depends on) and Atlas.Api's `WorldHub`/
`IncidentHub` (same proxy-hop risk, defensively). Also restyled the
Blazor Server reconnect dialog (`ReconnectModal.razor.css`) to match
ATLAS's own SCADA-terminal palette — it was still Microsoft's default
white dialog, which reads as a stray browser popup against this app's
dark theme, not "the app just lost its connection." If a disconnect ever
does happen despite the tighter keep-alive, it's now unmistakable
instead of invisible.

**Key decisions**:
- **Fixed both hubs, even though only Atlas.Web's circuit was proven to
  be the reported symptom's cause.** `WorldHub`/`IncidentHub` cross the
  identical kind of proxy hop, and `IncidentHub` specifically can go
  quiet for long stretches between incidents — the same idle profile
  that turned out to matter. Cheap, low-risk insurance against the same
  class of bug resurfacing somewhere else, not scope creep.
- **Tightened keep-alive rather than adding a polling fallback.**
  SignalR's keep-alive ping existing specifically to survive intermediate
  proxies is the standard, well-documented mechanism for this exact
  problem — the fix was making it fire more often than a tight free-tier
  proxy timeout, not replacing the mechanism.

**Verification**: full solution build clean, `dotnet format
--verify-no-changes` clean, 204 unit + 2 architecture + 8 integration
tests passing (unchanged — this fix has no unit-testable logic of its
own, it's transport configuration). **Requires a redeploy of both Render
services to take effect** — not yet verified live against the actual
proxy behavior that caused this, since that can only be observed against
the real hosting environment.

**Next**: after redeploying, re-test `/replay` and `/what-if` on the
live site. If the keep-alive tightening doesn't fully resolve it (Render's
proxy idle window could still be tighter than 5s in the worst case),
the next lever is Blazor Server's own client-side reconnection
aggressiveness, or moving these pages toward Auto/WebAssembly render
mode — not attempted here since it's a bigger change than this problem
has yet demonstrated it needs (CLAUDE.md: no fix without a demonstrated
problem).

## Stage 14 follow-up — live-deployment bug: Live Event Stream never caught up — 2026-08-21

**What changed**: First real live deployment (Render + Neon), found via
the deployed dashboard: `/`'s "Live Event Stream" showed "No events yet"
indefinitely, even minutes in. Diagnosed from Atlas.Api's and Atlas.Web's
own Render logs (not guessed) — Atlas.Api's tick loop was confirmed
rock-solid (2 durable-event-log inserts every second, no gaps), which
narrowed it to the live-push delivery path. Root cause: `Home.razor`'s
event stream only ever appends events pushed *after* its `HubConnection`
starts — there was no equivalent of `GetSnapshot`'s "fetch current state
on connect" fix (Stage 6) for the event stream, so any client that
(re)connects to an already-running Atlas.Api — including after a Render
free-tier restart — starts from nothing and has to wait for a brand new
broadcastable event, which for a healthy, quiet "Normal Day" scenario is
still true even eventually, just easy to mistake for "never happens."

Fixed with the same pattern Stage 6 already established for entities: a
new `RecentEventBuffer` (`Atlas.Api.Hubs`) — an in-memory, capacity-20,
newest-first rolling window — that `WorldHubBroadcastHandler` appends to
on every broadcast, and a new `WorldHub.GetRecentEvents()` RPC method
(mirroring `GetSnapshot`) that a client invokes once on connect to
backfill its event list before any new pushes arrive.

**Key decisions**:
- **In-memory, not backed by the durable event log.** The durable log
  (Postgres) already receives every event via `EventLogHandler`, but
  reading it back would mean a DB round-trip and re-deserializing
  `PayloadJson` into a concrete event just to rebuild what
  `WorldHubBroadcastHandler` already has in hand as a `SimulationEventBroadcast`
  the moment it broadcasts one. Tradeoff accepted: the buffer resets on
  every Atlas.Api restart, same as the live push stream itself already
  did before this fix.
- **Diagnosed with real evidence at each step, not guessed.** The
  Render logs the user provided directly ruled out a crash loop
  (Atlas.Api: continuous, gap-free ticking) and pointed at Atlas.Web
  specifically (an unexplained mid-session process restart, visible only
  in Render's own `==>` platform log lines) before any fix was written —
  and the fix itself was verified live with a throwaway SignalR client
  (`GetRecentEvents` returned real, correctly newest-first historical
  events) rather than trusted from unit tests alone, since this was a
  bug unit tests alone hadn't caught in the first place.

**Verification**: full solution build clean, `dotnet format
--verify-no-changes` clean, 204 unit (3 new: `RecentEventBufferTests`) +
2 architecture + 8 integration tests passing. Live: ran Atlas.Api
locally, connected a throwaway `Microsoft.AspNetCore.SignalR.Client`
console app, confirmed `GetRecentEvents` returns real accumulated
history in correct newest-first order.

**Next**: the Atlas.Web restart itself is still unexplained (Render logs
showed a `==> Detected a new open port` mid-session with no visible crash
in the surrounding window) — worth a look if it recurs, but this fix
makes it a non-issue for the event stream either way.

## Stage 14 — Cloud Deployment (in progress) — 2026-08-21

**What changed**: Two parts landed and are independently verified; the
actual "deploy to a real host and get a URL" step is still pending a
hosting decision.

*AI made conditional (ADR-013)*: renamed the AI configuration section
from `Ollama` to `Ai` (`Ai:BaseUrl`, `Ai:Model`, new `Ai:ApiKey`) — it now
documents that it accepts any OpenAI-compatible chat completions
endpoint, not specifically Ollama's. `Ai:BaseUrl` has no code-level
default and is absent outside `appsettings.Development.json`, so a
hosted deployment starts with AI genuinely off — `AIModule.AddAIModule`
takes an explicit `aiEnabled` flag decided once by `Atlas.Api`'s
composition root, and when `false` a new `AIUnavailableIncidentCommanderService`
(a deliberate, labeled stand-in, not a silent fake) throws a typed
`AIUnavailableException`. `POST /api/ai/ask` turns that into a clear 503
naming the exact config key to set (distinct from the existing 502 used
when a configured model's reply fails to parse); a new
`GET /api/ai/status` lets `Atlas.Web`'s `/ai` page show "AI isn't enabled
here" before the operator ever types a question. Turning AI on later —
Ollama reachable elsewhere, or a real cloud LLM's own endpoint — is a
config-only change, exactly what ADR-012 originally promised.

*Containerized*: real multi-stage Dockerfiles for `Atlas.Api` and
`Atlas.Web` (SDK image to publish, `aspnet` runtime image to run, non-root
`$APP_UID`, build context the repo root for Central Package Management).
Building them surfaced two real gaps, both fixed: EF Core migrations
(`SimulationDbContext`, `ScenariosDbContext`) now apply automatically at
Atlas.Api startup — best-effort and non-fatal, a container has no shell
for README's manual `dotnet ef database update` — and `/alive` (bare
liveness) is now mapped in every environment, not just Development
(`/health`'s full dependency detail, including exception text that can
reveal a DB host/port, stays Development-only — a real information leak
on an unauthenticated production endpoint otherwise). A new
`docker-compose.full.yml` runs the entire stack — Postgres, RabbitMQ,
both apps — as containers for local verification before trusting either
image to a real host; `docker-compose.yml` itself is untouched, still
dev-infrastructure-only for the normal `dotnet run` loop.

**Key decisions**:
- **Config-section rename, not a silent default change.** `Ollama:BaseUrl`
  → `Ai:BaseUrl` is real churn (touches `appsettings.Development.json`,
  `Program.cs`, README, ROADMAP) for what's otherwise a config-shape
  decision — documented in ADR-013 rather than folded silently into
  Stage 14's other changes, since it's the kind of rename that breaks an
  untracked local override file someone might have.
- **`AIUnavailableIncidentCommanderService` throws, not returns null/empty.**
  A labeled stand-in that fails loudly (CLAUDE.md rule 4: no silent
  fakes) — `AIApi` turns the specific exception into a specific status
  code, rather than every caller needing to remember to check some
  "is this the real service" flag before calling it.
- **`/alive` vs `/health` split, not one endpoint for both jobs.** A
  hosted platform's own health probe needs *something* reachable outside
  Development; the original .NET Aspire ServiceDefaults template's
  Development-only gate on the *detailed* endpoint was a deliberate,
  still-correct security default, not a bug — so the fix adds the bare
  endpoint everywhere rather than loosening the detailed one.
- **`docker-compose.full.yml` is additive, not a replacement.** Keeps the
  established `docker compose up -d` (Postgres/RabbitMQ only) +
  `dotnet run` local-dev loop completely unchanged for anyone still using
  it, while giving the new "verify the real images" workflow its own file.

**Why**: CLAUDE.md's explicit Stage 14 framing — "assume AI will not be
used in the hosted version, leave the API option blank but fillable for
future work" — plus the practical requirement that a container has no
interactive shell for the manual setup steps local dev could always rely
on (migrations, environment-specific config).

**Verification**: full solution build (0 warnings/errors), `dotnet format
--verify-no-changes` clean, 201/201 unit + 2/2 architecture + 8/8
integration tests (including new coverage: `AIModuleTests`, `AIApiTests`,
and `ApiHostTests`' new `/alive`-outside-Development and
`/health`-does-not-exist-outside-Development cases). Live: both Docker
images build cleanly; `docker-compose.full.yml` brings up the entire
stack and `/alive` returns 200, `/health` 404s outside Development,
`/api/ai/status` reports `{"enabled":false}` with nothing configured, and
Atlas.Web's home page renders the running city through the containerized
Atlas.Api.

**Next**: actually deploy. `docs/DEPLOYMENT.md` documents a genuinely-free
stack verified live via web search this stage — Neon (Postgres) +
CloudAMQP (RabbitMQ, optional) + Render (both apps) — with full concrete
steps; Railway and Fly.io were considered and deliberately not
recommended (both dropped their permanent free tiers since this project
started). Requires an account on each — not something this session can
complete unattended.

## Stage 13 — Performance & Code Quality Pass — 2026-08-21

**What changed**: Two independent halves, per CLAUDE.md's benchmark-driven
rule for performance work.

*Code quality*: `PowerPlant`, `PowerGrid`, `Hospital`, `CommsHub`,
`TrafficSignal`, and `PaymentGateway` each carried an identical private
`StateChangedEvent` helper (build an `EntityStateChangedEvent` from a
`SimulationEventEnvelopeFactory` envelope). Extracted into a new abstract
base class, `Atlas.Modules.Simulation.Entities.SimulatedCityEntity`
(`SimulatedEntity` subclass), and switched all six entities to derive
from it instead. Behavior-preservation verified two ways: the full test
suite (199/199 unit, 2/2 architecture) still passes unchanged, and a live
run of the Power Grid Failure scenario (`10000000-0000-0000-0000-000000000002`)
still cascades correctly across all 6 entities end to end.

*Performance*: stood up `Atlas.PerformanceTests` (previously an empty
template project) with BenchmarkDotNet 0.15.8, `ShortRun` job config
(2 warmup + 5 measured iterations — a dev-machine-friendly run, not a
publication-grade one). Two benchmark classes:
- `SimulationTickBenchmarks` — `SimulationWorld.Tick()` against NOVA's
  real 6-entity city (mirroring `BuiltInScenarios.CityEntities`/
  `CityDependencies` exactly), steady-state and mid-cascade.
- `DependencyGraphBenchmarks` — `FindSinglePointsOfFailure()` and
  `GetAllDownstream()` against a synthetic worst-case chain topology at
  12/60/150 nodes, to see the growth curve NOVA's real 6-node graph is
  too small to expose.

Full numbers and reasoning in the new `docs/PERFORMANCE.md`.

**Key decisions**:
- **`SimulatedCityEntity` lives in `Atlas.Modules.Simulation.Entities`,
  not `Atlas.SharedKernel`.** It needs `SimulationEventEnvelopeFactory`,
  which lives in Modules.Simulation — and the architecture's dependency
  direction requires SharedKernel to never depend on a Modules.* project.
  Putting the shared base class in the module that owns the dependency it
  needs, instead of forcing SharedKernel to reach for it, is what keeps
  `Atlas.ArchitectureTests` green without bending the rule.
- **The honest finding was "no fix needed."** `Tick()` measures 340 ns
  steady-state and ~3.6 µs mid-cascade on the real city — immeasurably
  small against the tick loop's one-per-real-second cadence.
  `FindSinglePointsOfFailure()` does show confirmed close-to-O(n³) growth
  on worst-case topology (41 µs → 1.83 ms → 20.25 ms at 12/60/150 nodes),
  but NOVA's real graph is 6 nodes — far below even the smallest
  benchmarked size, and comfortably microseconds. CLAUDE.md is explicit
  that a fix requires a real, demonstrated problem; here there isn't one,
  so the result is a documented growth curve (`docs/PERFORMANCE.md`, plus
  a short pointer comment on the method itself) for a future stage that
  might grow NOVA's entity roster substantially — not a rewrite invented
  to solve a problem that doesn't exist yet.
- **Chain topology, not a bigger version of NOVA's city, for the
  DependencyGraph benchmark.** A straight chain is the worst case for
  `IsSinglePointOfFailureFor` — every node genuinely is a SPOF for
  everything downstream of it, so `FindSinglePointsOfFailure` does the
  maximum possible number of BFS traversals for a graph of that size.
  Benchmarking the worst case, not a guessed "realistic" shape, is what
  makes the growth-curve numbers trustworthy.

**Why**: CLAUDE.md's non-negotiable rule 6 ("diagnose before fixing")
and the project's standing "do not promise before benchmarking" rule both
apply directly to performance work — this stage exists to produce real
numbers, not to find an excuse to rewrite something that was never
measured as slow.

**Verification**: `dotnet build Atlas.slnx` (0 warnings/errors),
`dotnet format Atlas.slnx --verify-no-changes` (clean), full unit +
architecture test suite (199/199, 2/2), live scenario run confirming the
entity refactor's cascade behavior, and the actual BenchmarkDotNet run
whose results are recorded in `docs/PERFORMANCE.md`.

**Next**: Stage 14 — Cloud Deployment.

## Stage 12 — UI Overhaul — 2026-08-21

**What changed**: `Atlas.Web` had never actually been styled — no CSS
framework was ever loaded (just Blazor template leftovers: Bootstrap
validation-class rules referencing undefined `--bs-*` variables, an
unstyled `<table>`), and the six live pages each carried their own
copy-pasted inline navigation links. Replaced that wholesale: a real
dark operations-console design system (`wwwroot/app.css` — CSS custom
properties for color/spacing/type, a shared `.card`/`.badge`/`.btn`
vocabulary), a proper page shell (`MainLayout.razor` — a header and a
`NavLink`-based nav bar with automatic active-state highlighting,
replacing every page's duplicated inline links), and the single biggest
visual addition: `CityMap.razor`, a live SVG topology diagram of NOVA's
six entities, color-coded by real-time `EntityState`, reused on City
View, Replay (per historical frame), and What-If (per branch, side by
side).

**Key decisions**:
- **The city map is a deliberate schematic layout keyed by entity
  *type*, not literal `GeoLocation` coordinates.** `EntitySnapshotDto`
  (what actually streams over SignalR) never carried `Location` — adding
  it would have meant touching `EntityStateChangedEvent`, the durable
  event-log JSON, `ReplayTimelineBuilder`, and every one of six entity
  classes' event-construction code, for coordinates that
  `BuiltInScenarios` assigns as small distinguishing offsets, not a
  layout actually designed to look good on a map (`GeoLocation`'s own
  doc comment: "no real-world geodesy requirement" — NOVA is fictional).
  A hand-placed topology diagram (source on the left, fan-out following
  the real dependency graph) reads better than auto-scaled raw
  coordinates would for a 6-node graph anyway — the same choice a
  Kubernetes or cloud-architecture dashboard makes. The dependency edges
  it draws mirror `BuiltInScenarios.CityDependencies` at the type level,
  asserted in the component rather than fetched — no live
  dependency-graph feed exists over SignalR (a real future addition, not
  needed to make this stage's map correct for the built-in scenarios,
  which is what it needs to be).
- **`StatusBadge` is one shared static class, not per-page duplication**
  — separate mappings for `EntityState` (also used by `CityMap`'s own
  inline-style color lookup, kept separate since SVG needs a CSS custom
  property reference, not a class name), incident severity (a distinct
  scale from `EntityState` — they only coincide at "Critical"), incident
  workflow status (open statuses read as attention-needed, closed ones
  as settled), plus two page-local mappings (`ResilienceLab`'s Polly
  `CircuitState`, `AICommander`'s `InterventionStatus`) that don't fit
  the shared vocabulary.
- **What-If's intervention target picker was quietly still PowerPlant-only**
  — a real functional gap left over from Stage 11's `IFailable`
  generalization (`CommsHub`/`TrafficSignal`/`PaymentGateway` all became
  directly failable, but the UI that lets a human pick a target for a
  what-if intervention never got told). Caught and fixed while touching
  this page for styling, not a separate pass — widened to every
  `IFailable` type, with the same "no live capability flag over SignalR"
  reasoning `CityMap` already established for its own type-keyed layout.

**Why**: Direct user request ("extremely improve the UI"), the second of
the four-part push agreed after Stage 11 (content → **UI** →
performance/code quality → cloud deployment).

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors
  (both `Atlas.Web` alone after each page and the full solution).
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — **199/199 passing** (unchanged — this stage touched
  only `Atlas.Web`, which has no dedicated unit test project; its
  correctness was verified live instead, matching every prior stage's
  "browser/HTTP-facing behavior is verified live" precedent).
- **Live, end-to-end, against the real stack**: confirmed via `curl`
  against the server-prerendered HTML that the design system loads, the
  shared nav's active-link highlighting works, and the city map renders
  all 6 entities with all 6 dependency edges. Triggered "Network Outage"
  and confirmed both the city map's SVG ring colors *and* the entity
  table's badges switched to critical (red) for CommsHub/Hospital/
  PaymentGateway while PowerPlant/PowerGrid/TrafficSignal stayed healthy
  (green) — the visual state genuinely tracks live simulation data, not
  static markup. Confirmed What-If's target picker now lists all four
  `IFailable` entity types. Spot-checked Incidents' severity/status
  badges render with real, varied data (a live mix of critical/degraded/
  healthy/warning after the trigger).
- Cleaned up: stopped both apps, `docker compose down`, removed scratch
  files.

**Two follow-up rounds of direct user feedback, both addressed before
this stage closed**:

1. *"The map is really bad, fix the issue of map being zoomed, make it
   3d."* Root cause of the zoom: `CityMap.razor`'s SVG used
   `viewBox="0 0 100 80"` with pixel-scale magic numbers (node radius
   6-7.5, font-size 9-11) inside it — those aren't pixels in an SVG,
   they're viewBox *units*, so an 11-unit label was proportionally
   ~14% of the entire canvas height, and a 6-7.5-unit circle wasn't much
   smaller — everything looked zoomed because relative to the canvas it
   effectively was. Rebuilt as a real isometric projection: each entity
   is now a three-faced extruded block (top/left/right, CSS
   `brightness()`-shaded for the standard isometric-cube look) standing
   on a floor-tile grid positioned by dependency-graph depth, on a
   properly-scaled `0 0 420 300` viewBox. Chose precise SVG polygon math
   over CSS 3D transforms (`perspective`/`rotateX`/`preserve-3d`)
   deliberately — there's no browser in this environment to eyeball a
   live 3D transform render in, but every polygon coordinate here is a
   plain, hand-verifiable number. Caught a second real bug in the same
   pass, live: the tallest building's (`PowerPlant`) type label rendered
   at `y=7.5` against a 300-tall viewBox — clipped almost exactly against
   the top edge. Fixed by increasing the vertical projection offset with
   real headroom margins computed for the tallest/shortest buildings,
   re-verified the fix landed (`y=37.5`) before moving on.
2. *"Make sure it is not in the claude default template form of UI,
   make it extremely unique."* The first design-system pass (dark
   background, blue accent `#4fa3ff`, rounded pill badges, soft
   drop-shadow cards, 8px border-radius everywhere) was functionally
   fine but is *the* generic look most AI-generated dashboards default
   to — recognizable as a template, not as ATLAS. Replaced with
   something actually motivated by what this tool models: real
   SCADA/industrial-control-room systems (the literal thing "power grid
   + hospital + comms hub dependency monitoring" represents) use
   monochrome phosphor terminal displays, not rounded SaaS-product
   chrome. New palette: near-black background, phosphor-green body text,
   a distinct amber accent (dual-tone, not a single accent color),
   `border-radius: 0` throughout, a real monospace display face
   (JetBrains Mono via Google Fonts — a normal browser page, not a
   sandboxed environment, so loading one is low-risk) as the *primary*
   font, not just for code. Distinctive motifs tying every page back to
   one visual language: bracketed HUD-style corner marks on every panel
   (`.card`, `.city-map-wrap`, `.what-if-column`), `[ BRACKETED ]`
   buttons, `■`-block status badges instead of rounded dots, `//`/`>`
   comment-style prefixes on headings, a `$ ` prompt prefix on the live
   event stream, an animated blinking cursor after the brand mark, and a
   faint scanline overlay (`pointer-events: none`, low opacity,
   `mix-blend-mode: overlay` — atmosphere, not a readability hazard).
   Semantic status colors (healthy/degraded/warning/critical/offline/
   recovering) deliberately stayed full-color rather than true
   monochrome — legibility for what actually matters (is this entity OK)
   wins over strict theme purity. One real CSS bug caught while writing
   this: `content: "\25A0 "` (a status-block glyph followed by a space)
   — CSS consumes a single trailing space after a hex escape as the
   escape's own terminator, not literal content, so the space would have
   silently never rendered; fixed with an explicit `\0020` escape for
   the space itself.

**Verification (both follow-up rounds)**: `dotnet build -p:TreatWarningsAsErrors=true`
(0/0), `dotnet format --verify-no-changes` (clean), `dotnet test`
(199/199, unchanged). Live: confirmed the isometric map's SVG polygon
coordinates against hand-calculated isometric-projection math (exact
match), confirmed no out-of-bounds/clipped coordinates across all six
buildings after the label fix, confirmed the Google Fonts stylesheet
and the new CSS variables serve correctly, confirmed all six pages
still load, and re-confirmed Network Outage still drives the right
live color changes (3 critical / 3 healthy) through the redesigned map.

**Next**: Stage 13 (Performance & Code Quality Pass) — benchmark-driven,
per `CLAUDE.md`'s "do not promise before benchmarking" rule.

## Stage 11 — Expanded City Content — 2026-08-21

**What changed**: NOVA grows from the original three-entity vertical
slice (PowerPlant, PowerGrid, Hospital) to six, adding `TrafficSignal`
(Transport), `CommsHub` (Communications), and `PaymentGateway` (Commerce)
— docs/DOMAIN_SPEC.md — each with real dependency-based behavior, not
decoration. `Atlas.Modules.Scenarios.BuiltInScenarios` fills in three of
its previously-honestly-empty catalog entries with real content: Network
Outage (CommsHub fails directly), Major Traffic Accident (TrafficSignal
fails directly, stays contained), and Payment Network Failure
(PaymentGateway fails directly, stays contained) — 7 of the 10 named
scenarios are now fully modeled, up from 4. The original four energy
scenarios (Normal Day, Power Grid Failure, Heatwave, Unknown Failure)
were extended to the full six-entity roster too, so the existing cascade
demo now shows the whole city reacting, not just three entities.

Requested directly by the user ("populate the city with more buildings"),
as the first of a four-part push: expanded content (this stage) → UI
overhaul → performance/code quality pass → cloud deployment, reprioritized
ahead of the original ROADMAP.md order (the old Stage 11
"Objectives/constraints model" etc. moves to Stage 15, unstarted — see
ROADMAP.md's renumbering note).

NOVA's dependency graph stops being one linear chain: PaymentGateway
depends on CommsHub, not PowerGrid directly, making PowerPlant →
PowerGrid → CommsHub → PaymentGateway a genuine three-hop chain; Hospital
now depends on *both* PowerGrid and CommsHub, a real fan-in — losing
network connectivity alone is a distinct, real failure mode from losing
power, even with the lights on.

**Two extractions, both driven by an actual second use, not
speculative**:
- **`IFailable`** (`Atlas.Modules.Simulation`) — `PowerPlant`'s own
  `Fail`/`BeginRecovery`/`CompleteRecovery` promoted to an interface once
  `CommsHub`, `TrafficSignal`, and `PaymentGateway` all needed the exact
  same "a scenario can act on this entity directly" capability.
  `SimulationWorld.ApplyScheduledEvent` dispatches to any `IFailable`
  entity now, exactly the change a comment in that method had been
  anticipating since Stage 5. Every implementation guards against a
  duplicate/overlapping trigger reaching an already-transitioned entity
  (a real cascade *and* a direct schedule, or two direct schedules)
  being a no-op instead of throwing `InvalidEntityStateTransitionException`
  — a real latent gap that existed in `PowerPlant` since Stage 2,
  retrofitted here once combining `IFailable` with `ICascadeReactive` on
  the same entity (`CommsHub`, `TrafficSignal`, `PaymentGateway`) made it
  reachable in practice, not just in theory.
- **`UpstreamDependencyTracker`** (`Atlas.Modules.Simulation.Entities`)
  — extracted once `Hospital` needed a second real dependency: critical
  the moment *either* fails, healthy again only once *both* have
  recovered, which the single `_hasPower` bool every entity used before
  this could not express (it would have wrongly reported "recovered" the
  moment just one of two failed dependencies came back). Deliberately
  immutable-by-replacement rather than a mutated `HashSet` in place —
  `SimulatedEntity.Clone()`'s own doc comment is explicit that
  `MemberwiseClone` is only correct when every field is immutable or a
  value type; an immutable-by-replacement reference type satisfies that
  same guarantee without needing a bespoke deep-copying `Clone` override
  on every entity that has one (the type's own doc comment has the full
  reasoning). `PowerGrid` was also migrated to it, for one tested
  implementation instead of near-duplicated reaction logic per entity.

**Key decisions**:
- **No domain-specific event invented for TrafficSignal/PaymentGateway
  failures** — docs/DOMAIN_SPEC.md's Transport/Commerce event lists
  don't have a clean match for "the entity itself went down" (they're
  about vehicles/transactions, not the infrastructure), so both emit
  only the generic `EntityStateChangedEvent`, same honest-scoping
  precedent `PowerGrid`/`Hospital` already set in Stage 5. `CommsHub`
  does get one — `NetworkFailureEvent` — because DOMAIN_SPEC's
  Communications events name that exact case.
- **Scenario timing is real seconds, not simulated minutes/hours** for
  the three new scenarios — caught live, before verification finished:
  the first draft scheduled events in `TimeSpan.FromMinutes(...)`,
  forgetting that `ISimulationClock` runs 1:1 with wall-clock time (no
  acceleration exists yet), which would have meant waiting 20–45 real
  minutes to see a scenario actually do anything. Rescaled to seconds,
  matching `Power Grid Failure`'s existing fast-demo pacing
  (`ScheduledEvent(TimeSpan.FromSeconds(30), ...)`) rather than
  `Heatwave`/`Unknown Failure`'s deliberately slow-burn, hours-long
  scenarios.
- **PaymentGateway depends on CommsHub, not PowerGrid directly** — a
  more realistic dependency (payment processing needs connectivity more
  directly than raw power) that also happens to demonstrate the
  dependency graph at real depth for the first time, rather than
  everything hanging one hop off PowerGrid.

**Why**: Direct user request, executed as the first of four agreed
pieces (see "What changed"); also fills in exactly the placeholder
scenario catalog entries `BuiltInScenarios`'s own doc comment had been
naming as "waiting for entity types that don't exist yet" since Stage 4.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors.
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — **199/199 passing** in the fast suite (24 new: the
  tracker's satisfaction/flip/immutability semantics including the
  exact "recovering from only one of two failures" case a single bool
  couldn't express; each new entity's cascade reaction, direct
  Fail/BeginRecovery/CompleteRecovery cycle, and the no-op-not-a-crash
  guard). Two pre-existing tests were updated to match genuinely new,
  correct behavior rather than reverted: `PowerPlantTests` now asserts
  `CompleteRecovery` without a prior `BeginRecovery` is a no-op (was:
  asserted it threw — the old behavior was the bug this stage fixed);
  `ScenarioRunnerTests`' "unsupported entity type" test swapped its
  placeholder type name since `TrafficSignal` stopped being unsupported
  mid-stage.
- **Live, end-to-end, against the real stack**: ran Network Outage
  against a real `Atlas.Api` (Postgres + RabbitMQ via `docker compose`)
  and confirmed via `/api/incidents` that CommsHub, Hospital, and
  PaymentGateway all went Critical while PowerPlant, PowerGrid, and
  TrafficSignal never appeared in the incident list at all (confirming
  the failure mode is genuinely independent of the power chain, not a
  relabeled outage) — then confirmed all three incidents correctly
  auto-resolved once CommsHub's scheduled recovery completed. Confirmed
  all six entities render on `Atlas.Web`'s dashboard (`curl` against the
  server-prerendered HTML).
- Cleaned up: stopped both apps, `docker compose down`, removed scratch
  logs.

**Next**: Stage 12 (UI Overhaul) — scope to be defined; the six-entity
city now gives it real content to actually show.

## Stage 10 — AI Incident Commander — 2026-08-21

**What changed**: The AI Incident Commander (`docs/ARCHITECTURE.md` §10)
finally lands — a real `IChatClient`, eleven typed tools, structured
output, and a human approval gate, all working end to end against a
real cascading failure. `Atlas.Modules.Interventions` gets its first
real content: `Intervention`'s lifecycle (`Proposed → Approved/Rejected`,
`Approved → Applied`), the `IInterventionProposer`/`IInterventionStore`
split ADR-007 always planned, and `InMemoryInterventionStore`, which
applies an approved intervention to the *live* world by reusing Stage
8's own `SimulationWorld.ApplyIntervention` through a new
`ILiveInterventionApplier` (`Atlas.Modules.Simulation`) rather than
reinventing it. `Atlas.Modules.AI` gets `IncidentCommanderTools` (the
typed tool set), `IncidentCommanderService` (orchestration), and
`AIModule`. `Atlas.Api` gets `POST /api/ai/ask` and the
`/api/interventions` review surface (list/approve/reject/apply);
`Atlas.Web` gets `/ai`. A new architecture test,
`InterventionAiBoundaryTests`, reads `Atlas.Modules.AI.dll`'s own
type-reference metadata and fails the build if it ever names
`IInterventionStore` or `InMemoryInterventionStore` — ADR-007's
human-in-the-loop guarantee enforced structurally, the same IL-metadata
technique Stage 0's `ModuleBoundaryTests` already established, not
`NetArchTest` (still unavailable — see Stage 0's entry).

**A mid-stage pivot, before any of the above was built**: the original
plan (`docs/ARCHITECTURE.md`'s Stage -1 draft) named Anthropic Claude as
the AI provider. Reaching Stage 10 for real, that needed a paid API key
— the one piece of infrastructure in this entire project that would
have broken the "fully local and free" pattern every other choice
(Postgres, RabbitMQ) already committed to. Pivoted to a fully local
model via **Ollama** instead — `docs/adr/0012-local-llm-via-ollama.md`
has the full reasoning, including the live test (this machine's RTX
3050, 6GB VRAM) that picked `qwen3:8b` over other candidates
specifically for confirmed tool-calling reliability at that size.
`Microsoft.Extensions.AI`'s `IChatClient` stays the actual abstraction
boundary either way, exactly as originally designed — only the
concrete provider registered in `Atlas.Api`'s composition root changed.

**A real limitation, found and fixed live, not by a unit test written in
advance** — same discipline as Stage 5's, 7's, and 9's live-caught bugs:
asking the AI a question that needed both tool calls and structured
output in one request produced *confidently wrong* answers — fabricated
incident counts that looked exactly like real tool output but weren't.
Isolated via a raw request to Ollama's `/v1/chat/completions` with both
`tools` and `response_format` set: the model's own reasoning trace shows
it *intending* to call the tool ("I should structure the tool call
correctly...") but then emitting fabricated JSON matching the schema
instead of a real `tool_calls` response. Dropping either `tools` or
`response_format` alone fixed it in isolation, confirmed the same way.
Fixed in `IncidentCommanderService.AnalyzeAsync` by splitting every turn
into two requests: phase 1 offers tools with no response format
constraint and lets `UseFunctionInvocation`'s middleware run its full
multi-turn tool-calling loop; phase 2 is a second, tool-free request
over the same transcript asking the model to restate its findings in
`IncidentAnalysis`'s shape. Re-verified live afterward against the exact
question that had produced the fabricated numbers — now correctly
reports the real, tool-sourced counts (0 open incidents against a
freshly-started "Normal Day," matching `/api/incidents` directly).

**A second, smaller gap found live**: the very first tools list didn't
include any way to discover an entity's *name* — every other tool
(`InspectEntity`, `GetDependencyGraph`) requires one as input, and there
was no directory to look one up in. The model correctly recognized this
gap itself rather than guessing a plausible-sounding name ("I cannot
directly list all entities... there is no function provided"). Added
`ListEntities` (mirrors what the live dashboard already shows) and
re-verified: the same question then correctly named and correctly
reported the status of all three real entities.

**A third bug, caught by the AI evaluation harness before it ever
reached a browser**: `/api/interventions` serializes `Intervention.Status`
as `InterventionStatus`'s plain numeric ordinal (`System.Text.Json`'s
default enum behavior across this whole app, confirmed live — not a
string), but both `Atlas.Web/AICommander.razor`'s `InterventionDto` and
the eval harness's own first draft declared `Status` as `string` and
compared it against `"Proposed"`/`"Approved"`. Deserializing a JSON
number into a C# `string` property throws — the `/ai` page's
intervention table would have thrown a `JsonException` on first load,
not just rendered the wrong buttons. Fixed both call sites to use `int`
with named status constants; re-verified live (`curl http://localhost:5042/ai`
after a real proposal existed) that the page renders correctly and the
right buttons appear for each status.

**Key decisions**:
- **`IInterventionProposer`/`IInterventionStore` two-interface split**
  (`Atlas.Modules.Interventions`) is what makes ADR-007's human-in-the-loop
  guarantee checkable by a machine, not just true by convention:
  `Atlas.Modules.AI`'s constructor-injected dependency is typed as the
  narrow interface, which has no method capable of transitioning an
  `Intervention` past `Proposed` — and `InterventionAiBoundaryTests`
  fails the build if the assembly ever references the broader one
  regardless of whether anything actually calls it.
- **Tool result shapes are small, purpose-built DTOs**
  (`Atlas.Modules.AI/ToolResults.cs`), never the full domain objects the
  underlying services return — `docs/ARCHITECTURE.md` §10's
  context-curation requirement, applied literally: `GetIncidentTimeline`
  returns an incident's summary plus a bounded recent-events window, not
  the full domain `Incident` plus an unbounded event log.
- **What-if branch requests cross the Modules.AI boundary as strings,
  not the `ScheduledEventAction` enum** — the same "string-typed action,
  parsed internally" pattern `ILiveInterventionApplier` established,
  applied a second time (`WhatIfBranchRequest`/`WhatIfInterventionRequest`
  in `Atlas.Modules.Simulation`, with a new `IWhatIfService.Compare`
  overload) so `Atlas.Modules.AI`'s tools never need a disallowed
  transitive reference to `Atlas.Modules.Scenarios` just to name an
  action. `Atlas.Api`'s `WhatIfApi` was refactored to reuse these same
  types instead of its own locally-duplicated records, once they existed
  for Modules.AI's sake anyway.
- **The AI evaluation harness lives in `Atlas.EndToEndTests`, opt-in via
  `ATLAS_LIVE_EVAL=1`** (`LiveEvalFactAttribute`, a small custom
  `FactAttribute` reading the environment variable at discovery time —
  xunit 2.9 has no built-in dynamic skip) — needs the full live stack
  (Atlas.Api + Postgres + RabbitMQ + Ollama), so it never runs as part
  of a plain `dotnet test`, matching every earlier stage's "DB/infra-
  touching things are verified live, not part of the fast test suite"
  precedent, just made structural now that a project genuinely warrants
  its own dedicated live-evaluation home.

**Why**: Required `ROADMAP.md` Stage 10 checklist items and ADR-007's own
stated plan — the context-curation layer, typed tools, structured
output, the human-approval gate, and the evaluation harness this
project's `Modules.Interventions`/`Modules.AI` placeholder structure has
been waiting for since Stage -1.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors,
  via a fully clean rebuild.
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — **175/175 passing** in the fast suite (Unit +
  Integration + Architecture): 40 new (Intervention's state machine,
  `InMemoryInterventionStore` including the "apply fails, stays
  Approved" case, `LiveInterventionApplier`, and
  `IncidentCommanderTools`' pure logic — dependency-graph SPOF
  detection, metrics counting, historical-incident filtering, what-if
  delegation — exercised with fakes, no `IChatClient` involved).
  `InterventionAiBoundaryTests` and `ModuleBoundaryTests` both pass
  against the real, now-populated `Atlas.Modules.AI.dll`, not an empty
  placeholder assembly.
- **Live, end-to-end, against the real stack** (Postgres + RabbitMQ via
  `docker compose`, Ollama with `qwen3:8b` loaded, `Atlas.Api`/`Atlas.Web`
  run directly): asked real questions against a freshly-started "Normal
  Day" and a real "Power Grid Failure" cascade; confirmed accurate,
  tool-sourced answers (entity status, incident counts cross-checked
  directly against `/api/incidents`) and a correct root-cause analysis
  naming `PowerPlant-01` — not a downstream symptom — as the actual
  cause of a real cascading failure. All three live bugs above were
  caught and fixed during this pass, then re-verified.
- **`ATLAS_LIVE_EVAL=1 dotnet test tests/Atlas.EndToEndTests` —
  4/4 scenarios passing** (`AIIncidentCommanderEvalTests`, ~9 minutes
  total against real Ollama inference): correctly named all three real
  entities by name; correctly identified `PowerPlant-01`, not a
  downstream symptom, as a real cascading failure's root cause (3m33s);
  correctly proposed a real, human-reviewable intervention for a failed
  entity (2m30s); and correctly reported the actual open-incident count
  cross-checked against `/api/incidents` directly, rather than the test
  assuming a clean-slate `0` (a test-design bug caught on the first
  run — the long-lived dev-session `Atlas.Api` already had real
  incidents open from earlier manual verification, and the AI reported
  them accurately; the test's assumption was wrong, not the model — see
  `AIIncidentCommanderEvalTests.cs`'s doc comment on that test). The
  "propose an intervention" scenario also needed the harness's own
  client timeout raised from 5 to 10 minutes after a longer
  investigate-then-propose tool chain was cut off mid-request the first
  time — a genuine, now-documented characteristic of this model on this
  hardware for longer chains, not a hang.
- Cleaned up: stopped both apps, `docker compose down`, removed scratch
  logs.

**Next**: Stage 11 (Optimization) — the first stage explicitly about
making an already-working system faster/leaner, not adding a new
capability.

## Stage 9 — Resilience Lab — 2026-08-21

**What changed**: RabbitMQ joins Postgres as real local infrastructure
(`docker-compose.yml`, `Atlas.AppHost`, ADR-006) — the first genuinely
new piece of infrastructure since Stage 6's Aspire work. `Atlas.Modules.Incidents`
gained a real MassTransit message, `CommandCenterNotification` (named
after docs/DOMAIN_SPEC.md's Emergency Services "CommandCenter" concept,
not a full `EmergencyResponseUnit` simulation — see its own doc comment
for why that would have been manufactured depth), published by
`CommandCenterNotificationPublisher` whenever `IncidentDetector` raises a
High/Critical incident. Unlike every other cross-module reaction so far,
this one goes through a real broker, not the in-process mediator —
deliberately, since durable delivery is the actual point (an in-memory
event lost mid-process is gone forever; a queued message survives a
restart).

The consumer side (`Atlas.Api/ResilienceLab/`, plus the pure logic in
`Atlas.Modules.Incidents/ResilienceLab/`) is where all nine
docs/DOMAIN_SPEC.md resilience patterns actually get demonstrated
against a controllable, injectable failure
(`IResilienceFaultInjector` — None/Exception/Timeout/Latency, a
failure rate, a fixed latency, settable live via `POST /api/resilience/fault`):
MassTransit's own receive-endpoint middleware handles **retry +
exponential backoff**, **bulkhead** (`ConcurrentMessageLimit`), and
**backpressure** (`PrefetchCount`); a singleton Polly pipeline
(`CommandCenterResiliencePipeline`) layers **timeout**, **circuit
breaker**, and **fallback** around the actual simulated call
(`CommandCenterClient`); a three-state `IdempotencyStore` implements the
**idempotent-consumer** pattern (see below for why three states, not a
flag); and MassTransit/RabbitMQ's own `_error` queue is the **dead-letter
queue** — genuinely reachable, confirmed live (see Problem Solving).
`Atlas.Web` gets `/resilience`: fault controls, a manual trigger button
(with a "repeat last incident" button specifically for demonstrating
idempotency), and live counters polled once a second.

**Two real bugs, both caught by live verification, not by a unit test
written in advance** — worth documenting plainly, same as Stage 5's and
Stage 7's:
- **Idempotency was marking a message "done" before attempting it, not
  after.** A transient failure that MassTransit correctly retried got
  its retry silently treated as an already-seen duplicate and skipped —
  defeating retry entirely, invisible until watching real fault
  injection produce `duplicatesSkipped` counts that made no sense for
  fresh, never-repeated incident IDs. Fixed by moving from a single
  processed/not-processed flag to three states (`TryBeginProcessing` /
  `MarkCompleted` / `MarkFailed` — `IIdempotencyStore`'s doc comment has
  the full reasoning), so a failed attempt clears the way for its own
  retry while a genuinely concurrent or later duplicate is still
  blocked. A new test (`MarkFailed_allows_a_retry_of_the_same_key_to_proceed`)
  encodes the exact bug so it can't silently return.
- **A Windows-only test-teardown crash**: MassTransit logs a message
  while its hosted service stops, and on Windows that occasionally raced
  against the (unrelated, Windows-Service-oriented) EventLog logging
  provider's own shutdown, throwing `ObjectDisposedException` from
  inside `WebApplicationFactory.DisposeAsync()` and failing integration
  tests that have nothing to do with messaging. `Atlas.ServiceDefaults`
  now filters that provider out entirely (`AddFilter<EventLogLoggerProvider>`,
  Windows-guarded) — ATLAS never wanted OS event log entries anyway.

**Key decisions**:
- **MassTransit is pinned to 8.5.10, not "latest."** `dotnet add package`
  resolved 9.2.0, which refused to start without a commercial license
  (`SetLicense`/`MT_LICENSE` — confirmed live, `Atlas.Api` wouldn't boot).
  A personal learning project has no business requiring a paid license
  for its message bus; 8.5.10 is the last fully open-source release and
  has everything this stage needs. Recorded directly in
  `Directory.Packages.props`'s comment, not just here.
- **The resilience-lab logic lives in `Atlas.Modules.Incidents`, the
  MassTransit-specific glue in `Atlas.Api`** — not the original "put it
  all in Atlas.Api" design. This dev machine's Application Control
  policy (Windows 11 Smart App Control, confirmed via the CodeIntegrity
  event log) blocks `testhost.exe` from loading a locally-built,
  unsigned `Atlas.Api.dll` once it references `MassTransit.RabbitMQ` —
  the same class of restriction Stage 0's ArchitectureTests already
  worked around for `Assembly.LoadFrom`, now hitting ordinary
  project-reference test loading too. Since .NET loads assemblies
  lazily, moving the pure logic (fault injector, idempotency store,
  telemetry, the Polly pipeline, the simulated client) to
  `Atlas.Modules.Incidents.ResilienceLab` — which never references
  `MassTransit.RabbitMQ`, only plain `MassTransit` — means tests
  exercising it never trigger the block, while the actual `IConsumer<T>`
  and bus wiring (which *do* need the RabbitMQ transport) stay in
  `Atlas.Api` where transport config already lives. A genuine
  improvement in the module split, not just a workaround: "how a
  message gets processed" now cleanly separates from "which transport
  carries it".
- **Circuit breaker and fallback are layered so only `BrokenCircuitException`
  triggers the degraded path** — a transient failure must propagate
  out so MassTransit's own retry can act on it; catching everything in
  the fallback would mean retry never fires. `CommandCenterResiliencePipeline`'s
  doc comment has the full layering (Fallback outermost, Circuit Breaker,
  Timeout innermost) and cites the live-verified emergent behavior this
  produces (next point).
- **Under sustained failure, the circuit breaker's fallback usually
  rescues messages before MassTransit's own retries exhaust into the
  DLQ — confirmed live, both ways.** With `MinimumThroughput = 4`
  against a 5-retry policy, one persistently-failing message's own
  retries are typically enough to trip the shared circuit partway
  through its own sequence; once open, its remaining attempts succeed
  via fallback rather than faulting. Verified this wasn't just
  "unreachable" by temporarily raising `MinimumThroughput` far past the
  retry count (disabling the circuit breaker's rescue) and confirming a
  message then genuinely exhausts into `command-center-notifications_error`
  exactly as MassTransit's dead-lettering promises — then reverted.
  Read as intentional division of labor, not a conflict: the circuit
  breaker is tuned to catch a *sustained* outage fast (its actual job);
  an intermittent failure that never pushes the shared ratio over
  threshold is exactly the poison-message case the DLQ exists for.
- **Duplicate/out-of-order message handling is demonstrated through the
  idempotency store** (repeat the same `IncidentId`, see it skipped),
  not a separate mechanism — the same key that protects a legitimate
  MassTransit retry from being wrongly deduplicated is what correctly
  *does* dedupe a genuine repeat delivery.
- **DB unavailability isn't re-demonstrated here** — Stage 6/7 already
  showed it live (`EventLogHandler` catching and logging Postgres
  failures without stopping the tick loop); Stage 9 focuses on the new
  failure surface this stage actually adds (a broker-mediated dependency
  call), not restaging an already-proven case.

**Why**: Required `ROADMAP.md` Stage 9 checklist items and ADR-006's own
commitment ("Stage 5-9... specifically for events that need to survive a
process restart... or are the actual subject of the Stage 9 Resilience
Lab") — the first stage where a message broker earns its place, per the
architecture doc's explicit "not before there's a real consumer of its
guarantees" reasoning.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors,
  via a fully clean rebuild.
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — **140/140 passing** (16 new: fault injector
  configuration/probability, idempotency store's three-state semantics
  including the retry-after-failure fix, and — the riskiest hand-assembled
  part of this stage — the Polly pipeline's actual composition: a
  transient failure propagates out uncaught, a successful call never
  trips the circuit, and repeated failures open the circuit *and* the
  delegate genuinely stops being invoked once open, verified directly
  against Polly rather than only trusted to work via a live run).
- **Live, end-to-end, against real RabbitMQ + Postgres**: confirmed
  `Atlas.Api` connects (`Bus started: rabbitmq://localhost/`) and the
  consumer binds. Exercised via REST and the `/resilience` UI: a healthy
  trigger succeeds; injecting `Exception` at 100% opens the circuit
  (confirmed via `command-center-notifications_error`'s message count
  after temporarily disabling the circuit breaker, per the emergent-behavior
  finding above) and subsequent calls fall back; repeating the same
  `IncidentId` is correctly skipped as a duplicate and *not* miscounted
  as a failed retry (the bug above, confirmed fixed); a real "Power Grid
  Failure" cascade auto-published 3 real `CommandCenterNotification`s
  (matching the 3 real incidents detected) with no fault injected, all
  3 succeeded, and the circuit — left open from the prior fault-injection
  test — recovered to Closed via a successful half-open trial, entirely
  through the real flow, not the manual trigger shortcut. Checked RabbitMQ's
  management UI (`http://localhost:15672`) directly for queue state
  throughout rather than only trusting the app's own counters.
- Cleaned up: stopped both apps, `docker compose down`, removed scratch
  logs.

**Next**: Stage 10 (AI Incident Commander) — the context-curation layer,
typed tools, structured output, and the human-approval gate (ADR-007)
this project's whole `Modules.Interventions`/`Modules.AI` placeholder
structure has been waiting for.

## Stage 8 — What-If Simulations — 2026-08-21

**What changed**: `Atlas.Modules.Simulation` gained the full branching
mechanism ADR-010 specified: `SimulationWorld.Clone(ISimulationClock)` —
a full, independent copy of a world's exact current state (every entity
via the new `ISimulatedEntity.Clone()`, the dependency graph via the new
`DependencyGraph.Clone()`, cascade/announcement bookkeeping) — with its
own forked PRNG (`IDeterministicRandom.Fork()`) and its own `RunId`, plus
`SimulationWorld.ApplyIntervention(...)` for layering one hypothetical
scheduled action onto a branch without touching its Scenario's own
schedule. `WhatIfService`/`IWhatIfService` orchestrates N branches from
one source world, ticking each forward independently and returning every
branch's per-tick outcome side by side (`WhatIfComparisonResult`, reusing
Stage 7's `ReplayFrame`/`EntitySnapshotDto`). `Atlas.Api` exposes `POST
/api/what-if/compare`; `Atlas.Web` gets `/what-if` — pick a target
PowerPlant, an action, a delay, and a tick count, and compare "Do
Nothing" against the intervention with the same Play/Pause/Step/scrub
controls Stage 7's replay page uses, applied to two branches' frame
arrays at once instead of one run's.

A new `FixedStepSimulationClock` had to be built alongside the obvious
cloning pieces: `WhatIfService` ticks a branch forward in a tight
synchronous loop (no real waiting between ticks — a what-if answer
shouldn't take as long to compute as the scenario itself would take to
play out), and every existing `ISimulationClock` mode derives simulated
elapsed time from a real wall-clock delta between calls. Under a tight
loop that delta is near-zero and — worse — however close to zero depends
on CPU speed, which would have made a branch's outcome nondeterministic
(a live violation of ADR-009 specifically for branches). `FixedStepSimulationClock`
advances by the same fixed duration every `Tick()` regardless of real
time, sidestepping the problem entirely.

**Key decisions**:
- **The what-if mechanism lives entirely in `Modules.Simulation`, not
  `Modules.Interventions`** — a revision of the original Stage -1 plan,
  explained in `Modules.Interventions/README.md`. A what-if branch is a
  pure, disposable computation with no lifecycle, no approval, and
  nothing persisted; `Modules.Interventions`' actual job (the
  `Proposed → ... → Completed` lifecycle, ADR-007's human approval gate,
  applying an effect to the *real* live world) doesn't exist until
  Stage 10 gives it something to propose.
- **A branch's events are computed but never published.** They're
  hypothetical — publishing them would durably log them into Stage 7's
  event log as if they really happened, broadcast them to the live
  dashboard, and feed Modules.Incidents' detector, none of which has a
  notion of "this was just a what-if". A branch's `ReplayFrame`s are
  built directly from each entity's live state after each tick instead.
  Incident detection *inside* a branch is a reasonable future addition
  (a throwaway, branch-scoped detector) once something actually needs
  it — not built here since nothing does yet.
- **A clone's PRNG is *forked*, not cloned.** `System.Random` exposes no
  way to copy its exact internal state, and ADR-010 asks for branches
  that don't observably influence each other's randomness anyway.
  `Fork()` draws one value from the parent's stream to seed an
  independent child — itself deterministic (same parent state -> same
  forked children, in order), so branch outcomes stay fully reproducible
  without needing `System.Random`'s internals.
- **A clone's RunId is fresh (`Guid.NewGuid()`), matching the same
  "downstream bookkeeping, not simulation output" reasoning `RunId`
  itself already documented in Stage 7** — a branch is a genuinely
  distinct run, not a continuation of its parent.
- **The what-if REST/UI surface only offers `PowerPlant` as an
  intervention target** — the only entity type `SimulationWorld.ApplyScheduledEvent`
  supports scheduled actions for today. Offering `PowerGrid`/`Hospital`
  in the picker would mean advertising something that 500s — an
  unlabeled-fake UI element `CLAUDE.md` rules out. `Atlas.Web`'s
  "Recover" action bundles `BeginRecovery` + `CompleteRecovery` (a
  genuinely two-step transition in this domain, mirrored by the built-in
  Heatwave scenario) as one convenience option, rather than exposing
  that two-step state machine to a user who just wants to ask "what if
  we recovered it".

**Why**: Required `ROADMAP.md` Stage 8 checklist items — the exact
final-demo capability `ROADMAP.md`'s "Final demonstration" section
names ("compare Do Nothing vs. Backup Generation branches"), now
generalized to any target/action/delay rather than hardcoded to one
scenario.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors,
  via a fully clean rebuild.
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — **124/124 passing** (12 new: 8 for the cloning
  primitives — entity/state preservation, independent mutation, fresh
  `RunId`, PRNG forking's independence *and* its own determinism,
  `FixedStepSimulationClock`'s fixed-rate advance, `DependencyGraph.Clone`'s
  independence, `ApplyIntervention`'s relative-to-now timing — plus 4 for
  `WhatIfService` against the full vertical slice: a "Do Nothing" branch
  staying Critical while a "Begin Recovery" branch fully recovers, frame
  count matching the requested tick count, the source world staying
  untouched, and sibling branches not influencing each other). One test
  bug surfaced and got fixed along the way: an early version of the
  `WhatIfServiceTests` setup called `plant.Fail(...)` directly instead of
  through a `ScheduledEvent`, which bypasses `SimulationWorld`'s cascade
  bookkeeping entirely (`_pendingCascadeSources`) — the resulting
  "cascade" silently never propagated to Grid/Hospital, caught by the
  test itself failing, not by a review; fixed by following
  `SimulationWorldCascadeTests`' established pattern (a real
  `ScheduledEvent`, processed by `Tick()`).
- **Live, end-to-end, against the real running vertical slice**: started
  "Power Grid Failure" against a live Postgres-backed `Atlas.Api`,
  waited for the full cascade (all three entities Critical, matching
  Stage 5/6/7's verification), then called `POST /api/what-if/compare`
  directly with a "Do Nothing" branch and a "Recover PowerPlant-01"
  branch (`BeginRecovery` immediately, `CompleteRecovery` one tick
  later) over 20 ticks — "Do Nothing" stayed fully Critical every tick;
  "Recover" showed PowerPlant Healthy by tick 1 and the *entire cascade
  reversed* (PowerGrid, then Hospital) by tick 20, matching the same
  one-hop-per-tick cascade timing Stage 5 established. Drove
  `Atlas.Web`'s `/what-if` page with Playwright against the same live
  world: picked PowerPlant-01, ran the comparison, confirmed the
  side-by-side tables at tick 1 and tick 20 (screenshot), and exercised
  Play (advanced from tick 1 to tick 6 in 3 seconds at 1x, matching
  Stage 7's playback design reused here).
- Cleaned up: stopped both apps, `docker compose down`, removed scratch
  logs.

## Stage 7 — Incident Replay — 2026-08-21

**What changed**: `Atlas.Modules.Simulation` gained a durable, append-only
event log (`event_log`, schema `simulation` — the first real table
`SimulationDbContext` has ever had) and the machinery around it:
`EventLogHandler<TEvent>`, one **open-generic** `IDomainEventHandler<>`
registration that automatically durably logs *every* event published
anywhere in the app — including `Atlas.Modules.Incidents`' events —
without this module ever referencing that one; `ReplayTimelineBuilder`,
the pure (no I/O, unit-tested) logic that folds an ordered event log back
into a `ReplayTimeline` of reconstructed `ReplayFrame`s, one per tick;
and `ReplayService`/`IReplayService`, the thin DB-loading glue around it.
`Atlas.Api` exposes `GET /api/replay/runs` (list past runs) and `GET
/api/replay/runs/{runId}/timeline` (the full reconstructed history of
one). `Atlas.Web` gets a third dashboard page, `/replay` — pick a run,
scrub a slider, Play/Pause/Step, adjustable speed — reusing the exact
`EntitySnapshotDto`/`IncidentBroadcast` shapes the live dashboard (Stage
3/6) already renders, so a replayed frame really does look like what the
live dashboard would have shown at that moment, not an approximation
with a different schema.

Two small but real gaps surfaced and got fixed along the way, both
necessary for reconstruction to actually be correct rather than merely
present:
- **`EntityStateChangedEvent` gained a `Health` field.** It only ever
  carried `NewState` before — enough for the live dashboard (which reads
  `Health` off the *live* entity object directly) but not enough to
  reconstruct a past tick's `Health` percentage from the log alone. An
  additive payload change (docs/ARCHITECTURE.md §8), not a breaking one.
- **A new `EntityRegisteredEvent`, emitted once per entity on the first
  tick after it's added to a `SimulationWorld`** (a new "step 0" ahead
  of docs/ARCHITECTURE.md §9's tick algorithm). Without it, an entity
  that never changes state — every entity in "Normal Day", for
  instance — would never appear in any `EntityStateChangedEvent` and
  would reconstruct as if it never existed. `SimulationWorld` also
  gained `RunId` (`Guid.NewGuid()`, not PRNG-derived — see its own doc
  comment for why ADR-009 doesn't apply), what every logged event for
  one run is grouped by.

**Key decisions**:
- **The whole run's timeline is prefetched in one response, not streamed
  frame-by-frame.** At this project's scale (a scenario runs for
  minutes, producing tens of ticks — ROADMAP.md's performance targets
  are explicitly not to be promised before benchmarking) this is the
  *simpler* design, not a more complex one: play/pause/step/speed become
  pure client-side state scrubbing an array already in memory, no
  SignalR, no per-frame round trip, no server-side "replay session"
  state machine to keep in sync with a client. See `ReplayTimeline`'s
  doc comment for exactly when this would need revisiting.
- **`EventLogHandler<TEvent>` is a singleton that opens its own DB scope
  per event, not a scoped service.** `InProcessDomainEventPublisher`
  (ADR-002) resolves handlers from the *root* DI container — a scoped
  `SimulationDbContext` resolved that way would throw or silently become
  a single shared instance for the app's lifetime. `SimulationModule`'s
  own doc comment already flagged this exact situation as a "future
  handler" concern; Stage 7 is that handler.
- **A Postgres outage never stops the tick loop.** Durable logging is an
  observability nicety layered on top of the simulation, not a
  dependency of it — `EventLogHandler` catches and logs persistence
  failures rather than letting them propagate into the publish loop.
- **No project reference from Modules.Simulation to Modules.Incidents**,
  despite durably logging that module's events and reconstructing
  incident state from them. `EventLogHandler<TEvent>`'s generic
  constraint is just `IDomainEvent`, and `System.Text.Json` serializes
  reflectively at runtime; `ReplayTimelineBuilder` deserializes into
  small local record types matching just the JSON fields it needs,
  rather than the real `IncidentDetectedEvent`. Same boundary discipline
  as every prior stage, via a mechanism (open generics + reflection-based
  JSON) that made it free rather than requiring a workaround.
- **A real EF/Npgsql translation bug, caught by live verification**:
  `ReplayService.ListRunsAsync`'s first version grouped by run and
  projected `Min`/`Max`/a predicated `Count` in one `Select` — EF Core
  correctly refused to translate it ("could not be translated") rather
  than silently generating wrong SQL, which is the failure mode you'd
  actually want, but it only surfaced by actually calling the endpoint
  against a real Postgres, not from a unit test (there wasn't one for
  this specific query — the DB-touching glue is deliberately outside
  this project's unit-test layer, matching the established
  Stage 4/5 split). Fixed by materializing the minimal columns and
  grouping in memory, which is also simply fine at this project's scale.

**Why**: Required `ROADMAP.md` Stage 7 checklist items — durable history
is what makes replay possible at all, and it's also the natural next
step now that incidents have a live SignalR feed (Stage 6) but still no
memory of anything before the moment a client connected.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors,
  verified via a fully clean rebuild (`bin`/`obj` deleted first — this
  is also what caught a real `CA1861` warning in the generated migration
  that an incremental build had masked, same class of issue as Stage 4's
  `CA1062` migration finding; fixed the same way, a scoped
  `**/Migrations/*.cs` `.editorconfig` exception).
- `dotnet format --verify-no-changes` — clean (the freshly-`dotnet
  ef`-generated migration file needed a `dotnet format` pass first — it's
  written CRLF/UTF-8-BOM by default, and this repo's `.editorconfig`
  requires LF/UTF-8; the earlier `InitialCreate` migration apparently got
  the same treatment in Stage 1 without it being called out).
- `dotnet test` — **112/112 passing** (107 unit — 6 new: 5 for
  `ReplayTimelineBuilder`'s pure reconstruction logic covering an
  unchanging entity, a state change mid-run, a full incident lifecycle,
  and an unrecognized event type not breaking anything; 1 confirming
  `RunId`'s behavior — plus 1 architecture, 4 integration).
- **Live, end-to-end, against a real Postgres**: applied the new
  migration (`event_log` table created correctly, JSONB payload column
  confirmed), ran `Atlas.Api`/`Atlas.Web`, ran "Normal Day" and "Power
  Grid Failure" scenarios, and confirmed rows landing in
  `simulation.event_log` in real time from the running tick loop.
  `GET /api/replay/runs` correctly listed all three runs with accurate
  tick counts; `GET /api/replay/runs/{runId}/timeline` for the cascade
  run correctly reconstructed tick 1 (all three entities Healthy, no
  incidents) through tick 86 (all three Critical, all three incidents
  Detected) — matching `/api/incidents`' live output from the same run
  exactly. Drove the `/replay` Blazor page with Playwright: selected the
  run, scrubbed the slider to the last frame (screenshot confirms the
  reconstructed entity/incident tables), and exercised Play (advanced
  ~6 ticks in 3 seconds at 1x speed, matching the 500ms/frame design)
  and Pause.

## Stage 6 — Observability — 2026-08-21

**What changed**: `Atlas.ServiceDefaults` went from a labeled Stage 0
placeholder to a real Aspire ServiceDefaults project — `AddServiceDefaults`
(health checks + resilience handlers + OTel), `ConfigureOpenTelemetry`
(logging/metrics/tracing, OTLP export only when
`OTEL_EXPORTER_OTLP_ENDPOINT` is set — nothing exported outside Aspire),
and `MapDefaultEndpoints` (`/health`, `/alive`), all following Aspire's
standard template pattern rather than a bespoke one. `Atlas.AppHost` is
now a real `DistributedApplication` — Postgres (with a named data
volume), `Atlas.Api`, and `Atlas.Web`, wired with `WithReference`/
`WaitFor` so Api waits for Postgres and Web waits for Api, and Api's
endpoint is passed to Web as `AtlasApi__BaseUrl` instead of a hardcoded
`appsettings` value. Both `Atlas.Api` and `Atlas.Web` call
`AddServiceDefaults()`/`MapDefaultEndpoints()`.

Custom telemetry: `SimulationTelemetry` (`Atlas.Modules.Simulation`) adds
an `ActivitySource` wrapping each `SimulationWorld.Tick()` (tagged with
entity/event counts) and each individual event publish (tagged with
`CorrelationId`/`CausationId`/`EventType` — the causal chain ADR-002's
event model always carried, now actually visible instead of only living
in the envelope), plus a `Counter<long>` for events published and a
`Histogram<double>` for tick duration. `IncidentsTelemetry`
(`Atlas.Modules.Incidents`) adds counters for incidents detected (tagged
by severity) and resolved. `Atlas.ServiceDefaults` registers both meters
and the simulation `ActivitySource` by string-literal name (it has no
project reference to either module — see its `README.md`).

`IncidentDetector` now takes an `IDomainEventPublisher` and publishes
two new domain events, `IncidentDetectedEvent`/`IncidentResolvedEvent`
(with `CorrelationId`/`CausationId` propagated from the triggering
`EntityStateChangedEvent`, not fabricated) — previously incidents were
only ever discoverable by polling `/api/incidents`. `Atlas.Api` gained
`IncidentHub` (SignalR, `IncidentHubBroadcastHandler` subscribes to the
two new events and broadcasts `IncidentBroadcast` records) alongside the
existing `WorldHub`, completing ADR-004's two-hub split. `Atlas.Web`
gained `/incidents`, a live timeline page — first UI addition since
Stage 3, closing the "Incident timeline view" checklist item Stage 4/5
deliberately deferred.

Also fixed the dashboard gap Stage 5's changelog flagged and left
open: `WorldHub` gained a `GetSnapshot()` method (and `IncidentHub` a
`GetHistory()` one) that clients call once, right after connecting —
`Home.razor`/`Incidents.razor` both now populate from history instead
of sitting empty until the next live push.

**Key decisions**:
- **Aspire unblocked mid-stage, not before it** — Stage 0's placeholder
  README said "confirmed working ... before Stage 6 started," but the
  actual blocker turned out to be narrower than "no network": this
  machine's only .NET SDK was 32-bit (win-x86), and Aspire's AppHost SDK
  requires x64/ARM64. General NuGet restore had already started working
  by Stage 4. Fixed by installing an x64 SDK alongside the existing x86
  one (`winget install --id Microsoft.DotNet.SDK.10 --architecture x64
  --force`, confirmed with the user first since it changes the machine,
  not just the repo) and pointing this session's `PATH` at it. The x86
  SDK is untouched — nothing about earlier stages' workflow changes.
- **OTLP export is conditional, not hardcoded to Aspire's collector.**
  `AddOpenTelemetryExporters` only adds the OTLP exporter when
  `OTEL_EXPORTER_OTLP_ENDPOINT` is set (Aspire sets it automatically for
  orchestrated resources) — running `Atlas.Api`/`Atlas.Web` directly via
  `dotnet run`, outside the AppHost, still works exactly as before, just
  without traces/metrics going anywhere. No dependency on Aspire to boot
  the app at all, only to observe it.
- **Correlation/causation as span tags, not a new event.** The publish
  activity's tags surface `EventEnvelope`'s existing
  `CorrelationId`/`CausationId`/`EventType` — ADR-002's event model
  already carried the full causal chain, it just wasn't visible anywhere
  outside the database/logs until this stage gave it a trace view.
- **`IncidentBroadcast` uses strings for severity/status, not the
  `Modules.Incidents` enums.** Same reasoning as Stage 3's
  `EntitySnapshotDto`: `Atlas.SharedKernel` can't reference a module, so
  the wire contract is intentionally looser than the domain type.
- **Incidents are still in-memory** (Stage 5's decision, unchanged) —
  `IncidentHub.GetHistory()` reads whatever `IIncidentStore` currently
  holds, which resets on restart. Durable history is Stage 7's job
  (replay needs it anyway); doing it now would be building ahead of the
  stage that actually needs it.

**Why**: Required `ROADMAP.md` Stage 6 checklist items. Observability
matters *now* rather than being deferred further because Stage 5 already
proved (the cascade bug) that "tests pass" isn't sufficient evidence —
traces/metrics are the tool for catching the next class of bug that
unit tests structurally can't see (timing, ordering, what actually
happened in a live run).

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors,
  verified via a fully clean rebuild (`bin`/`obj` deleted first).
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — 105/105 passing (`IncidentDetectorTests` extended to
  assert the two new lifecycle events actually publish, with correct
  `IncidentId`/`Severity`).
- **Live Aspire run, not just a build check**: `aspire run` (after
  resolving the x64-SDK blocker and a one-time interactive
  `dotnet dev-certs https --trust`) brought up all 4 resources —
  `postgres-server`, `Postgres`, `atlas-api`, `atlas-web` — confirmed
  "Running" via a Playwright screenshot of the Aspire dashboard's
  resource graph.
- **Traces**: drove `Atlas.Api` with `curl` and a running scenario,
  then screenshotted the dashboard's Traces tab — 384 real spans
  captured, including `simulation.tick` (with duration), individual
  `publish <event-type>` spans, and ASP.NET Core's own request spans
  (`GET /`, `POST /api/scenarios/{id}/run`), all correctly nested and
  timestamped.
- **Metrics**: selected the `atlas-api` resource in the dashboard's
  Metrics tab — both custom meters (`Atlas.Simulation` →
  `atlas.simulation.events_published`, `atlas.simulation.tick_duration`;
  `Atlas.Incidents` → `atlas.incidents.detected`) appear grouped
  alongside the standard ASP.NET Core/Kestrel/Runtime meters, with the
  correct instrument description text pulled straight from the code.
  Clicked into `atlas.simulation.tick_duration` and confirmed a real
  P50/P90/P99 chart rendering live data (0–5ms, consistent with the
  trace durations).
- **Incident timeline, live**: ran the "Power Grid Failure" scenario
  against the Aspire-hosted `Atlas.Api`, let the cascade play out, and
  screenshotted `Atlas.Web`'s new `/incidents` page — all three real
  incidents (PowerPlant-01, PowerGrid-01, Hospital-01, each "critical
  for 3 ticks") appear, one second apart, matching the cascade timing
  Stage 5 verified. `/`'s entity table also correctly shows all three
  Critical via the new `GetSnapshot()` fix, confirmed in the same pass.
- Cleaned up after verification: stopped the AppHost process and its
  Docker-provisioned Postgres container, removed the scratch log/pid
  files used to run it in the background.

## Stage 5 — Failure Propagation — 2026-08-21

**What changed**: `Atlas.Modules.Simulation` gained `DependencyGraph`
(forward/reverse traversal, single-point-of-failure identification),
two new entities completing the vertical slice — `PowerGrid` and
`Hospital` — and `ICascadeReactive`, the capability they implement to
react to a direct dependency's state change. `SimulatedEntity` gained
`Criticality`. `Atlas.SharedKernel` gained `EntityStateChangedEvent`
(the generic cross-entity-type state-change signal) and
`WorldTickedEvent` (a reliable per-tick pulse). A new module,
`Atlas.Modules.Incidents`, implements the deterministic detection rule
from `docs/ARCHITECTURE.md` §17/§18 — an entity with criticality ≥ 0.5
that's stayed Warning/Critical/Offline for ≥ 3 ticks gets an incident,
with severity always computed (`IncidentSeverityCalculator`), never
assigned — and auto-resolves it on recovery. `Atlas.Modules.Scenarios`
gained `DependencyDefinition`, and the four fully-modeled built-in
scenarios now describe the full three-entity chain with real
dependency edges, not just a lone PowerPlant. `Atlas.Api` exposes
`/api/incidents` (read-only, no UI, same scope decision as Stage 4).

**A real bug, caught by live verification after all tests were
green** — worth documenting plainly rather than glossing over: the
first implementation of cascade propagation computed "what changed
this tick" once, before running any cascade reactions, and never fed a
reaction's *own* resulting event back in for a later tick to cascade
from. The practical effect: PowerPlant → PowerGrid worked (one hop),
but PowerGrid → Hospital (the second hop) never fired — propagation
silently stopped after exactly one hop, no matter how long the chain.
All 105 tests passed, because the only cascade test that existed
asserted the *negative* case (Hospital hadn't reacted prematurely) and
never the *positive* one (it eventually does) — a real gap in test
design, not just a coincidence. It surfaced when running the "Power
Grid Failure" scenario live end-to-end: `/api/incidents` only ever
showed PowerPlant and PowerGrid, never Hospital, across two independent
runs. Root cause and fix: `SimulationWorld` now tracks
`_pendingCascadeSources` — what changed *last* tick — and cascades from
that, recording this tick's own changes (including step-3 reactions)
for the *next* tick to cascade from. Every hop, including the first,
now takes exactly one tick, uniformly (previously the first hop was
special-cased to happen the same tick as its cause). Fixed with a new,
stronger test (`SimulationWorldCascadeTests`) that ticks all the way
through the chain and asserts Hospital *does* eventually react, not
just that it doesn't react early — the class of test that should have
existed from the start.

**Other key decisions**:
- **No UI this stage**, confirmed consistent with `ROADMAP.md` before
  starting (see the "will UI be implemented" exchange preceding this
  stage) — Stage 5's checklist is backend-only.
- **Incidents stays decoupled from Modules.Simulation entirely** — it
  only references `Atlas.SharedKernel`'s generic events
  (`EntityStateChangedEvent`, `WorldTickedEvent`), never a direct
  module reference. That's a *stronger* decoupling than the
  architecture doc's bounded-context table technically requires
  (compare Modules.Simulation's documented reference to
  Modules.Scenarios) — kept because nothing about detection actually
  needs entity-type knowledge, so there was no reason to reach for the
  looser rule.
- **Incidents are in-memory, not EF-persisted.** Stage 5's ask is
  detection, not durable history — persistence is a better-motivated
  addition once a stage actually needs it (e.g. Stage 6's incident
  timeline).
- **PowerGrid/Hospital cascade reactions emit only the generic
  `EntityStateChangedEvent`, not a fabricated business event.**
  DOMAIN_SPEC's `GridOverload` means excess *demand*, not "lost its
  supply" — inventing a mismatched event name to make the cascade look
  more complete would have been dishonest.

**Why**: Required `ROADMAP.md` Stage 5 checklist items — cascading
failure needs a real dependency graph and more than one entity type to
cascade *to*, which is why PowerGrid and Hospital land now rather than
earlier.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors,
  verified via a fully clean rebuild (`bin`/`obj` deleted first).
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — 105/105 passing (100 unit, 1 architecture, 4
  integration) — after the cascade bug above was found and fixed.
- **Live verification against a real Postgres is what actually caught
  the bug**: ran the "Power Grid Failure" scenario twice against a
  live `Atlas.Api`, confirmed all three incidents (PowerPlant,
  PowerGrid, Hospital) now fire, each exactly one second apart —
  matching the corrected one-hop-per-tick timing precisely.
- Live dashboard screenshot confirms the cascade is visible end-to-end
  through SignalR, including the generic `EntityStateChangedEvent`
  broadcast for entities without their own bespoke event.
- **New known gap, surfaced by this verification, not a Stage 5
  regression**: `WorldHub` has no "send current state to a newly-
  connected client" handshake — a dashboard opened after a scenario
  has already settled looks empty until something changes again. Noted
  in README rather than fixed now — worth doing once it's actually in
  the way, not pre-emptively.

## Stage 4 — Scenario System — 2026-08-21

**What changed**: `Atlas.Modules.Scenarios` gained the full scenario
model (`Scenario`, `EntityInitialCondition`, `ScheduledEvent`), the 10
built-in scenarios `ROADMAP.md` names, and a persistence facade
(`IScenarioRepository`, EF-backed for custom scenarios, JSONB, schema
`scenarios`). `Atlas.Modules.Simulation` gained `ScenarioRunner`
(materializes a `Scenario` into a running `SimulationWorld`) and
`ActiveSimulation` (the swappable "currently running world," replacing
Stage 2/3's fixed single-PowerPlant DI singleton). `SimulationWorld`
now applies due `ScheduledEvents` each tick and tracks `IsComplete`
against the scenario's `Duration`. `Atlas.Api` gained a backend-only
`/api/scenarios` REST surface (list, get, save custom, run) and
auto-starts "Normal Day" at boot — no dashboard UI, by explicit
decision (see below).

**Key decisions**:
- **No UI this stage.** Asked directly; the answer was no. `ROADMAP.md`
  confirms this is consistent with the plan — Stage 4's checklist is
  backend-only (unlike Stage 3's explicit "City view"/"Entity
  inspector" items), and future stages (6's incident timeline, 8's
  comparison view, 10's approval flow) are where UI gets added next,
  not before their own backend capability lands.
- **Module boundary, done properly, not worked around.** Modules.Simulation
  now has a real `ProjectReference` to Modules.Scenarios — the one
  dependency `docs/ARCHITECTURE.md` §4's bounded-context table already
  named explicitly ("Simulation | ... | Scenarios (initial
  conditions)"). `Atlas.ArchitectureTests`' boundary test was updated
  to allow exactly this one edge, not loosened generally.
- **Honest built-in catalog, not a faked one.** Of the 10 named
  scenarios, 4 (Normal Day, Power Grid Failure, Heatwave, Unknown
  Failure) get real, distinct, deterministic behavior from the one
  entity type that exists (PowerPlant). The other 6 are registered with
  real names/descriptions/objectives but empty initial conditions —
  they need entity types (Hospital, TrafficSignal, PaymentGateway, ...)
  that don't exist yet. Modeling "Hospital Surge" out of a power plant
  would have been exactly the unlabeled-fake `CLAUDE.md` forbids.
- **`ActiveSimulation` replaces the fixed `SimulationWorld` singleton.**
  Which scenario runs is now a runtime choice (via the API), not a
  DI-container-build-time constant — `SimulationTickService` reads
  `ActiveSimulation.CurrentWorld` each tick and no-ops if nothing's
  running yet, and stops ticking once a world's `IsComplete`.
- **Entity Ids inside `ScenarioRunner.CreateEntity` come from the
  scenario's seeded PRNG, not `Guid.NewGuid()`** — same determinism
  rule as Stage 2's event IDs (ADR-009): the same scenario run twice
  must produce the same entity Id, verified by a new test. (Ids
  assigned when a *user* saves a new custom scenario via the API are a
  different case — ordinary CRUD, not simulation output — and do use
  `Guid.NewGuid()` correctly.)

**Why**: Required `ROADMAP.md` Stage 4 checklist items — a real
scenario system, replacing Stage 2's hardcoded single-PowerPlant world,
before Stage 5 (Failure Propagation) needs multiple entity types and a
dependency graph to actually cascade across.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors
  (verified via a fully clean rebuild, `bin`/`obj` deleted first — an
  incremental build had been masking two real `CA1062` errors in the
  generated EF migration; fixed by scoping an analyzer exception to
  `**/Migrations/*.cs` in `.editorconfig`, the standard way to handle
  EF's generated code not null-checking its own parameters).
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — 70/70 passing (65 unit, 1 architecture, 4
  integration) — new coverage includes the built-in catalog's honesty
  (the 6 "not yet modeled" scenarios really do have empty initial
  conditions, not a hidden fake), `SimulationWorld`'s scheduled-event
  application (in-order, throws on an unknown target, `IsComplete`
  behavior), and `ScenarioRunner` (materialization, determinism,
  throws on an unsupported entity type).
- **Live verification against a real Postgres, first time this
  project has had one running**: Docker is now available in this
  sandbox (it wasn't in Stage 1/2). Ran `docker compose up -d`,
  applied both modules' migrations for real (`dotnet ef database
  update`), and confirmed: `GET /health` → `200` (previously only ever
  verified as `503`); `GET /api/scenarios` lists all 10 built-ins;
  `GET /api/scenarios/{unknown-id}` → `404` (this specific path
  can't be verified without a live database — it falls through to a
  real query — so it was deliberately left out of the automated
  DB-safe integration tests and checked here instead); `POST
  /api/scenarios` persists a custom scenario (confirmed via a
  follow-up list call); `POST /api/scenarios/{id}/run` starts it.
- **Live dashboard regression + a bonus proof**: ran `Atlas.Api` +
  `Atlas.Web` and drove the dashboard with the same Playwright setup
  from Stage 3. It picked up the custom scenario started moments
  earlier via the API — live, over SignalR, without a restart —
  which is a stronger check than a plain regression test: it proves
  runtime scenario-switching actually works end-to-end, not just that
  nothing broke.

**Next**: Stage 5 (Failure Propagation) — the dependency graph,
cascading failure model, and deterministic incident detection. First
stage where a second entity type (PowerGrid or Hospital) is worth
building, since cascading failure needs something to cascade *to*.

## Stage 3 — Real-Time Dashboard — 2026-08-21

**What changed**: Added `WorldHub` (SignalR, ADR-004) and
`WorldHubBroadcastHandler` to `Atlas.Api` — on every simulation event, it
pushes the specific event (`EventOccurred`, live event stream) and a
fresh full entity snapshot (`WorldSnapshot`, city view/inspector data)
to connected clients. `Atlas.Web`'s home page is now a live dashboard:
an entity table, click-to-select inspector panel, and a scrolling event
feed, all driven by a `HubConnection` to `Atlas.Api`. Added
`Atlas.SharedKernel.RealTime` (`WorldHubContract`, `EntitySnapshotDto`,
`SimulationEventBroadcast`) as the shared hub contract both sides
reference without depending on each other.

**Key decision — ADR-011 (interim tick-loop hosting)**: the tick loop
moved from `Atlas.Workers` into `Atlas.Modules.Simulation` itself
(`SimulationTickService`) so either host can run it, and Stage 3 runs
it inside `Atlas.Api` specifically — the same process as the SignalR
hub, since there's no broker yet to carry events between processes
(ADR-006 deliberately defers that to Stage 5-9). This is a real,
tracked deviation from `docs/ARCHITECTURE.md` §6's original process
split, not a silent one — see the ADR for exactly when it gets
superseded. `Atlas.Workers` still works standalone for headless
dev/testing; running it alongside `Atlas.Api` produces two independent
simulations, not a shared one (documented, not a real risk yet since
nothing is persisted).

**Why**: Required `ROADMAP.md` Stage 3 checklist items. "City view" is
a plain HTML table — `ROADMAP.md` explicitly allows a stylised
placeholder, and a real map is more sensibly built once more than one
entity type exists to place on it (Stage 5).

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors.
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — 44/44 passing (41 unit, 1 architecture, 2
  integration) — new tests cover `SimulationTickService.ExecuteTickAsync`
  (factored out of the `PeriodicTimer` loop specifically to be
  testable), the WorldHub message-building factory, and
  `EntitySnapshotDto.FromEntity`.
- **Live end-to-end verification, not just unit tests**: ran
  `Atlas.Api` for real and connected a throwaway SignalR client
  (same `Microsoft.AspNetCore.SignalR.Client` library `Atlas.Web`
  uses) directly to `/hubs/world` — confirmed real `EventOccurred` and
  `WorldSnapshot` messages arriving every ~1 second with correct
  entity data. Also ran `Atlas.Api` + `Atlas.Web` together and
  confirmed `Atlas.Web` serves its page with no hub-connection warnings
  logged.
- **Not verified**: actual browser rendering of the dashboard — this
  environment has no browser to drive. The `HubConnection` code path
  itself is verified (above); a Playwright E2E test is the natural way
  to close this gap and is a good candidate for `Atlas.EndToEndTests`
  in a later stage.

**Next**: Stage 4 (Scenario System) — scenario model, runner, built-in
scenarios, and a scenario builder. First real replacement for Stage 2's
hardcoded single-PowerPlant world.

## Stage 2 — Simulation Engine — 2026-08-20

**What changed**: `Atlas.SharedKernel` got its first real content: the
entity state machine (`EntityState`, `EntityStateTransitions`,
`SimulatedEntity`), the event model (`EventEnvelope`, `IDomainEvent`,
`IDomainEventHandler<T>`, `IDomainEventPublisher` +
`InProcessDomainEventPublisher`), and small value types (`GeoLocation`,
`CriticalityScore`). `Atlas.Modules.Simulation` got the engine itself:
`ISimulationClock`/`SimulationClock` (ADR-003, built on
`System.TimeProvider`), `IDeterministicRandom`/`DeterministicRandom`
(ADR-009, including deterministic event IDs), `SimulationWorld` (the
tick-loop aggregate root), the vertical slice's first entity
(`PowerPlant`) with its three energy events, and
`SimulationModule.AddSimulationEngine`. `Atlas.Workers`' placeholder
heartbeat is now the real tick loop: every ~1 real second, advance
`SimulationWorld` and publish whatever events it produced.

**Key decisions**:
- **One concrete entity, not the vertical slice's full three.**
  PowerPlant proves the entity/state/event/clock/seeding pattern in
  isolation; PowerGrid, Hospital, and the dependency graph connecting
  them are Stage 5's job (docs/ARCHITECTURE.md §17 already scopes
  cascading failure there) — building them now would mean guessing at
  dependency semantics Stage 5 would just have to revisit.
- **Event IDs come from the deterministic PRNG, not `Guid.NewGuid()`.**
  Easy to miss, and it would have quietly broken ADR-009's determinism
  contract — two runs of the same seed would produce different event
  streams despite identical behavior, since every event's ID would be
  wall-clock/thread-random. `SimulationEventEnvelopeFactory` centralizes
  the correct construction so no entity type re-derives it (in)correctly
  on its own.
- **Improvement only through `Recovering`, worsening can skip states.**
  `EntityStateTransitions`' rule: any state can jump straight to a more
  severe one (a sudden failure realistically skips Degraded/Warning),
  but getting better always passes through `Recovering` — `Critical ->
  Degraded` directly is invalid. This is what makes `Recovering`
  meaningful rather than decorative.
- **In-process-only for now.** All three PowerPlant events publish
  through `InProcessDomainEventPublisher`; nothing durable yet — that's
  ADR-006's territory (RabbitMQ, Stage 5-9), deliberately not pulled
  forward.
- Hand-rolled the domain-event publisher instead of adding a mediator
  package (ADR-002 names none) — writing the resolve-handlers-and-invoke
  mechanism once is more instructive than importing it, and it's small
  enough that this isn't a real cost.

**Why**: Required `ROADMAP.md` Stage 2 checklist items — the simulation
engine has to exist, deterministically, before anything can watch it
(Stage 3), branch it (Stage 4 scenarios), or propagate failures through
it (Stage 5).

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors.
- `dotnet format --verify-no-changes` — clean (added a naming-rule fix
  to `.editorconfig`: private `static readonly` fields are PascalCase,
  matching common .NET convention — only private *instance* fields take
  the `_camelCase` prefix).
- `dotnet test` — 37/37 passing (34 unit, 1 architecture, 2
  integration), including the ADR-009 determinism contract test: the
  same seed run through a scripted tick/fail/recover sequence twice
  produces a bit-for-bit identical event stream.
- `dotnet run --project src/Atlas.Workers` — live-ran it with
  `Logging__LogLevel__Default=Debug` and watched real
  `PowerGeneratedEvent` log lines appear every ~1 second, confirming
  the tick loop, event publisher, and handler resolution all work
  end-to-end, not just under test.

**Next**: Stage 3 (Real-Time Dashboard) — SignalR wiring, live event
stream, a stylised city view, an entity inspector. First real consumer
of the events this stage produces, beyond the logging handler.

## Stage 1 — Basic ASP.NET Core Application — 2026-08-20

**What changed**: `Atlas.Modules.Simulation` got its first real content:
`SimulationDbContext` (EF Core, schema `simulation`, no entities yet —
docs/ARCHITECTURE.md §7) and a `SimulationModule.AddSimulationModule`
composition entry point registering it plus a health check.
`Atlas.Api`'s `Program.cs` now wires that module in and exposes
`GET /` and `GET /health`. Added `docker-compose.yml` (Postgres only),
a local `dotnet-ef` tool (`.config/dotnet-tools.json`), and the
`InitialCreate` migration. `Atlas.Web` (from Stage 0) confirmed working
as the frontend skeleton — no changes needed beyond Stage 0's scaffold.

**Key decisions**:
- The first migration is intentionally near-empty (creates the
  `simulation` schema via the migrations-history table, no tables) —
  there's no domain model to persist until Stage 2. Confirmed via
  `dotnet ef migrations script` that it produces valid, idempotent SQL
  without needing a live database connection.
- `Atlas.IntegrationTests` got its first real tests: boots the actual
  `Atlas.Api` host in-process via `WebApplicationFactory<Program>` and
  asserts `/` returns 200 *and* `/health` correctly returns 503 when
  Postgres is unreachable — proving the health check fails closed
  instead of crashing, without requiring a live database in CI or most
  local dev runs.
- Postgres connection string is a committed throwaway local-dev
  credential in `appsettings.Development.json`, not user-secrets — it
  only ever points at the local Docker container, so there's nothing
  to protect (docs/ARCHITECTURE.md §11 reserves user-secrets for
  things that do need protecting).

**Why**: Required `ROADMAP.md` Stage 1 checklist items — generic
application infrastructure before any stage adds real domain logic.

**Verification**:
- `dotnet build -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors.
- `dotnet format --verify-no-changes` — clean.
- `dotnet test` — 3/3 passing (1 architecture, 2 integration).
- `dotnet run --project src/Atlas.Api` — `GET /` → 200; `GET /health` →
  503 without a live Postgres (correct, not a bug — see README).
- `dotnet run --project src/Atlas.Web` — serves the ATLAS placeholder
  page.
- `dotnet ef migrations script --idempotent` — produces valid SQL
  (schema creation + migrations-history bookkeeping) without a live DB.
- **Not yet verified**: `dotnet ef database update` against a real
  Postgres, and `GET /health` returning 200 with one running — this
  sandbox has no Docker. Both are one `docker compose up -d` away; see
  README's "Local database" section.

**Next**: Stage 2 (Simulation Engine) — simulation clock, core
entities + state model, event model, deterministic seeding. First
stage where `Atlas.SharedKernel` and `Atlas.Modules.Simulation` get
real domain content.

## Stage 0 — Repository Setup — 2026-08-20

**What changed**: Scaffolded the full solution per `docs/ARCHITECTURE.md`
§6 — `Atlas.slnx` with all 19 projects (14 `/src`, 5 `/tests`), wired
with the project references the module-boundary rules imply
(ADR-001). Added `Directory.Build.props` (centralized target
framework, nullable, analyzers, CI-only warnings-as-errors) and
`Directory.Packages.props` (Central Package Management, with a
documented map of packages later stages will add). Added
`.editorconfig`, `.gitignore`, root `README.md`, and
`.github/workflows/ci.yml` (restore → build → format verify → test).

**Key decisions / deviations**:
- **`.slnx` instead of `.sln`** — the .NET 10 SDK's `dotnet new sln`
  default is the new XML solution format; used as-is rather than
  forcing the legacy format.
- **`Atlas.AppHost` and `Atlas.ServiceDefaults` are labeled
  placeholders**, not real Aspire projects yet. This sandbox had no
  outbound network access when this stage was built, and the Aspire
  hosting packages require a NuGet restore. Each project's `README.md`
  says what replaces it and by when (Stage 6 at the latest). NuGet
  restore itself turned out to work (see below), so `dotnet new
  install Aspire.ProjectTemplates` may in fact succeed sooner —
  worth a quick check before Stage 6 rather than assuming it's still
  blocked.
- **`Atlas.ArchitectureTests`' first real test** (module-boundary
  enforcement, ADR-001) is written against raw PE/metadata reading
  (`PEReader`/`MetadataReader`) instead of `NetArchTest.Rules` or
  `Assembly.LoadFrom` — partly because `NetArchTest` wasn't
  restorable offline, but kept even after `dotnet test` proved NuGet
  restore does work here, because `Assembly.LoadFrom` on the module
  DLLs was actively blocked by this machine's Application Control
  policy (0x800711C7), while reading assembly-reference metadata
  without loading the assembly was not. Revisit if/when NetArchTest is
  added — this may still be worth keeping as the lower-overhead
  mechanism.
- Every module project's template-generated sample (`Class1.cs`,
  `WeatherForecast`, the Blazor "Hello, world!" page, the `Worker`
  heartbeat log) was either removed or explicitly re-labeled as a
  Stage 0 placeholder with a comment pointing at the stage that
  replaces it — per `CLAUDE.md` rule 4, no unlabeled stub content.

**Why**: `ROADMAP.md` Stage 0 checklist item — a working, boundary-
enforced solution skeleton before any real module logic lands (Stage 1+).

**Verification**:
- `dotnet build Atlas.slnx -p:TreatWarningsAsErrors=true` — 0 warnings, 0 errors.
- `dotnet format Atlas.slnx --verify-no-changes` — clean.
- `dotnet test Atlas.slnx` — 1/1 passing (`Atlas.ArchitectureTests`); the
  other four test projects are intentionally empty until their first
  real code lands and correctly report "no tests" rather than a
  fake passing placeholder.
- `dotnet run --project src/Atlas.Api` — starts, responds `200 OK` on
  `/`.

**Next**: Stage 1 (Basic ASP.NET Core Application) — API skeleton,
EF Core + PostgreSQL wired up, migrations, real health checks, basic
frontend skeleton.

## Stage -1 — Architecture Document — 2026-08-20

**What changed**: Produced `docs/ARCHITECTURE.md` (all 20 required
sections) and the first 10 ADRs in `docs/adr/` (0001–0010), per
`ROADMAP.md` Stage -1. No implementation code was written.

**Key decisions**:
- Modular monolith confirmed (ADR-001); one deployable, hard in-process
  module boundaries enforced by NetArchTest.
- PostgreSQL confirmed over SQL Server (ADR-005) — JSONB for
  event/scenario payloads, cross-platform, free.
- In-process mediator is the default event channel (ADR-002); RabbitMQ
  via MassTransit is introduced later (Stage 5–9), not from day one
  (ADR-006).
- Deterministic, single-threaded simulation core (ADR-009) with an
  explicit `ISimulationClock` (ADR-003), enabling replay (Stage 7) and
  what-if branching via world-state cloning (ADR-010).
- SignalR with concern-split hubs (`WorldHub`, `IncidentHub`) for all
  live updates (ADR-004).
- AI module is structurally limited to proposing interventions; only a
  human `IncidentCommander`+ can approve/apply (ADR-007).
- .NET Aspire added for local orchestration + OTel dashboard (ADR-008),
  beyond `CLAUDE.md`'s original defaults — justified as serving the
  existing multi-resource local-dev + observability requirement.
- Repository structure revises `CLAUDE.md`'s suggestion: `Atlas.Domain`
  becomes a small `Atlas.SharedKernel`; each module owns its own
  internal Domain/Application/Infrastructure layering so boundaries are
  enforceable.

**Why**: Required first step per `ROADMAP.md` — no implementation code
until this document exists and is explicitly approved.

**Verification**: Document review only (no code to run yet). Reviewer
should confirm every `CLAUDE.md` default was either confirmed or
explicitly revised with a reason, and that all 10 required ADR topics
are present.

**Next**: Awaiting explicit approval before starting Stage 0
(repository setup).
