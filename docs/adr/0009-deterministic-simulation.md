# ADR-009: Deterministic Simulation

## Status
Accepted

## Context
Several requirements only hold if the simulation is deterministic
given a seed: two runs of the same scenario must be comparable
(what-if branching, Stage 8), replay (Stage 7) must reproduce exactly
what happened, and tests need to assert specific outcomes rather than
"something plausible happened." Sources of nondeterminism in a naive
implementation: multi-threaded/parallel entity updates (ordering
varies run to run), ambient randomness (`Random.Shared`,
`Guid.NewGuid()` used for anything semantically meaningful), and
wall-clock reads (already addressed by ADR-003).

## Decision
1. **Single-threaded tick loop.** Each tick processes entities and
   propagation in a defined, stable order (not thread-scheduler
   dependent). This is the simplest mechanism that guarantees
   determinism and is adopted for that reason — parallelizing the tick
   loop is a Stage 14 question, only pursued if benchmarks show it's
   needed, and only with a scheme that preserves deterministic
   ordering (e.g. deterministic partitioning + merge) if it is.
2. **Explicit, seeded randomness.** `IDeterministicRandom`, seeded once
   per scenario run and owned by the simulation world, is the only
   source of randomness inside `Modules.Simulation`. No ambient
   `Random.Shared`.
3. **Determinism is a tested contract**, not an assumption: a test runs
   the same scenario seed twice and asserts the ordered event stream
   hashes identically.

## Consequences
**Positive**: replay and what-if branching become "reuse the same tick
loop with different inputs" instead of separate mechanisms; test
assertions can be exact; bugs in propagation logic are reproducible on
demand instead of being heisenbugs.

**Negative**: throughput is bounded by a single core until Stage 14
proves that's insufficient at the target entity/event-rate scale from
`ROADMAP.md`'s performance targets — an explicit, accepted tradeoff:
correctness and learnability first, parallelism only once it's
measured to be necessary and can be done without breaking this ADR's
guarantee.
