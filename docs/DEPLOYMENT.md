# Deployment

Stage 14 (docs/CHANGELOG.md) makes ATLAS deployable to a real cloud host.
This doc covers the two Dockerfiles, how to verify them locally before
trusting them anywhere else, the full environment variable reference, and
a concrete recommended path to a live URL.

## The two images

`src/Atlas.Api/Dockerfile` and `src/Atlas.Web/Dockerfile` are standard
multi-stage builds (SDK image to publish, `aspnet` runtime image to run)
— see each file's own comments for the full reasoning. Both **build
context must be the repository root**, not the project folder, because
Central Package Management (`Directory.Packages.props`/`Directory.Build.props`)
and every `ProjectReference` need the whole solution tree:

```sh
docker build -f src/Atlas.Api/Dockerfile -t atlas-api .
docker build -f src/Atlas.Web/Dockerfile -t atlas-web .
```

Each image runs as the non-root `$APP_UID` user (the documented .NET 8+
container convention) and listens on container port 8080.

## Verify locally first: `docker-compose.full.yml`

Before trusting either image to a real host, run the *entire* stack —
Postgres, RabbitMQ, Atlas.Api, Atlas.Web — as containers, built from the
same Dockerfiles a real host would use:

```sh
docker compose -f docker-compose.full.yml up --build
```

- Atlas.Web: <http://localhost:5042>
- Atlas.Api: <http://localhost:5004> (`/alive` for a bare liveness check,
  `/api/ai/status` to confirm AI is off by default)

This is a separate file from `docker-compose.yml` on purpose —
`docker-compose.yml` stays exactly what it's always been (dev
infrastructure only, for the normal `dotnet run` local-dev loop);
`docker-compose.full.yml` exists for this verification step and for
anyone who'd rather run everything as containers locally. Confirmed live
(Stage 14): both images build cleanly, the full stack starts, `/alive`
returns 200, `/health` correctly 404s outside Development (see below),
`/api/ai/status` reports `{"enabled":false}` with nothing configured, and
Atlas.Web's home page renders the running city (PowerPlant-01 and the
rest of NOVA's six entities) through the containerized Atlas.Api.

## Migrations

Both modules' EF Core migrations (`SimulationDbContext`, `ScenariosDbContext`)
now apply automatically at Atlas.Api startup (Stage 14, `Program.cs`) —
a hosted container has no shell to run README's local-dev
`dotnet ef database update` commands by hand. This is best-effort, not
fatal: if the database isn't reachable yet, Atlas.Api still starts
(logs a warning, `/health` reports it — same "fail closed, don't crash"
behavior Stage 1 established), and migrations are retried on the next
restart. The manual `dotnet ef database update` commands in README.md
still work unchanged for anyone who wants to apply them ahead of time.

## Health checks

- **`/alive`** — bare liveness ("is the process up"), no dependency
  detail, mapped in **every** environment. Point a hosting platform's
  own health-check probe at this.
- **`/health`** — every registered check, including each failed
  dependency's own exception detail (e.g. a DB host/port on a connection
  failure) — mapped **only** in Development, unchanged from the original
  .NET Aspire ServiceDefaults template default. Exposing that level of
  detail on an unauthenticated production endpoint is a real information
  leak, not just noise.

## Configuration reference

Every variable below is read from `IConfiguration` — set it as an
environment variable using ASP.NET Core's double-underscore section
separator (`Ai__BaseUrl`, not `Ai:BaseUrl`) on whichever host you use.

| Variable | Required | Default | Notes |
|---|---|---|---|
| `ConnectionStrings__Postgres` | Yes (Atlas.Api) | none — startup throws without it | `Host=...;Port=5432;Database=atlas;Username=...;Password=...` |
| `ConnectionStrings__RabbitMq` | No | `amqp://atlas:atlas_dev@localhost:5672` | Only the Resilience Lab (`/resilience`) needs a reachable broker; the rest of ATLAS runs fine without one (MassTransit retries in the background, confirmed live) |
| `Ai__BaseUrl` | No | *(blank)* | An OpenAI-compatible chat completions endpoint. Blank means AI is off (ADR-013) — the expected default for a hosted deployment (CLAUDE.md: "assume AI will not be used in hosted version"). Point it at a reachable Ollama instance, or a real cloud LLM provider's own endpoint, to enable `/ai` |
| `Ai__Model` | No | `qwen3:8b` | Ignored while `Ai__BaseUrl` is blank |
| `Ai__ApiKey` | No | *(harmless local placeholder)* | Only meaningful against a real cloud provider that checks it — Ollama ignores it |
| `AtlasApi__BaseUrl` (Atlas.**Web** only) | Yes | none — startup throws without it | Where Atlas.Web reaches Atlas.Api, e.g. `http://atlas-api:8080` in a container network, or Atlas.Api's public URL if the two are deployed as fully separate services |
| `ASPNETCORE_ENVIRONMENT` | No | `Production` (implicit — unset means not Development) | Set to `Production` explicitly, or simply don't set `Development` — see the health-check section above for what this gates |

`ASPNETCORE_URLS` is already set inside each Dockerfile
(`http://+:8080`) — don't override it unless your host requires a
different container port.

## Deploying to a real host, for free

