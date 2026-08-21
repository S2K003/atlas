# Atlas.ServiceDefaults

Shared OTel/health-check/resilience wiring every hosted project takes a
reference to (`docs/ARCHITECTURE.md` §12, ADR-008) — call
`builder.AddServiceDefaults()` in `Program.cs`, and `app.MapDefaultEndpoints()`
after building the app (replaces a manual `app.MapHealthChecks("/health")`
call — don't do both, the route registers twice).

**Populated in Stage 6** (Observability). Was a placeholder from Stage 0
through Stage 5 — the Aspire packages needed a network-connected
`dotnet restore`, unavailable in the sandbox this project started in.
Confirmed working (`dotnet new install Aspire.ProjectTemplates`
succeeded) before Stage 6 started; see `docs/CHANGELOG.md`.

Traces/metrics include `Atlas.Simulation` and `Atlas.Incidents` — the
`ActivitySource`/`Meter` names `Atlas.Modules.Simulation` and
`Atlas.Modules.Incidents` own. This project has no reference to either
module (deliberately — it's bottom-layer shared infrastructure); the
names are matched by string literal, same reasoning as
`EntityInitialCondition`'s doc comment.
