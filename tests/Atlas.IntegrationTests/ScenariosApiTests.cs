using System.Net.Http.Json;
using Atlas.Modules.Scenarios;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Atlas.IntegrationTests;

/// <summary>
/// Only exercises endpoints that don't need a live Postgres — GET-by-Id
/// and run for a built-in scenario, both of which short-circuit before
/// any query runs (see ScenarioRepository.FindByIdAsync). The list and
/// save endpoints do need a live database (custom scenarios are
/// EF-persisted) — verified separately against a real Postgres instance,
/// see docs/CHANGELOG.md's Stage 4 entry for how.
/// </summary>
public class ScenariosApiTests
{
    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=atlas;Username=atlas;Password=atlas_dev",
                })));

    [Fact]
    public async Task Get_by_id_returns_a_built_in_scenario()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/scenarios/{BuiltInScenarios.NormalDay.Id}");

        response.EnsureSuccessStatusCode();
        var scenario = await response.Content.ReadFromJsonAsync<Scenario>();
        Assert.NotNull(scenario);
        Assert.Equal("Normal Day", scenario.Name);
    }

    // Get_by_id_returns_404_for_an_unknown_id is deliberately not here: an
    // unknown Id isn't a built-in, so FindByIdAsync falls through to a
    // real database query — it can't be faked as DB-safe. Verified
    // manually against a live Postgres instead; see docs/CHANGELOG.md's
    // Stage 4 entry.

    [Fact]
    public async Task Run_starts_a_built_in_scenario()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync($"/api/scenarios/{BuiltInScenarios.PowerGridFailure.Id}/run", content: null);

        response.EnsureSuccessStatusCode();
    }
}
