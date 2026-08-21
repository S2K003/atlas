# ADR-012: Local LLM via Ollama, Not a Cloud Provider

## Status
Accepted — supersedes the specific provider choice in
`docs/ARCHITECTURE.md` §10 ("an Anthropic Claude implementation
registered in DI"). ADR-007 (AI Human-in-the-Loop) is entirely
unaffected — that decision is about what the AI module is structurally
allowed to *do*, not which model answers it.

## Context
`docs/ARCHITECTURE.md` §10 named a cloud provider (Anthropic Claude via
`Microsoft.Extensions.AI`) as the default. Reaching Stage 10 for real,
that requires a paid, metered API key — a real external cost/dependency
none of Stages 0-9 needed. Every other infrastructure decision in this
project has deliberately favored what's fully local and free (Postgres
and RabbitMQ both run in Docker with no cloud account, ADR-005/ADR-006's
explicit reasoning), specifically because this is a personal learning
project that should stay runnable offline. A cloud LLM API key is the
one piece that would have broken that pattern for the first time.

Live-tested this dev machine (RTX 3050, 6GB VRAM; 16GB system RAM)
against Ollama, already installed. `qwen3:8b` (Q4_K_M, ~5.2GB) correctly
produced well-formed tool calls against both Ollama's native `/api/chat`
endpoint and its OpenAI-compatible `/v1/chat/completions` endpoint,
confirmed with a live request before committing to it — tool-calling
reliability at this size was the real risk, not a given.

## Decision
Run the AI Incident Commander against a **local Ollama model**
(`qwen3:8b` by default — chosen for confirmed-live tool-calling
reliability at a size this machine's 6GB VRAM comfortably fits;
`qwen3:4b` is a documented smaller fallback if resource pressure is an
issue), accessed through **`Microsoft.Extensions.AI.OpenAI`'s
`IChatClient`**, pointed at Ollama's OpenAI-compatible local endpoint
(`http://localhost:11434/v1`) rather than a real OpenAI/Anthropic
endpoint. This is not a new abstraction: `docs/ARCHITECTURE.md` §10
already specified `Microsoft.Extensions.AI`'s `IChatClient` specifically
*because* it's provider-swappable — Ollama is simply the concrete
provider registered in DI today. Nothing above the `IChatClient`
boundary (the typed tools, the structured-output contract, ADR-007's
human-approval gate) changes at all; swapping in a cloud provider later
is a DI registration change, not a rewrite, exactly as originally
designed.

## Consequences

**Positive**: zero marginal cost, zero API key/secret management, fully
offline-capable (matches every other infrastructure choice in this
project), and genuinely educational — running a local model with real
tool-calling is its own useful thing to have learned, not a lesser
substitute for the "real" cloud version.

**Negative**: a local 8B-class model is measurably less capable than a
frontier cloud model — expect shallower reasoning, occasional malformed
structured output (mitigated by `docs/ARCHITECTURE.md` §10's existing
"retried/failed call, never silently coerced" rule, which now matters
more, not less), and slower responses on this hardware than a cloud API
round-trip (a multi-tool-call turn against a real cascading failure took
~3 minutes live). One specific interaction confirmed live: Ollama's
OpenAI-compatible endpoint with `qwen3:8b` doesn't reliably call a tool
once a JSON-schema `response_format` is also set on the same request —
it narrates intending to call the tool but then fabricates content
matching the schema instead, a confidently-wrong-numbers failure mode,
not an empty or error response. Worked around by splitting each turn
into a tool-enabled phase and a separate tool-free structured-output
phase (`Atlas.Modules.AI/IncidentCommanderService.cs`'s doc comment has
the full transcript); whether this is an Ollama quirk, a `qwen3:8b`
quirk, or common to small local models generally is exactly what the AI
evaluation harness (this stage's own checklist item,
`tests/Atlas.EndToEndTests/AIIncidentCommanderEvalTests.cs`) is meant to
keep tracking as models change, rather than a one-time fix trusted to
still hold.

**Portability**: this machine's specific GPU/VRAM shaped the model
choice — running this project on different hardware may need a
different Ollama model (or the reverse: enough VRAM to comfortably run
something larger). The model name is configuration
(`appsettings.Development.json`), not hardcoded, for exactly this
reason.
