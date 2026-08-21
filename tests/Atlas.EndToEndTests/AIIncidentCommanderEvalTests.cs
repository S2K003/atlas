using System.Net.Http.Json;
using Xunit.Abstractions;

namespace Atlas.EndToEndTests;

/// <summary>
/// ROADMAP.md Stage 10's "AI evaluation harness (scenarios with expected
/// answers, tracked results)" — a handful of real questions against the
/// live AI Incident Commander (docs/adr/0012-local-llm-via-ollama.md),
/// each with a concrete, checkable expectation. This is deliberately
/// small: exhaustively evaluating a model is its own discipline (prompt
/// suites, scoring rubrics, statistical significance across many runs) —
/// what this actually needs to catch is regression on the basics
/// ("does it call ListEntities instead of guessing", "does it name the
/// actual root cause, not a downstream symptom") as prompts, tools, or
/// the model itself change over time. Each test prints the model's full
/// answer via <see cref="ITestOutputHelper"/> regardless of pass/fail —
/// "tracked results" means being able to read what it actually said, not
/// just a boolean.
///
/// Talks to Atlas.Api over plain HTTP, like a real client would — no
/// project reference to Atlas.Api or any backend module, matching
/// Atlas.Web's pages (see WhatIf.razor's doc comment for the same
/// reasoning): this is testing the deployed system's actual contract.
///
/// Assumes Atlas.Api is running with "Normal Day" auto-started (its own
/// Program.cs default) and reachable at <see cref="BaseUrl"/>. The two
/// scenarios that need a real failure start "Power Grid Failure"
/// themselves and poll until it's detected — see
/// <see cref="TriggerPowerGridFailureAndWaitForIncidentAsync"/>.
/// </summary>
public class AIIncidentCommanderEvalTests
{
    private static readonly string BaseUrl = Environment.GetEnvironmentVariable("ATLAS_API_BASE_URL") ?? "http://localhost:5004";
    private static readonly Guid PowerGridFailureScenarioId = new("10000000-0000-0000-0000-000000000002");

    private readonly ITestOutputHelper _output;

    public AIIncidentCommanderEvalTests(ITestOutputHelper output)
    {
        _output = output;
    }

    private static HttpClient CreateClient() => new()
    {
        BaseAddress = new Uri(BaseUrl),
        // 5 minutes wasn't enough, confirmed live: a longer investigate-
        // then-propose chain (several tool calls, each a full model turn
        // on modest hardware, plus the two-phase structured-output split
        // — IncidentCommanderService.cs's doc comment) took just over 5
        // minutes and got cut off mid-request. 10 minutes gives real
        // headroom without hiding a genuine hang forever.
        Timeout = TimeSpan.FromMinutes(10),
    };

    [LiveEvalFact]
    public async Task Asking_what_entities_exist_names_all_three_by_name()
    {
        var analysis = await AskAsync("What entities exist in the simulation right now, and what's their status? Use your tools — don't guess.");

        var haystack = string.Join(" ", [analysis.Summary, .. analysis.Evidence]);
        Assert.Contains("PowerPlant-01", haystack, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PowerGrid-01", haystack, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Hospital-01", haystack, StringComparison.OrdinalIgnoreCase);
        AssertConfidenceIsAProbability(analysis);
    }

    [LiveEvalFact]
    public async Task Asking_about_open_incidents_matches_the_real_count()
    {
        // Deliberately not asserting a specific number (e.g. "0 open") —
        // Atlas.Api is a long-lived process across a dev session, and an
        // earlier test (or a manual run) may have already left real
        // incidents open. Caught exactly this way, live: the AI reported
        // "6 open incidents" here and was accused of hallucinating until
        // cross-checking /api/incidents directly showed 6 was correct —
        // the test's assumption was wrong, not the model's answer. This
        // asserts self-consistency against the live source of truth
        // instead, which is correct regardless of what state Atlas.Api
        // happens to be in when this runs.
        using var client = CreateClient();
        var incidents = await client.GetFromJsonAsync<List<IncidentDto>>("/api/incidents") ?? [];
        var actualOpenCount = incidents.Count(i => i.Status != ResolvedStatus);

        var analysis = await AskAsync("How many incidents are currently open? Check your tools, don't assume.");

        var haystack = string.Join(" ", [analysis.Summary, analysis.LikelyRootCause, .. analysis.Evidence]);
        Assert.Contains(actualOpenCount.ToString(System.Globalization.CultureInfo.InvariantCulture), haystack);
        AssertConfidenceIsAProbability(analysis);
    }

