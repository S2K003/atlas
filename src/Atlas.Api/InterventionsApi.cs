using Atlas.Modules.Interventions;

namespace Atlas.Api;

/// <summary>
/// The human review side of ADR-007's human-in-the-loop guarantee — every
/// intervention the AI proposes (<see cref="IInterventionProposer"/>,
/// consumed only by <c>Atlas.Modules.AI</c>) is listed, approved, rejected,
/// or applied here, through the full <see cref="IInterventionStore"/>,
/// which <c>Atlas.Modules.AI</c> is structurally forbidden from touching
/// (Atlas.ArchitectureTests/InterventionAiBoundaryTests.cs). Atlas.Api has
/// no such restriction — it's the layer human review is supposed to
/// happen through.
/// </summary>
public static class InterventionsApi
{
    public static void MapInterventionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/interventions");

        group.MapGet("/", async (IInterventionStore store, CancellationToken cancellationToken) =>
            Results.Ok(await store.ListAllAsync(cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, IInterventionStore store, CancellationToken cancellationToken) =>
        {
            var intervention = await store.FindByIdAsync(id, cancellationToken);
            return intervention is null ? Results.NotFound() : Results.Ok(intervention);
        });

        group.MapPost("/{id:guid}/approve", async (Guid id, ApproveRequest request, IInterventionStore store, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.ReviewedBy))
            {
                return Results.BadRequest("ReviewedBy must not be empty.");
            }

            return await TryReview(ct => store.ApproveAsync(id, request.ReviewedBy, ct), cancellationToken);
        });

        group.MapPost("/{id:guid}/reject", async (Guid id, RejectRequest request, IInterventionStore store, CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.ReviewedBy))
            {
                return Results.BadRequest("ReviewedBy must not be empty.");
            }

            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                return Results.BadRequest("Reason must not be empty.");
            }

            return await TryReview(ct => store.RejectAsync(id, request.ReviewedBy, request.Reason, ct), cancellationToken);
        });

        group.MapPost("/{id:guid}/apply", async (Guid id, IInterventionStore store, CancellationToken cancellationToken) =>
            await TryReview(ct => store.ApplyAsync(id, ct), cancellationToken));
    }

    /// <summary>
    /// Shared error mapping for the three review actions:
    /// <see cref="KeyNotFoundException"/> (unknown Id) → 404;
    /// <see cref="InvalidOperationException"/> (wrong-state transition,
    /// e.g. approving an already-applied intervention, or Apply finding no
    /// scenario currently running) and <see cref="ArgumentException"/>
    /// (Apply's action name no longer valid) → 400 — all client-actionable,
    /// none of them a server fault.
    /// </summary>
    private static async Task<IResult> TryReview(Func<CancellationToken, Task<Intervention>> action, CancellationToken cancellationToken)
    {
        try
        {
            return Results.Ok(await action(cancellationToken));
        }
        catch (KeyNotFoundException ex)
        {
            return Results.NotFound(ex.Message);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Results.BadRequest(ex.Message);
        }
    }
}

public sealed record ApproveRequest(string ReviewedBy);

public sealed record RejectRequest(string ReviewedBy, string Reason);
