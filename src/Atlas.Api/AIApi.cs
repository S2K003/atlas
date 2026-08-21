using Atlas.Modules.AI;

namespace Atlas.Api;

/// <summary>
/// Stage 10's AI Incident Commander surface (docs/ARCHITECTURE.md §10,
/// ADR-012) — ask a free-form question, get back structured
/// <see cref="IncidentAnalysis"/>. Backend-only endpoint plus a dashboard
/// page (<c>Atlas.Web</c>'s <c>/ai</c>), same "no meaningful curl-only
/// version of an exploratory feature" reasoning as Stage 8's what-if API.
/// </summary>
public static class AIApi
{
    public static void MapAIEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/ai");

        // Stage 14 (docs/adr/0013-hosted-ai-configuration.md) — lets
        // Atlas.Web ask up front whether AI is configured in this
        // environment, so it can show a clear "not enabled here" state
        // instead of only discovering that from a failed POST /ask after
        // the operator has already typed a question. AIUnavailableIncidentCommanderService
        // is exactly the same DI registration either endpoint sees; this
        // just probes for it by type instead of calling AnalyzeAsync.
        group.MapGet("/status", (IIncidentCommanderService commander) =>
            Results.Ok(new AIStatusResponse(Enabled: commander is not AIUnavailableIncidentCommanderService)));

        group.MapPost("/ask", async (AskRequest request, IIncidentCommanderService commander, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Question))
            {
                return Results.BadRequest("Question must not be empty.");
            }

            try
            {
                var analysis = await commander.AnalyzeAsync(request.Question, cancellationToken);
                return Results.Ok(analysis);
            }
            catch (AIUnavailableException ex)
            {
                // No IChatClient configured in this environment (the
                // expected default for a hosted deployment) — an
                // environment fact, not a transient failure of an
                // external dependency, so this gets its own status code
                // rather than sharing 502 with the case below. Caught
                // ahead of the InvalidOperationException clause even
                // though AIUnavailableException doesn't derive from it
                // (see that type's own doc comment) — kept in this order
                // anyway so the more specific case reads first.
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (InvalidOperationException ex)
            {
                // The model's reply didn't parse into IncidentAnalysis's
                // schema — a real (if hopefully rare, per ADR-012's eval
                // harness) failure mode of a smaller local model, not a
                // client input problem. 502: this endpoint is itself
                // acting as a gateway to an external (if local) service.
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        });
    }
}

public sealed record AskRequest(string Question);

public sealed record AIStatusResponse(bool Enabled);
