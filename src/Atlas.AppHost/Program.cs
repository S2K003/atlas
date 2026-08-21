// .NET Aspire local-orchestration layer (ADR-008). Was a placeholder
// through Stage 5 — see this project's README.md for why, and
// docs/CHANGELOG.md's Stage 6 entry for when that stopped being true.
var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres-server")
    .WithDataVolume("atlas-postgres-data");

// Resource name "Postgres" matches the "Postgres" key every module's
// AddXModule looks up via configuration.GetConnectionString("Postgres")
// — that's what makes WithReference below "just work" without each
// project needing its own hardcoded connection string when run through
// the AppHost.
var database = postgres.AddDatabase("Postgres", databaseName: "atlas");

// Stage 9 (Resilience Lab, ADR-006) — resource name "RabbitMq" matches
// the "RabbitMq" connection-string key Atlas.Api's bus configuration
// looks up, same "just works" reasoning as "Postgres" above. The
// management UI (http://localhost:15672-ish, resolved port shown in the
// Aspire dashboard) comes along for free with WithManagementPlugin.
var rabbitMq = builder.AddRabbitMQ("RabbitMq")
    .WithDataVolume("atlas-rabbitmq-data")
    .WithManagementPlugin();

var api = builder.AddProject<Projects.Atlas_Api>("atlas-api")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(rabbitMq)
    .WaitFor(rabbitMq);

builder.AddProject<Projects.Atlas_Web>("atlas-web")
    .WithReference(api)
    .WaitFor(api)
    // Atlas.Web's WorldHub connection (Home.razor) needs a literal URL,
    // not an HttpClient — service discovery's usual env-var convention
    // doesn't help there, so this passes the Api resource's actual
    // resolved endpoint through the same config key
    // (appsettings.Development.json's "AtlasApi:BaseUrl") the app
    // already reads outside Aspire.
    .WithEnvironment("AtlasApi__BaseUrl", api.GetEndpoint("http"));

builder.Build().Run();
