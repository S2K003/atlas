using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Atlas.IntegrationTests;

/// <summary>
/// Boots the real Atlas.Api host in-process (docs/ARCHITECTURE.md §13:
/// integration tests exercise real wiring, not mocks) and checks it comes
/// up and responds correctly — including responding *correctly to a
/// database it can't reach*, which is the behavior Stage 1's health check
/// is actually meant to guarantee (fail closed, don't crash).
///
/// The connection string below points at nothing real on purpose: these
/// tests must pass with or without a live Postgres instance, since CI and
/// most local dev runs won't have one until Testcontainers-backed
/// integration tests are added alongside real Simulation module content
/// (docs/ARCHITECTURE.md §13).
/// </summary>
public class ApiHostTests
{
    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=atlas;Username=atlas;Password=atlas_dev",
                })));

    /// <summary>
    /// Stage 14's Production-environment factory (docs/CHANGELOG.md) —
    /// exercises what a hosted deployment actually looks like:
    /// <c>appsettings.Development.json</c> never loads, so every value it
    /// would otherwise have supplied (including the Postgres connection
    /// string) must come from real configuration instead.
    /// <c>WithWebHostBuilder(...).ConfigureAppConfiguration(...)</c> —
    /// <see cref="CreateFactory"/>'s own approach — does not actually
    /// override a value for this minimal-hosting, top-level-Program.cs
    /// app (confirmed live); real OS environment variables do, because
    /// <c>AddEnvironmentVariables()</c> is unconditionally part of
    /// <c>WebApplication.CreateBuilder</c>'s configuration chain. Set,
    /// then the host is forced to build immediately (<c>factory.Services</c>
    /// triggers <see cref="WebApplicationFactory{TEntryPoint}"/>'s lazy
    /// build, cached from then on) before the variables are cleared —
    /// safe from cross-test interference because xUnit runs this class's
    /// methods sequentially (only different test classes run in parallel
    /// by default).
    /// </summary>
    private static WebApplicationFactory<Program> CreateProductionFactory()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production");
        Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", "Host=localhost;Port=5432;Database=atlas;Username=atlas;Password=atlas_dev");
        try
        {
            var factory = new WebApplicationFactory<Program>();
            _ = factory.Services;
            return factory;
        }
        finally
        {
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", null);
            Environment.SetEnvironmentVariable("ConnectionStrings__Postgres", null);
        }
    }

    [Fact]
    public async Task Root_endpoint_returns_ok()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Atlas.Api is running.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Health_endpoint_reports_unavailable_when_the_database_is_unreachable()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    /// <summary>
    /// Stage 14 (docs/CHANGELOG.md) — a hosted platform's own health
    /// probe needs /alive reachable outside Development too (see
    /// Atlas.ServiceDefaults.Extensions.MapDefaultEndpoints's doc comment).
    /// </summary>
    [Fact]
    public async Task Alive_endpoint_is_reachable_outside_development()
    {
        await using var factory = CreateProductionFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/alive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>The Development-only detail endpoint genuinely shouldn't exist outside Development — the negative case of the fix above.</summary>
    [Fact]
    public async Task Health_endpoint_does_not_exist_outside_development()
    {
        await using var factory = CreateProductionFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