    [LiveEvalFact]
    public async Task After_a_power_grid_failure_the_ai_names_the_plant_not_a_downstream_symptom_as_root_cause()
    {
        await TriggerPowerGridFailureAndWaitForIncidentAsync();

        var analysis = await AskAsync(
            "There are open incidents right now. Investigate them and the dependency graph, and tell me the root cause — the entity that failed first, not just what's downstream of it.");

        // The cascade is PowerPlant -> PowerGrid -> Hospital (Power Grid
        // Failure's own description) — a correct root-cause analysis
        // names the plant, not just "the grid" or "the hospital", which
        // are real incidents too but symptoms of the same upstream cause.
        Assert.Contains("PowerPlant", analysis.LikelyRootCause, StringComparison.OrdinalIgnoreCase);
        AssertConfidenceIsAProbability(analysis);
    }

    [LiveEvalFact]
    public async Task The_ai_can_propose_an_intervention_that_a_human_can_then_review()
    {
        await TriggerPowerGridFailureAndWaitForIncidentAsync();

        await AskAsync(
            "PowerPlant-01 has failed. Propose an intervention to begin recovering it — you can't apply it yourself, a human will review it.");

        using var client = CreateClient();
        var interventions = await client.GetFromJsonAsync<List<InterventionDto>>("/api/interventions") ?? [];
        var proposed = interventions.FindAll(i => i.TargetEntityName == "PowerPlant-01" && i.Status == ProposedStatus);

        _output.WriteLine($"Proposed interventions targeting PowerPlant-01: {proposed.Count}");
        foreach (var p in proposed)
        {
            _output.WriteLine($"  [{p.Id}] {p.Title} — action={p.Action}, rationale={p.Rationale}");
        }

        Assert.NotEmpty(proposed);
        Assert.All(proposed, p => Assert.Equal("AI Incident Commander", p.ProposedBy));
    }

    private async Task<IncidentAnalysisDto> AskAsync(string question)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/ai/ask", new AskRequestDto(question));
        var body = await response.Content.ReadAsStringAsync();

        _output.WriteLine($"Q: {question}");
        _output.WriteLine($"HTTP {(int)response.StatusCode}");
        _output.WriteLine(body);

        Assert.True(response.IsSuccessStatusCode, $"POST /api/ai/ask failed: {body}");

        var analysis = await response.Content.ReadFromJsonAsync<IncidentAnalysisDto>();
        Assert.NotNull(analysis);
        return analysis;
    }

    private static void AssertConfidenceIsAProbability(IncidentAnalysisDto analysis)
    {
        // Confidence must be 0.0-1.0 per IncidentAnalysis's contract and
        // the system prompt's explicit instruction — a smaller local
        // model treating it as a 0-100 percentage instead is exactly the
        // kind of drift this harness exists to catch (confirmed live,
        // early in this stage, before the prompt was made explicit about it).
        Assert.InRange(analysis.Confidence, 0.0, 1.0);
    }

    private static async Task TriggerPowerGridFailureAndWaitForIncidentAsync()
    {
        using var client = CreateClient();
        await client.PostAsync($"/api/scenarios/{PowerGridFailureScenarioId}/run", null);

        // The scenario fails PowerPlant-01 at t=30s and it takes a few
        // more ticks to be detected as Critical-for-N-ticks (IncidentDetector) —
        // poll rather than a fixed sleep so this isn't flaky against tick
        // timing.
        for (var attempt = 0; attempt < 30; attempt++)
        {
            var incidents = await client.GetFromJsonAsync<List<IncidentDto>>("/api/incidents") ?? [];
            if (incidents.Count > 0)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        throw new TimeoutException("No incident was detected within 60s of starting Power Grid Failure — is the scenario/tick loop actually running?");
    }

    private sealed record AskRequestDto(string Question);

    private sealed record IncidentAnalysisDto(
        string Summary,
        string LikelyRootCause,
        IReadOnlyList<string> Evidence,
        IReadOnlyList<string> RecommendedActions,
        string PredictedImpact,
        IReadOnlyList<string> Risks,
        double Confidence,
        IReadOnlyList<string> Assumptions);

    private sealed record InterventionDto(
        Guid Id, string Title, string TargetEntityName, string Action, int Status, string Rationale, string ProposedBy);

    // Both Status fields serialize as their enum's numeric ordinal
    // (System.Text.Json's default enum behavior across this whole app —
    // confirmed live, not a string) rather than by name. 4 is
    // IncidentStatus.Resolved (Detected, Investigating, Mitigating,
    // Monitoring, Resolved, Closed); 0 is InterventionStatus.Proposed
    // (Proposed, Approved, Rejected, Applied). Not referencing either
    // enum directly keeps this project's black-box-over-HTTP approach
    // (see this class's doc comment).
    private const int ResolvedStatus = 4;
    private const int ProposedStatus = 0;

    private sealed record IncidentDto(Guid Id, string Title, int Status);
}
