# ADR-003: Simulation Clock

## Status
Accepted

## Context
The simulation must run at real speed for normal use, at an
accelerated rate for testing/demos ("watch a day happen in a minute"),
be pausable, and (Stage 7) be replayable against historical events with
independent time control (play/pause/step/variable speed). If
simulation logic reads `DateTime.UtcNow` or `DateTime.Now` directly,
none of that is possible, and determinism (ADR-009) breaks outright —
two runs started a millisecond apart would diverge.

## Decision
Introduce an `ISimulationClock` abstraction with four modes: `Real`,
`Accelerated(factor)`, `Paused`, `Replayed`. The tick loop
(`Atlas.Workers`) advances the world by asking the clock "how far did
we move this tick", never by reading wall-clock time directly anywhere
inside `Modules.Simulation`. Tests inject a controllable clock and step
it deterministically without `Task.Delay`.

## Consequences
**Positive**: acceleration, pause, and replay are all the same
mechanism (swap the clock implementation), not three special-cased
code paths. Tests are fast and deterministic — no sleeping, no
timing-dependent flakiness. Replay (Stage 7) reuses the exact same tick
loop, just fed timestamps from history instead of a real timer.

**Negative**: every place that would naturally reach for
`DateTime.Now` inside the simulation core has to go through the
abstraction instead — a small but real discipline cost, worth stating
explicitly so it doesn't get "fixed" by a well-meaning shortcut later.
`CreatedAt`/`UpdatedAt`/`Timestamp` fields on entities and events are
always stamped from `ISimulationClock`, never from the system clock,
inside simulation code.