Any host that can run an arbitrary Docker image, keep a long-running
process alive (the tick loop — ADR-011's interim in-process hosting,
still true here), support WebSockets (SignalR), and provide a Postgres
works — the two Dockerfiles and the environment variable reference above
are identical regardless of host. Hosting-platform free tiers change
often enough that a recommendation here needs to be checked against
what's actually true *now*, not assumed from general knowledge — the
combination below was verified live (web search, Stage 14) as still
genuinely free, no credit card, no time-boxed trial, as of this stage:

| Piece | Provider | Why this one |
|---|---|---|
| Postgres | **[Neon](https://neon.tech)** | Free tier never expires (unlike Render's own free Postgres, which self-destructs after 30 days) — 0.5 GB storage, no card required |
| RabbitMQ (optional — only the Resilience Lab, `/resilience`, needs it) | **[CloudAMQP](https://www.cloudamqp.com)** "Little Lemur" plan | Genuinely free, not a trial — 1M messages/month, deleted only after 2 months of total inactivity |
| Atlas.Api + Atlas.Web | **[Render](https://render.com)** | Free web services, no card required, native Dockerfile + monorepo support (build context = repo root, dockerfile path per service — exactly this repo's shape) |

Railway and Fly.io are deliberately not the recommendation here: Railway
dropped its permanent free tier (a one-time $5 trial credit, then a
paid plan); Fly.io removed free-tier signups entirely in late 2024 (new
accounts get a short trial, then billing). Both still work as *paid*
hosts if you'd rather use one of them later — the Dockerfiles don't care.

### 1. Postgres (Neon)

1. Sign up at [neon.tech](https://neon.tech) (GitHub/Google/email — no
   card). Create a project.
2. Neon gives you a connection string shaped like
   `postgresql://user:password@ep-xxx-pooler.region.aws.neon.tech/dbname?sslmode=require`.
   Convert it to the `Host=...;` key-value format Npgsql expects, and
   keep the SSL requirement (Neon requires TLS; the local Postgres
   container this project runs in `docker-compose.yml` doesn't, so
   without this the connection fails, not degrades):
   ```
   Host=ep-xxx-pooler.region.aws.neon.tech;Port=5432;Database=dbname;Username=user;Password=password;Ssl Mode=Require;Trust Server Certificate=true
   ```
   This is the value for `ConnectionStrings__Postgres` (below).

### 2. RabbitMQ (CloudAMQP) — optional

Skip this if you don't need `/resilience` working on the hosted
deployment; everything else runs fine without a broker (MassTransit
retries connecting in the background rather than crashing the app —
confirmed live earlier in this stage).

1. Sign up at [cloudamqp.com](https://www.cloudamqp.com), create a
   **Little Lemur (Free)** instance.
2. Copy its AMQP URL from the instance details page (shaped like
   `amqps://user:password@host/vhost` — note `amqps`, TLS, not `amqp`).
   This is the value for `ConnectionStrings__RabbitMq`.

### 3. Atlas.Api + Atlas.Web (Render)

1. Push this repo to GitHub if it isn't already there — Render deploys
   from a connected Git repository, not a local upload.
2. Sign up at [render.com](https://render.com) (GitHub OAuth — no card),
   connect the GitHub repo.
3. **New → Web Service**, select this repo. Choose **Docker** as the
   environment/runtime. Set:
   - Dockerfile path: `src/Atlas.Api/Dockerfile`
   - Docker build context: `.` (repo root)
   - Health check path: `/alive`
   - Environment variables: `ConnectionStrings__Postgres` (from step 1),
     `ConnectionStrings__RabbitMq` (from step 2, if used). Leave
     `Ai__BaseUrl` unset — AI stays off (ADR-013), exactly the intended
     default.
   - Free instance type.
4. Once it's deployed, copy its public URL (`https://atlas-api-xxxx.onrender.com`).
5. **New → Web Service** again for Atlas.Web:
   - Dockerfile path: `src/Atlas.Web/Dockerfile`
   - Docker build context: `.`
   - Environment variables: `AtlasApi__BaseUrl` set to the URL from step 4.
   - Free instance type.
6. Render assigns both services a public `onrender.com` URL automatically
   — no separate "generate a domain" step needed. Open Atlas.Web's URL;
   that's the shareable link.

**Free-tier tradeoff worth knowing going in**: Render's free web services
spin down after 15 minutes of no traffic and take about a minute to wake
back up on the next request — fine for a personal/portfolio deployment,
not for something that needs to always be instantly responsive. Two
services (Atlas.Api + Atlas.Web) both being free-tier also share the
same 750-instance-hour/month workspace budget; comfortably enough for
one deployment running continuously, worth knowing if more services get
added later.

## Known limitation: single-instance only

ADR-011's "interim tick-loop hosting" decision (the simulation clock
runs in-process inside Atlas.Api, no separate worker/broker carries tick
events between processes yet) means **running more than one Atlas.Api
replica would give each replica its own independent simulation world**,
not a shared one — SignalR clients connected to different replicas would
see different, diverging state. Deploy exactly one Atlas.Api instance.
This is an existing, already-documented architectural interim state
(ADR-011), not a new limitation Stage 14 introduces — Stage 14 only
makes it reachable from outside this dev machine for the first time, so
it's worth restating here where a deployer would actually need to know
it.
