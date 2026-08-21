# ADR-013: AI Is Optional and Blank by Default in a Hosted Deployment

## Status
Accepted — extends ADR-012, does not reverse it. ADR-012's decision (run
the AI Incident Commander against Ollama for local dev, via
`Microsoft.Extensions.AI`'s provider-swappable `IChatClient`) stands
unchanged. This ADR only generalizes how that `IChatClient` gets
configured once the same code runs somewhere other than this dev
machine.

## Context
Stage 14 makes ATLAS deployable to a real cloud host
(docs/CHANGELOG.md's Stage 14 entry). No cloud host in scope for this
project runs Ollama — it's a local-machine, GPU-backed dev tool
(ADR-012's Context), not something to bundle into a container deploy.
Before this ADR, `Atlas.Api`'s composition root read `Ollama:BaseUrl`
with a hardcoded fallback of `http://localhost:11434/v1` — harmless
locally (nothing else would ever be running there), but wrong for a
hosted deployment: it would silently register a real `IChatClient`
pointed at a `localhost` address that resolves to the container itself,
so every `/api/ai/ask` call would hang until timeout against a port
nothing is listening on, instead of failing fast with a clear reason.

The explicit product requirement (this stage's own scope, matching
CLAUDE.md's "assume AI will not be used in hosted version, leave the API
option blank but fillable for future work") is: AI is off by default in
a hosted environment, with a real, documented configuration slot to turn
it on later — pointed at Ollama somewhere reachable, or at a real cloud
LLM provider's own OpenAI-compatible endpoint, without a code change.

## Decision
1. **Rename the configuration section from `Ollama` to `Ai`** (`Ai:BaseUrl`,
   `Ai:Model`, and a new `Ai:ApiKey`). Not a cosmetic rename: the section
   now documents that it accepts *any* OpenAI-compatible chat completions
   endpoint, not specifically Ollama's — Ollama remains the concrete
   local-dev choice (ADR-012), but the config surface no longer implies
   it's the only one. `appsettings.Development.json` keeps `Ai:BaseUrl`
   pointed at Ollama's local endpoint, unchanged in effect from before.
2. **`Ai:BaseUrl` has no code-level default.** `appsettings.json` (the
   base config, loaded in every environment) never sets it, and it's
   absent from any hosted deployment's configuration unless an operator
   adds it. If it's missing or blank, `Atlas.Api`'s composition root
   registers no `IChatClient` at all.
3. **`AIModule.AddAIModule` takes an explicit `aiEnabled` flag`**, decided
   once by the composition root from whether `Ai:BaseUrl` is set — the
   module itself still never reads configuration directly
   (docs/ARCHITECTURE.md §6). When `false`, `IIncidentCommanderService`
   resolves to a new `AIUnavailableIncidentCommanderService` — a
   deliberate, labeled stand-in (CLAUDE.md rule 4: not a silent fake)
   whose only behavior is throwing `AIUnavailableException` with a
   message naming the exact configuration key to set.
4. **`AIApi` exposes both a clear failure and a clear status.**
   `POST /api/ai/ask` catches `AIUnavailableException` and returns 503
   with that message, distinct from the existing 502 used when a
   configured model's reply fails to parse — different problems
   (environment fact vs. runtime failure of an external dependency)
   deserve different status codes. A new `GET /api/ai/status` lets
   `Atlas.Web`'s `/ai` page ask up front, so it can show "AI isn't
   enabled in this deployment" before the operator ever types a
   question, not just after a failed POST.

## Consequences

**Positive**: `/ai` degrades honestly in a hosted deployment — a clear
message and a disabled form, not a spinner that hangs for a connection
timeout or an unhandled exception. Turning AI on later, on any host, is
exactly the config-only change ADR-012 originally promised: set
`Ai__BaseUrl` (and `Ai__Model`/`Ai__ApiKey` as needed) as environment
variables and redeploy — no code change, no rebuild logic. The same
mechanism now honestly supports a real cloud LLM provider later (any
endpoint speaking the OpenAI chat-completions wire format), not only
Ollama, without further generalization work.

**Negative**: two config key renames (`Ollama:BaseUrl`/`Ollama:Model` →
`Ai:BaseUrl`/`Ai:Model`) that touch `appsettings.Development.json`,
`Program.cs`, and this project's own docs (README.md, ROADMAP.md) —
mechanical, but real churn for what's otherwise a config-shape decision.
Anyone with an existing local `Ollama` section in an untracked local
override file needs to rename it too (a one-time, one-line fix,
mentioned in `docs/CHANGELOG.md`'s Stage 14 entry).

**Not addressed here**: which cloud host actually runs `Atlas.Api`
(that's Stage 14's separate containerization/deployment work), and
whether a real cloud LLM API key ever gets set on that host in practice
— genuinely optional per this project's scope (CLAUDE.md: "assume AI
will not be used in hosted version"), left for whoever runs the deployed
instance to decide.
