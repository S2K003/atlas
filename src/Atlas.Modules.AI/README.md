# Atlas.Modules.AI

Owns: tool orchestration, context curation, and structured
recommendations for the AI Incident Commander
(`docs/ARCHITECTURE.md` §10). Structurally limited to *proposing*
interventions — it has no code path capable of mutating simulation
state or approving/applying anything (ADR-007), enforced by
`Atlas.ArchitectureTests/InterventionAiBoundaryTests.cs` (see
`Atlas.Modules.Interventions/README.md` for how that test actually
works).

## What's here (Stage 10)

- **`IncidentCommanderTools`** — eleven typed tools as plain instance
  methods (`ListEntities`, `InspectEntity`, `GetDependencyGraph`,
  `GetIncidentTimeline`, `GetRecentEvents`, `GetMetrics`,
  `RunSimulation`, `CompareSimulations`, `FindHistoricalIncidents`,
  `EvaluateIntervention`, `ProposeIntervention`), each wrapped with
  `AIFunctionFactory.Create` for the chat client to call. Kept as
  ordinary methods rather than the `AIFunction` objects themselves so
  they're trivially unit-testable without a chat client involved at
  all — `IncidentCommanderToolsTests.cs` calls them directly. Every
  tool returns a small, purpose-built DTO (`ToolResults.cs`) — the
  context-curation layer docs/ARCHITECTURE.md §10 asks for, never a raw
  domain object graph.
- **`IncidentAnalysis`** — the structured-output contract (`Summary`,
  `LikelyRootCause`, `Evidence`, `RecommendedActions`,
  `PredictedImpact`, `Risks`, `Confidence`, `Assumptions`), requested
  from the model as JSON-schema-constrained output and validated on the
  way in.
- **`IncidentCommanderService`** — orchestrates one question-answering
  turn against `Microsoft.Extensions.AI`'s `IChatClient` in **two
  separate phases**, not one — see below for why.
- **`AIModule.AddAIModule`** — registers `IncidentCommanderTools` and
  `IIncidentCommanderService` **scoped**, not singleton, because
  `IncidentCommanderTools` depends on `Atlas.Modules.Simulation.IReplayService`,
  which is itself scoped (a real per-request `DbContext` underneath).
  Deliberately does *not* register `IChatClient` itself — building one
  means picking a concrete provider and reading host configuration,
  neither of which this module should know about; `Atlas.Api`'s
  composition root does that (see its `Program.cs` comment) and this
  module just consumes whatever `IChatClient` it finds in the
  container.

## A real limitation, found and fixed live

Ollama's OpenAI-compatible endpoint with `qwen3:8b` doesn't reliably
call a tool once a JSON-schema `response_format` is also set on the
*same* request — confirmed via a raw request to `/v1/chat/completions`
with both `tools` and `response_format` set: the model's own reasoning
trace shows it *intending* to call the tool ("I should structure the
tool call correctly...") but then it just emits fabricated content
satisfying the schema instead — confidently wrong numbers, not an empty
or error response, which is the dangerous failure mode. Dropping either
`tools` or `response_format` alone fixes it.

`IncidentCommanderService.AnalyzeAsync` splits every turn into two
requests instead of one: **phase 1** offers tools with no response
format and lets `UseFunctionInvocation`'s middleware run its full
multi-turn tool-calling loop, unconstrained; **phase 2** is a second,
tool-free request over the same message transcript asking the model to
restate its findings in `IncidentAnalysis`'s shape — it's formatting an
answer it already reasoned through, not answering cold. See
`IncidentCommanderService.cs`'s doc comment for the full transcript
that surfaced this.

Whether this is an Ollama quirk, a `qwen3:8b` quirk, or common across
small local models generally is exactly what the evaluation harness
below is meant to keep tracking as models change.

## Evaluation harness

`tests/Atlas.EndToEndTests/AIIncidentCommanderEvalTests.cs` — a handful
of real questions against the live stack, each with a concrete,
checkable expectation (does it name the real entities, does it
correctly identify a cascading failure's actual root cause rather than
a downstream symptom, does it keep `Confidence` on a 0.0–1.0 scale
rather than treating it as a percentage). Needs the full live stack
(Atlas.Api + Postgres + RabbitMQ + Ollama), so it's opt-in via
`ATLAS_LIVE_EVAL=1` and never runs as part of a plain `dotnet test` —
see `LiveEvalFactAttribute.cs`.

## Prior state

Empty as of Stage 0. First real content was originally planned around
Anthropic's Claude API (docs/ARCHITECTURE.md's Stage -1 draft) —
revised mid-Stage-10 to a fully local model via Ollama once a real
cloud API key turned out not to be available; see
`docs/adr/0012-local-llm-via-ollama.md` for the full reasoning
(confirmed live on a 6GB-VRAM GPU before committing to it).
