# ADR-011: Interim Tick-Loop Hosting (Same Process as SignalR)

## Status
Accepted

## Context
`docs/ARCHITECTURE.md` §6 assigns the tick loop to `Atlas.Workers` and
SignalR hubs to `Atlas.Api` — two separate processes. Stage 3 needs the
dashboard to receive live pushes as the simulation ticks, which means
whatever pushes to `WorldHub` needs to learn about each tick's events as
they happen. Across two independent processes, that requires some
transport between them.

ADR-006 already, deliberately, has no broker yet — RabbitMQ is
introduced at Stage 5-9, specifically once there's a real consumer of
its durability/fan-out guarantees. Standing up a broker now, just to
carry events fifty milliseconds from one local process to another,
would be exactly the kind of premature complexity `CLAUDE.md` rule 3
warns against — and it would mean building (and then likely rebuilding)
broker plumbing before Stage 5-9's actual design for it exists.

## Decision
For now, whichever process runs `SimulationTickService` (the tick loop,
moved from `Atlas.Workers` into `Atlas.Modules.Simulation` itself so
either host can run it) is also the process that hosts `WorldHub` and
pushes to it directly via `IHubContext<WorldHub>`, in-process. Stage 3
runs it in `Atlas.Api` specifically, since that's the process serving
the dashboard's hub connection.

`Atlas.Workers` keeps its own ability to run the tick loop standalone
(`AddSimulationEngine` still works there) — useful for headless
dev/testing without a dashboard — but running it there *and* in
`Atlas.Api` at the same time produces two independent, unsynchronized
simulations (each deterministic on its own, but not the same run), not
a shared one. There's no real state to corrupt yet (nothing is
persisted), so this is a documented operational footgun, not a data-
integrity risk — worth fixing before it would matter (Stage 7+, once
event history is durable and "two processes both calling themselves
the simulation" would actually corrupt something).

## Consequences
**Positive**: Stage 3 ships without inventing a fake interim transport
or pulling a real broker forward. `SimulationTickService` living in the
module (not either host project) means the actual tick-loop code isn't
duplicated between `Atlas.Api` and `Atlas.Workers` — both just call
`AddSimulationEngine`.

**Negative**: `Atlas.Api` now does two jobs (web/SignalR host *and*
simulation host) that `docs/ARCHITECTURE.md` §6 assigned to separate
processes — a real, tracked deviation from the approved structure, not
a silent one. **This ADR is superseded, not silently reversed, once
either**: (a) Stage 5-9 gives ATLAS a message broker, at which point
`WorldHub`'s broadcast handler can consume events from the broker
instead of the in-process publisher, making it host-agnostic where the
tick loop actually runs; or (b) a real scaling reason (Stage 14)
requires `Atlas.Workers` to run independently again.
