# ADR-004: SignalR for Real-Time Updates

## Status
Accepted

## Context
The dashboard needs live entity state and incident updates as the
simulation runs — potentially many updates per second at higher
acceleration factors. The options were client polling, Server-Sent
Events, raw WebSockets, or SignalR. `CLAUDE.md` already specifies
SignalR and "no polling where SignalR is viable"; this ADR records why
that holds up under scrutiny rather than just restating the default.

## Decision
Use **SignalR** for all live dashboard updates, with **hubs split by
concern** rather than one hub for everything: `WorldHub` for entity
state changes, `IncidentHub` for incident lifecycle events. Both are
thin — they push view-model projections built from domain events, they
never expose simulation internals directly.

Since the frontend is Blazor Server (also a SignalR circuit), the
dashboard's own render updates and ATLAS's data-push hubs are separate
SignalR connections/hubs, not conflated into the Blazor circuit itself
— keeping "render this component" and "push this domain update"
independently reasoned about.

## Consequences
**Positive**: push-based, low-latency, native .NET, well-integrated
with Blazor Server, and battle-tested for the "many small updates to
many connected clients" shape ATLAS has. Splitting hubs by concern
means a client only subscribed to incidents isn't paying for
entity-tick chatter, and it keeps each hub's contract small and
testable.

**Negative**: SignalR connections are stateful server resources —
matters for Stage 14 scale (connection count is one of the tracked
metrics from `DOMAIN_SPEC.md`) and for Stage 15 deployment (needs
sticky sessions or a backplane, e.g. Redis, if ever scaled beyond one
instance; noted here so it isn't a surprise later, not solved now).
