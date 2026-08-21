using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Atlas.IntegrationTests;

/// <summary>
/// Stage 14's conditional-AI behavior (docs/adr/0013-hosted-ai-configuration.md)
/// — boots the real Atlas.Api host in-process with <c>Ai:BaseUrl</c>
/// forced blank, the exact condition a hosted deployment starts from by
/// default. Proves <c>/api/ai/*</c> degrades to a clear, typed response
/// rather than an opaque DI failure or a request that hangs against an
/// unreachable local endpoint.
/// </summary>
public class AIApiTests
{
    /// <summary>
    /// Overriding <c>Ai:BaseUrl</c> via <c>WithWebHostBuilder(...).ConfigureAppConfiguration(...)</c>
    /// — the pattern <see cref="ApiHostTests"/> uses for its Postgres
    /// connection string — does not actually override a value already
    /// set by <c>appsettings.Development.json</c> for this minimal-hosting,
    /// top-level-<c>Program.cs</c> app (confirmed live: the override was
    /// silently ignored). An actual OS environment variable does take
    /// effect — <c>AddEnvironmentVariables()</c> is unconditionally part
    /// of <c>WebApplication.CreateBuilder</c>'s configuration chain and
    /// outranks <c>appsettings.{Environment}.json</c>. Set here, then the
    /// host is forced to build immediately (<c>factory.Services</c>
    /// triggers <see cref="WebApplicationFactory{TEntryPoint}"/>'s lazy
    /// build, which it caches from then on) before the variable is
    /// cleared — safe from cross-test interference because xUnit runs
    /// the two methods in this class sequentially (only different test
    /// classes run in parallel by default), and no other test in this
    /// project reads <c>Ai__BaseUrl</c>.
    /// </summary>
    private static WebApplicationFactory<Program> CreateFactoryWithAIDisabled()
    {
        Environment.SetEnvironmentVariable("Ai__BaseUrl", "");
        try
        {
            var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, config) =>
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=atlas;Username=atlas;Password=atlas_dev",
                    })));
            _ = factory.Services; // force the build now, while Ai__BaseUrl is still blank.
            return factory;
        }
        finally
        {
            Environment.SetEnvironmentVariable("Ai__BaseUrl", null);
        }
    }

    [Fact]
    public async Task Status_endpoint_reports_disabled_when_no_ai_base_url_is_configured()
    {
        await using var factory = CreateFactoryWithAIDisabled();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/ai/status");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var status = await response.Content.ReadFromJsonAsync<AIStatusResponseDto>();
        Assert.NotNull(status);
        Assert.False(status.Enabled);
    }

    [Fact]
    public async Task Ask_endpoint_returns_503_when_no_ai_base_url_is_configured()
    {
        await using var factory = CreateFactoryWithAIDisabled();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/ai/ask", new AskRequestDto("What's the status of the power grid?"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Ai:BaseUrl", body);
    }

    private sealed record AIStatusResponseDto(bool Enabled);

    private sealed record AskRequestDto(string Question);
}
