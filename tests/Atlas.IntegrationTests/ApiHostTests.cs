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
}
