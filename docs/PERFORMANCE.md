# Performance

CLAUDE.md's rule for this document: benchmark before promising a fix, and
an honest "no real bottleneck at this scale" is an acceptable result —
not everything in this file is a problem waiting to be solved.

## Methodology

`tests/Atlas.PerformanceTests` uses BenchmarkDotNet 0.15.8. Run it with:

```
cd tests/Atlas.PerformanceTests
dotnet run -c Release
```

(BenchmarkDotNet refuses to run against a Debug build at all — the
JIT/inlining behavior would make the numbers meaningless.) `Program.cs`
runs every `[Benchmark]` in the assembly under a `ShortRun` job (2 warmup
iterations, 5 measured iterations) rather than BenchmarkDotNet's much
longer default — the right tradeoff for "does this look reasonable" on a
dev machine, not for publishing numbers in a paper. Numbers below are
from one such run (13th Gen Intel Core i5-13450HX, .NET 10.0.11,
Windows 11); re-run locally rather than trusting these as a permanent
baseline — see `BenchmarkDotNet.Artifacts/results/*.md` for the raw
per-run reports (git-ignored, regenerated every run).

## `SimulationWorld.Tick()` — the live tick loop's own hot path

Benchmarked against a city built to exactly mirror
`BuiltInScenarios.CityEntities`/`CityDependencies` (docs/ARCHITECTURE.md
§17) — NOVA's real six entities and six dependency edges, not a
synthetic larger city (Stage 13 is asking "is *this* city's tick fast
enough", not modeling load the product doesn't have).

| Scenario | Mean | Allocated |
|---|---|---|
| Steady state — healthy city, nothing changing | 340 ns | 412 B |
| Active cascade — plant fails, propagates through all 6 entities over the following ticks (measured as an average per tick across the whole burst) | 3.6 µs | 1.5 KB |

**Finding: no bottleneck.** `SimulationTickService` ticks the live world
once per real second (docs/ARCHITECTURE.md §9). At worst a few
microseconds of CPU per tick is not measurable against a one-second
period, and per-tick allocation (well under 2 KB even mid-cascade) is
nowhere near GC-pressure territory. No change made here — CLAUDE.md's
"don't silently over-engineer" rule applies exactly as much to
performance work as to architecture.

## `DependencyGraph` — SPOF detection's algorithmic growth

Benchmarked separately from the tick loop, against a synthetic straight
dependency chain (A→B→C→…) at three sizes, not NOVA's real 6-node graph:
the real graph is already covered at realistic scale by the Tick
benchmark above, so this one instead answers the question NOVA's own
size is too small to expose — how do `GetAllDownstream` and
`FindSinglePointsOfFailure` scale as a dependency graph grows? A chain is
deliberately the *worst case* for
`DependencyGraph.IsSinglePointOfFailureFor`: every single node genuinely
is a SPOF for every node downstream of it (no alternative path ever
exists), so `FindSinglePointsOfFailure` does the maximum possible number
of BFS traversals for a graph of that size — not the minimum.

| Method | 12 nodes | 60 nodes | 150 nodes |
|---|---|---|---|
| `GetAllDownstream()` | 1.7 µs | 18.7 µs | 81.2 µs |
| `FindSinglePointsOfFailure()` | 41.5 µs | 1.83 ms | 20.25 ms |

**Finding: confirmed superlinear growth, not currently a problem.**
`GetAllDownstream`'s single BFS scales close to O(n²) on a chain (each
step's neighbor lookup is an unindexed `_edges.Where(...)` scan, so a
walk of n steps costs O(n) per step). `FindSinglePointsOfFailure` scales
close to O(n³): it runs a downstream scan *and* a fresh
`IsSinglePointOfFailureFor` BFS (itself O(n)) for every downstream target
of every one of the n candidate nodes. At NOVA's real size — 6 entities,
well below even the smallest 12-node data point above — this is on the
order of microseconds, called only from Interventions/what-if analysis
(never the per-second tick loop), and not something any real usage of
ATLAS today could ever feel.

No rewrite was made. Reaching for an indexed adjacency list (a real fix,
if this ever mattered) on a graph 25x smaller than the first benchmarked
size would be optimizing a problem that doesn't exist yet — exactly what
CLAUDE.md's "add complexity only when a real, demonstrated problem
requires it" warns against. This is written down so a future stage that
does grow NOVA's entity roster into the dozens (nothing currently
planned) has the actual growth curve to decide from, instead of
re-deriving it or guessing.
