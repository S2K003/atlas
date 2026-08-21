# ADR-005: Database Choice

## Status
Accepted

## Context
`CLAUDE.md` leaves this open: "EF Core over PostgreSQL or SQL Server —
pick one in the architecture doc and justify it." ATLAS needs: relational
integrity for domain aggregates, flexible/variable-shaped storage for
event payloads and scenario definitions, solid EF Core support, and to
run well in a Docker-based local dev setup (and later, Testcontainers
integration tests, and Aspire orchestration).

## Decision
**PostgreSQL**, via the `Npgsql.EntityFrameworkCore.PostgreSQL`
provider. Reasons, in order of weight:

1. **JSONB** is a first-class, indexable, queryable column type — a
   direct fit for `EventEnvelope.Payload` and
   `Scenario.InitialConditions`/`FailureRules`, without resorting to a
   second datastore for semi-structured data.
2. **Cross-platform and free** — runs identically in Docker on the dev
   machine, in CI (GitHub Actions services or Testcontainers), and in
   whatever Stage 15 hosting target gets chosen, with no licensing
   question attached.
3. **Learning ROI** — Postgres is the more commonly used engine across
   modern .NET shops building cloud-native systems today; SQL Server
   remains excellent but is a narrower, more Windows/Microsoft-stack-
   specific skill by comparison.
4. EF Core support via Npgsql is mature and well-maintained; nothing in
   ATLAS's data model needs a SQL Server-specific feature.

## Consequences
**Positive**: one engine for both relational and semi-structured needs,
no licensing friction, fits the Docker/Testcontainers/Aspire local-dev
story cleanly.

**Negative**: a few EF Core provider-specific behaviors (migrations
syntax, some LINQ translation edge cases) are Postgres-specific
knowledge rather than SQL Server-specific knowledge — an explicit
tradeoff, not an oversight. Schema-per-module (§7 of
`ARCHITECTURE.md`) is a Postgres-native concept (`CREATE SCHEMA`) that
maps cleanly here.
