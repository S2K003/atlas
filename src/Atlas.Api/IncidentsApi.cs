using Atlas.Modules.Incidents;

namespace Atlas.Api;

/// <summary>Read-only, backend-only surface for detected incidents (Stage 5 — no dashboard UI for this yet, same scope decision as Stage 4's scenario system).</summary>
public static class IncidentsApi
{
    public static void MapIncidentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/incidents");

        group.MapGet("/", (IIncidentStore store) => Results.Ok(store.ListAll()));

        group.MapGet("/{id:guid}", (Guid id, IIncidentStore store) =>
        {
            var incident = store.FindById(id);
            return incident is null ? Results.NotFound() : Results.Ok(incident);
        });
    }
}
