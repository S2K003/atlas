# ADR-002: Event-Driven Simulation

## Status
Accepted

## Context
The simulation needs to: propagate state changes across a dependency
graph, feed incident detection, feed the AI module's context, drive
live dashboard updates, and (Stage 7) support replay. Any of these
could be built as direct method calls between components, but that
couples every consumer to the simulation's internals and gives no
single, reconstructable record of "what happened and why."

## Decision
Every meaningful state change in the simulation is expressed as a
**domain event** carrying the standard envelope (`EventId`,
`CorrelationId`, `CausationId`, `Timestamp`, `EventType`, `Version`,
`Source`, `Payload` — see `ARCHITECTURE.md` §8), published through the
in-process mediator by default. Consumers (incident detection,
dashboards via SignalR, AI context, analytics, knowledge capture) react
to events; they never poll simulation state or reach into
`Modules.Simulation` internals directly.

Events are the *only* channel other modules use to learn what the
simulation did. State-changing methods on simulation entities are
internal to `Modules.Simulation`.

## Consequences
**Positive**: one mechanism serves propagation, detection, live
updates, AI context, and (later) replay/audit — instead of four
separate integration paths. `CorrelationId`/`CausationId` make causal
chains reconstructable without a separate tracing system. New
consumers (a future module) can be added by subscribing, with zero
changes to the simulation core.

**Negative**: more ceremony than direct calls for simple cases;
requires discipline to keep event payloads meaningful and versioned
(§8) rather than becoming a dumping ground. Debugging "why did X
happen" means following an event chain rather than a call stack, which
is a real cost until you're used to it — mitigated by OTel span
correlation (`ARCHITECTURE.md` §12) so the chain is visible in one
place.

Whether a given event is published in-process only or also durably
via RabbitMQ is a separate decision — see ADR-006.
