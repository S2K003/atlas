# ADR-006: Messaging Choice

## Status
Accepted

## Context
`CLAUDE.md` leaves this open: "Azure Service Bus or RabbitMQ — pick one
in an ADR. Retries, dead-lettering, correlation IDs, idempotency,
observability are required, not optional extras." Two separate
questions are bundled in that sentence and worth pulling apart:
(a) which broker, and (b) *when* a broker is needed at all, given
ADR-002 already established the in-process mediator as the default
event channel.

## Decision

**When**: the in-process mediator (ADR-002) is the default for all
module-to-module events. A broker is introduced starting around
Stage 5–9, specifically for events that need to survive a process
restart, fan out to genuinely independent consumers, or are the actual
subject of the Stage 9 Resilience Lab (retry, backoff, circuit breaker,
DLQ, backpressure, duplicate/out-of-order handling demonstrated against
a *real* broker, not simulated). Introducing it earlier would mean
paying broker-operational cost before there's a real consumer of its
guarantees.

**Which**: **RabbitMQ**, accessed through **MassTransit**, over Azure
Service Bus. Reasons:

1. **Local-first**: RabbitMQ runs in Docker (and under Aspire
   orchestration, ADR-008) with no cloud account required — matches a
   learning project that should be fully runnable offline/locally
   through Stage 14.
2. **MassTransit** provides production-grade retry/backoff/circuit
   breaker middleware, an outbox integration, saga support, and a test
   harness, on top of either RabbitMQ or Azure Service Bus — meaning
   the transport choice doesn't lock in the programming model. Hand-
   rolling all of that from `RabbitMQ.Client` would cost far more time
   than it teaches, given the resilience *patterns* themselves (the
   actual learning goal per `DOMAIN_SPEC.md`) are what Stage 9 is
   about, not AMQP wire-protocol mechanics.
3. Azure Service Bus remains a fine choice operationally, but ties
   local development to a live Azure resource (or the Service Bus
   emulator, which is a narrower, less-transferable tool) — an
   unnecessary dependency this project doesn't need yet, and possibly
   ever if it never deploys to Azure specifically.

## Consequences
**Positive**: full resilience-pattern demonstrations against a real
broker without cloud dependency; MassTransit's outbox integration pairs
directly with the per-module outbox table (`ARCHITECTURE.md` §7);
retry/backoff/circuit-breaker policies are configured, not
hand-implemented, letting Stage 9 focus on *when and why* to apply each
pattern rather than reimplementing them.

**Negative**: MassTransit is an abstraction layer — it hides some AMQP
mechanics that "true first-principles" learning might want. Mitigated
by keeping a small, explicitly-labeled raw-AMQP demo (`RabbitMQ.Client`
directly) as part of the Stage 9 Resilience Lab specifically to see the
underlying protocol once, without making it the primary integration
path for the whole system. If ATLAS ever needs Azure Service Bus
specifically (e.g. a Stage 15 target requires it), MassTransit's
transport-agnostic model makes that a configuration change, not a
rewrite — swapping transport, however, would be a new ADR when/if it
happens, not assumed now.
