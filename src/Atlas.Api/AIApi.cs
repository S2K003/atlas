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
