# Atlas.Modules.Incidents

Owns: incident lifecycle, severity computation (always computed from
real factors, never hand-set — `docs/DOMAIN_SPEC.md` "Incident Model"),
and detection. Reacts to entity/health events published by
`Modules.Simulation` — but only through `Atlas.SharedKernel`'s generic
`EntityStateChangedEvent`/`WorldTickedEvent`, never a direct reference to
`Modules.Simulation`. That's a stronger decoupling than the "via
events/interfaces only" rule technically requires (compare
`Modules.Simulation`'s documented reference to `Modules.Scenarios`) —
worth keeping since nothing about detection actually needs entity-type
knowledge.

Populated in **Stage 5** (Failure Propagation):

- `IncidentSeverity`, `IncidentStatus` — `docs/DOMAIN_SPEC.md`'s full
  enums. Only `Detected` and `Resolved` are ever produced yet; the
  Investigating/Mitigating/Monitoring/Closed workflow states need
  capabilities (interventions, AI analysis) later stages build.
- `Incident` — mutable (unlike `Scenario`, this has real lifecycle, not
  just a data snapshot).
- `IncidentSeverityCalculator` — pure function, criticality +
  affected-entity count for now (duration/economic/health-impact
  factors aren't modeled yet).
- `IncidentDetector` — the deterministic rule from
  `docs/ARCHITECTURE.md` §17/§18: an entity with criticality ≥ 0.5 that's
  stayed at Warning/Critical/Offline for ≥ 3 ticks gets an incident,
  auto-resolved when it recovers.
- `IIncidentStore` / `InMemoryIncidentStore` — **in-memory, not
  EF-persisted**, deliberately: Stage 5's ask is detection, not durable
  history. Durable storage is a better-motivated addition once a stage
  actually needs it (e.g. Stage 6's incident timeline).

Exposed read-only via `Atlas.Api`'s `/api/incidents` (no UI yet, same
scope decision as Stage 4's scenario system).

**Stage 9 (Resilience Lab, ADR-006)** added `CommandCenterNotification`
and `CommandCenterNotificationPublisher` — the first event this module
routes through a real broker (MassTransit/RabbitMQ) instead of the
in-process mediator, for High/Critical incidents specifically, since
durable delivery to a downstream notification system is a genuine
requirement an in-process event can't satisfy. The `ResilienceLab/`
subfolder (fault injection, the idempotency store, the Polly resilience
pipeline, the simulated Command Center client) also lives here rather
than in `Atlas.Api` — deliberately: none of it needs `MassTransit.RabbitMQ`
specifically (only plain `MassTransit` at most), and keeping it out of
`Atlas.Api`'s assembly is what let it stay unit-testable on this dev
machine (see `docs/CHANGELOG.md`'s Stage 9 entry for the full story —
a real Application Control policy blocks a *different* project's DLL
once it references the RabbitMQ transport). Only the actual `IConsumer<CommandCenterNotification>` and the
bus/transport configuration live in `Atlas.Api`, alongside where every
other transport concern is already wired.
