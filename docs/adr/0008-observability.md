# ADR-008: Observability

## Status
Accepted

## Context
`CLAUDE.md` requires OpenTelemetry throughout (API, DB, messaging,
simulation engine, AI calls, SignalR) with metrics, logs, and traces.
Separately, local development needs to *run* Postgres, Redis, and
(from Stage 5–9) RabbitMQ alongside the API and Blazor app, and needs
somewhere to actually look at the telemetry being produced. A
hand-maintained `docker-compose.yml` plus a separately wired
Prometheus/Grafana/Jaeger stack is the traditional answer, but it's a
second thing to maintain in parallel with the app itself.

## Decision
**Instrumentation**: OpenTelemetry SDK across the API, EF Core, the
message broker (MassTransit has built-in OTel instrumentation),
`Atlas.Workers`' tick loop (custom `ActivitySource`/`Meter`), the AI
module's calls, and SignalR — all correlated via
`CorrelationId`/`CausationId` carried into span attributes
(`ARCHITECTURE.md` §8, §12).

**Local orchestration and viewing**: **.NET Aspire**. The
`Atlas.AppHost` project declares Postgres, Redis, RabbitMQ, the API,
and the Blazor app as resources; `Atlas.ServiceDefaults` centralizes
the shared OTel/health-check/resilience wiring every project takes a
reference to. Running the AppHost gives one command to bring up the
whole local stack plus the Aspire dashboard for live traces, metrics,
structured logs, and console output — replacing the
docker-compose-plus-separate-observability-stack pattern.

**Deployed environments** (Stage 15): OTLP export target is chosen at
that stage, deliberately left open now — a real choice made when
there's a real deployment target to make it against, not guessed at in
Stage -1.

## Consequences
**Positive**: one local dev command instead of two systems to keep in
sync; Aspire is itself a current, actively-relevant .NET technology
worth learning, and it doesn't lock in a production backend — it's a
local-dev/orchestration layer that composes with whatever OTLP target
Stage 15 picks.

**Negative**: Aspire is an additional concept on top of "plain
ASP.NET Core" — justified here because it directly serves an existing
requirement (multi-resource local orchestration + OTel) rather than
being introduced for its own sake, consistent with `CLAUDE.md` rule 3
("add complexity only when a real, demonstrated problem requires it").
If Aspire ever gets in the way more than it helps, this ADR is what
gets superseded — not silently worked around.
