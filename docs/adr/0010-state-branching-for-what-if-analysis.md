# ADR-010: State Branching for What-If Analysis

## Status
Accepted

## Context
Stage 8 needs to answer "what happens if we do X instead of Y" by
running multiple hypothetical interventions forward from the same
point and comparing outcomes — e.g. "Do Nothing" vs. "Activate Backup
Generation" from the same incident state (the final-demo scenario in
`ROADMAP.md`). Two general approaches exist: replay history from the
beginning with a modified event at the branch point, or snapshot the
current world state and continue forward independently per branch.

## Decision
**Snapshot-and-clone the world aggregate** (§9 of `ARCHITECTURE.md`:
entity state + dependency graph + clock position + PRNG state) at the
branch point, producing N independent copies, one per candidate
intervention. Each branch then runs forward using the same
deterministic tick loop (ADR-009) with its own intervention applied,
using a PRNG state forked from the parent (not shared) so branches
don't observably influence each other's "randomness."

Replay-from-scratch remains the mechanism for Stage 7 (reconstructing
*actual* history from event storage) — it answers a different question
("what did happen") than branching does ("what would happen"). Stage 8
builds on Stage 7's event storage for the historical side of a
comparison, but the forward-looking branches themselves are clones, not
replays.

## Consequences
**Positive**: branch creation is O(one world snapshot), not O(replay
entire history) — cheap enough to spin up several candidate
interventions per incident, which is the actual product requirement.
Determinism (ADR-009) makes clones exact and comparisons trustworthy
— branch A and branch B provably started from the identical state.

**Negative**: the world aggregate must be efficiently cloneable
(structural sharing / copy-on-write is worth considering once real
entity counts are known — a Stage 8/14 implementation concern, not
decided here) or snapshotting becomes the bottleneck at scale; this is
exactly the kind of thing `docs/PERFORMANCE.md` should get a
BenchmarkDotNet number for before assuming naive deep-copy is fine at
the Stage 14 performance targets.
