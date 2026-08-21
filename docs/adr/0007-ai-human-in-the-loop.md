# ADR-007: AI Human-in-the-Loop

## Status
Accepted

## Context
The AI Incident Commander (Stage 10) explains incidents, proposes
interventions, and evaluates their predicted effect. Left unchecked,
an LLM-driven agent that can also *execute* interventions against a
simulated city is exactly the kind of system where a plausible-sounding
but wrong recommendation causes real (simulated) damage — and more
importantly, is bad practice to build even in a sandbox, since the
whole point is learning patterns that transfer to systems where the
blast radius is real.

## Decision
The AI module's write capability is limited, at the type level, to
creating an `Intervention` in `Proposed` state. There is no code path —
not a tool, not a fallback, not an admin override inside the AI module
— that lets it call anything which mutates simulation state or advances
an intervention past `Proposed`. Moving an intervention to
`Approved` (and then `Applied`) requires an authenticated call from a
user with the `IncidentCommander` role or above, through the same
application-service boundary every other caller uses (`ARCHITECTURE.md`
§10, §11) — the AI module is just another caller of that boundary, with
a narrower set of permissions than a human operator, not a special path
around it.

This is enforced architecturally (the AI module's DI registrations
simply don't expose the mutating interfaces), and checked by an
architecture test asserting `Modules.AI` has no reference to any
interface capable of transitioning an `Intervention` past `Proposed`.

## Consequences
**Positive**: "AI can't act without human approval" is a structural
guarantee, not a prompt instruction or a UI checkbox that a bug could
bypass. The pattern (propose → typed record → human gate → execute
through the normal application layer) is exactly what production
AI-agent systems need and is worth learning as a first-class
architectural pattern, not an afterthought bolted onto Stage 10.

**Negative**: slower iteration if the intent were "let the AI just try
things" — that's the point, not a downside for this project's goals.
Every new capability given to the AI module has to be deliberately
exposed as a typed, read-only-or-propose-only tool; nothing is
"accidentally" reachable.
