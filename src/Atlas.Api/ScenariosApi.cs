using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation;

namespace Atlas.Api;

/// <summary>
/// The backend-only surface for the scenario system (Stage 4 — no
/// dashboard UI for this yet, by explicit choice). List/inspect the
/// catalog, save a custom scenario, and start one running.
/// </summary>
public static class ScenariosApi
{
    public static void MapScenarioEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/scenarios");

        group.MapGet("/", async (IScenarioRepository repository, CancellationToken cancellationToken) =>
            Results.Ok(await repository.ListAllAsync(cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, IScenarioRepository repository, CancellationToken cancellationToken) =>
        {
            var scenario = await repository.FindByIdAsync(id, cancellationToken);
            return scenario is null ? Results.NotFound() : Results.Ok(scenario);
        });

        group.MapPost("/", async (CreateScenarioRequest request, IScenarioRepository repository, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest("Name is required.");
            }

            // A fresh Guid here identifies the scenario *definition* — an
            // ordinary CRUD-created Id, not something the simulation core
            // generates while running. ADR-009's "no Guid.NewGuid()" rule
            // is about determinism inside a running simulation, not about
            // how a user-submitted catalog entry gets an identity.
            var scenario = new Scenario(
                Guid.NewGuid(),
                request.Name,
                request.Description,
                request.Seed,
                request.InitialConditions,
                request.ScheduledEvents,
                FailureRules: [],
                request.Duration,
                request.Objectives);

            var saved = await repository.SaveAsync(scenario, cancellationToken);
            return Results.Created($"/api/scenarios/{saved.Id}", saved);
        });

        group.MapPost("/{id:guid}/run", async (Guid id, IScenarioRepository repository, ScenarioRunner runner, CancellationToken cancellationToken) =>
        {
            var scenario = await repository.FindByIdAsync(id, cancellationToken);
            if (scenario is null)
            {
                return Results.NotFound();
            }

            runner.Start(scenario);
            return Results.Ok(new { Started = scenario.Name });
        });
    }
}

public sealed record CreateScenarioRequest(
    string Name,
    string Description,
    int Seed,
    IReadOnlyList<EntityInitialCondition> InitialConditions,
    IReadOnlyList<ScheduledEvent> ScheduledEvents,
    TimeSpan Duration,
    IReadOnlyList<string> Objectives);
