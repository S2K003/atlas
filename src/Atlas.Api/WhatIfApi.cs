using Atlas.Modules.Simulation;

namespace Atlas.Api;

/// <summary>
/// Stage 8's what-if comparison surface (ADR-010) — clone the currently
/// running world, apply each branch's hypothetical intervention, tick
/// every branch forward independently, and return them side by side.
/// Like Stage 7's replay, this gets a dashboard page from day one
/// (<c>Atlas.Web</c>'s <c>/what-if</c>) — there's no meaningful
/// curl-only version of an inherently comparative, exploratory feature.
/// </summary>
public static class WhatIfApi
{
    private const int MaxTickCount = 500; // generous relative to any scenario run this app has actually produced (Stage 7's cascade run settled well under 100 ticks) — a cap, not a real expectation, so a client can't make one request tick a branch forward indefinitely.

    public static void MapWhatIfEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/what-if");

        group.MapPost("/compare", (WhatIfCompareRequest request, ActiveSimulation activeSimulation, IWhatIfService whatIfService) =>
        {
            var source = activeSimulation.CurrentWorld;
            if (source is null)
            {
                return Results.BadRequest("No scenario is currently running — start one first (POST /api/scenarios/{id}/run).");
            }

            if (request.Branches.Count == 0)
            {
                return Results.BadRequest("At least one branch is required.");
            }

            if (request.TickCount is <= 0 or > MaxTickCount)
            {
                return Results.BadRequest($"TickCount must be between 1 and {MaxTickCount}.");
            }

            if (request.Branches.Any(branch => string.IsNullOrWhiteSpace(branch.Label)))
            {
                return Results.BadRequest("Every branch needs a non-empty Label.");
            }

            try
            {
                var result = whatIfService.Compare(source, request.Branches, request.TickCount);
                return Results.Ok(result);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
            {
                // ArgumentException: an unrecognized action name (Compare's
                // string overload parses it). InvalidOperationException /
                // NotSupportedException: SimulationWorld.ApplyScheduledEvent
                // rejecting an unknown TargetEntityName or an entity type
                // that doesn't support scheduled actions yet (only
                // PowerPlant does, today). Either way, a client input
                // problem, not a server fault.
                return Results.BadRequest(ex.Message);
            }
        });
    }
}

/// <summary>
/// The wire contract for a compare request. Reuses <see cref="WhatIfBranchRequest"/>
/// (Modules.Simulation's string-typed action shape — see its doc comment)
/// instead of a locally-duplicated record, now that both this endpoint and
/// Modules.AI's tools (Stage 10) need the same "action as a string" shape.
/// </summary>
public sealed record WhatIfCompareRequest(IReadOnlyList<WhatIfBranchRequest> Branches, int TickCount);
