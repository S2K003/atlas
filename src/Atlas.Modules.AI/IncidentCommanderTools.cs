using System.ComponentModel;
using Atlas.Modules.Incidents;
using Atlas.Modules.Interventions;
using Atlas.Modules.Simulation;
using Atlas.SharedKernel;
using Atlas.SharedKernel.RealTime;

namespace Atlas.Modules.AI;

/// <summary>
/// docs/ARCHITECTURE.md §10's typed tool set, as plain instance methods —
/// <see cref="IncidentCommanderService"/> wraps each one with
/// <c>AIFunctionFactory.Create</c> to hand the model a callable tool.
/// Kept as ordinary methods (not the AIFunction objects themselves) so
/// they're trivially unit-testable without a chat client involved at all:
/// call <c>InspectEntity("PowerPlant-1")</c> directly in a test and assert
/// on the DTO, same as any other service method.
///
/// Every method here reads. None can create, approve, reject, or apply an
/// <see cref="Intervention"/> — the constructor takes
/// <see cref="IInterventionProposer"/> (propose-only), never
/// <see cref="IInterventionStore"/>, and
/// Atlas.ArchitectureTests/InterventionAiBoundaryTests.cs fails the build
/// if that ever changes. This is ADR-007's human-in-the-loop guarantee,
/// enforced structurally rather than by convention.
/// </summary>
public sealed class IncidentCommanderTools(
    ActiveSimulation activeSimulation,
    IIncidentStore incidentStore,
    IReplayService replayService,
    IWhatIfService whatIfService,
    ICommandCenterNotificationCounter notificationCounter,
    IInterventionProposer interventionProposer)
{
    private const int DefaultRecentEventCount = 20;

    [Description("List every simulated entity currently in the world, with its type, status, and health. Call this first when you don't already know an entity's exact name — InspectEntity and GetDependencyGraph both require one.")]
    public IReadOnlyList<EntitySnapshotDto> ListEntities()
        => [.. CurrentWorldOrThrow().Entities.Select(EntitySnapshotDto.FromEntity).OrderBy(e => e.Name, StringComparer.Ordinal)];

    [Description("Look up one simulated entity by name and return its current type, status, health, and last-updated time.")]
    public EntitySnapshotDto InspectEntity(
        [Description("The entity's Name, e.g. 'PowerPlant-1'. Case-sensitive, must match exactly.")] string entityName)
        => EntitySnapshotDto.FromEntity(FindEntity(entityName));

    [Description("Get one entity's direct upstream dependencies (what it needs to keep working) and direct downstream dependents (what breaks if it fails), plus whether it's a single point of failure for anything.")]
    public DependencyGraphSummary GetDependencyGraph(
        [Description("The entity's Name, e.g. 'PowerPlant-1'.")] string entityName)
    {
        var world = CurrentWorldOrThrow();
        var entity = FindEntity(entityName);
        var namesById = world.Entities.ToDictionary(e => e.Id, e => e.Name);

        var dependsOn = world.DependencyGraph.GetDirectDependencies(entity.Id)
            .Select(id => namesById.GetValueOrDefault(id, id.ToString())).ToList();
        var dependents = world.DependencyGraph.GetDirectDependents(entity.Id)
            .Select(id => namesById.GetValueOrDefault(id, id.ToString())).ToList();
        var isSpof = world.DependencyGraph.FindSinglePointsOfFailure().Contains(entity.Id);

        return new DependencyGraphSummary(entity.Name, dependsOn, dependents, isSpof);
    }

    [Description("Get one incident's summary plus the most recent events logged for the active simulation run, for surrounding context around when it fired.")]
    public async Task<IncidentTimelineResult> GetIncidentTimeline(
        [Description("The incident's Id, from GetMetrics/FindHistoricalIncidents or the incident that prompted this analysis.")] Guid incidentId,
        CancellationToken cancellationToken = default)
    {
        var incident = incidentStore.FindById(incidentId)
            ?? throw new ArgumentException($"No incident found with Id '{incidentId}'.", nameof(incidentId));

        var world = CurrentWorldOrThrow();
        var events = await replayService.GetRecentEventsAsync(world.RunId, DefaultRecentEventCount, cancellationToken).ConfigureAwait(false);

        return new IncidentTimelineResult(
            incident.Id, incident.Title, incident.Severity.ToString(), incident.Status.ToString(),
            incident.DetectedAt, incident.ResolvedAt, events);
    }

    [Description("Get the most recently logged events for the active simulation run, oldest first.")]
    public async Task<IReadOnlyList<RecentEventSummary>> GetRecentEvents(
        [Description("How many recent events to return. Default 20.")] int count = DefaultRecentEventCount,
        CancellationToken cancellationToken = default)
    {
        var world = CurrentWorldOrThrow();
        return await replayService.GetRecentEventsAsync(world.RunId, count, cancellationToken).ConfigureAwait(false);
    }

    [Description("Get a snapshot of current operational metrics: open incident count, total incidents detected this run, and Command Center notifications published.")]
    public MetricsSnapshot GetMetrics()
    {
        var incidents = incidentStore.ListAll();
        var openCount = incidents.Count(i => i.Status != IncidentStatus.Resolved);
        return new MetricsSnapshot(openCount, incidents.Count, notificationCounter.PublishedCount);
    }

    [Description("Project the current world forward a number of ticks with no interventions applied, and return where every entity ends up. Use this to see where things are headed if nobody acts.")]
    public Task<WhatIfBranchSummary> RunSimulation(
        [Description("How many ticks to simulate forward. One tick is roughly one second of simulated time.")] int tickCount)
        => Task.FromResult(CompareBranches([new WhatIfBranchRequest("Projected", [])], tickCount).Single());

    [Description("Run several named hypothetical branches forward from the current world state in parallel (each starting from the same point) and compare where each one ends up. Include a branch with no interventions as a baseline for a fair comparison.")]
    public Task<IReadOnlyList<WhatIfBranchSummary>> CompareSimulations(
        [Description("The branches to compare, each with a label and zero or more interventions to apply before ticking.")] IReadOnlyList<WhatIfBranchRequest> branches,
        [Description("How many ticks to simulate forward for every branch.")] int tickCount)
        => Task.FromResult(CompareBranches(branches, tickCount));

    [Description("Search past incidents from this session, optionally filtered by the entity they affected and/or severity.")]
    public IReadOnlyList<IncidentSummary> FindHistoricalIncidents(
        [Description("Only return incidents that affected the entity with this Name. Omit to match any entity.")] string? entityName = null,
        [Description("Only return incidents at this severity: Informational, Low, Medium, High, or Critical. Omit to match any severity.")] string? severity = null)
    {
        var incidents = incidentStore.ListAll().AsEnumerable();

        if (!string.IsNullOrWhiteSpace(entityName))
        {
            var world = activeSimulation.CurrentWorld;
            var matchingId = world?.Entities.FirstOrDefault(e => string.Equals(e.Name, entityName, StringComparison.Ordinal))?.Id;
            incidents = matchingId is { } id
                ? incidents.Where(i => i.AffectedEntities.Contains(id))
                : [];
        }

        if (!string.IsNullOrWhiteSpace(severity))
        {
            if (!Enum.TryParse<IncidentSeverity>(severity, ignoreCase: true, out var parsedSeverity))
            {
                throw new ArgumentException($"Unknown severity '{severity}'. Valid values: {string.Join(", ", Enum.GetNames<IncidentSeverity>())}.", nameof(severity));
            }

            incidents = incidents.Where(i => i.Severity == parsedSeverity);
        }

        return [.. incidents
            .OrderByDescending(i => i.DetectedAt)
            .Select(i => new IncidentSummary(i.Id, i.Title, i.Severity.ToString(), i.Status.ToString(), i.DetectedAt, i.ResolvedAt))];
    }

    [Description("Compare doing nothing against applying one hypothetical intervention, ticked forward the same number of steps, so you can see the intervention's effect before proposing it.")]
    public Task<IReadOnlyList<WhatIfBranchSummary>> EvaluateIntervention(
        [Description("The entity's Name to act on, e.g. 'PowerPlant-1'.")] string targetEntityName,
        [Description("The action to apply, e.g. 'BeginRecovery' or 'CompleteRecovery'.")] string action,
        [Description("How many seconds after the branch starts to apply the action.")] int relativeDelaySeconds,
        [Description("How many ticks to simulate forward for both branches.")] int tickCount)
    {
        WhatIfBranchRequest[] branches =
        [
            new WhatIfBranchRequest("Do Nothing", []),
            new WhatIfBranchRequest(
                $"{action} {targetEntityName}",
                [new WhatIfInterventionRequest(targetEntityName, action, TimeSpan.FromSeconds(relativeDelaySeconds))]),
        ];

        return Task.FromResult(CompareBranches(branches, tickCount));
    }

    [Description("Propose an intervention for a human reviewer to approve, reject, or apply. This only creates a proposal — it never takes effect on its own; a human must approve it separately.")]
    public Task<ProposedInterventionResult> ProposeIntervention(
        [Description("A short human-readable title for the proposal.")] string title,
        [Description("A fuller explanation of what this intervention does and why.")] string description,
        [Description("The entity's Name to act on, e.g. 'PowerPlant-1'.")] string targetEntityName,
        [Description("The action to apply, e.g. 'BeginRecovery' or 'CompleteRecovery'.")] string action,
        [Description("How many seconds after approval to apply the action.")] int relativeDelaySeconds,
        [Description("Why this intervention is recommended — the reasoning a human reviewer should see.")] string rationale,
        [Description("The incident this proposal responds to, if any.")] Guid? incidentId = null,
        CancellationToken cancellationToken = default)
        => ProposeInterventionCore(title, description, targetEntityName, action, relativeDelaySeconds, rationale, incidentId, cancellationToken);

    private async Task<ProposedInterventionResult> ProposeInterventionCore(
        string title, string description, string targetEntityName, string action, int relativeDelaySeconds,
        string rationale, Guid? incidentId, CancellationToken cancellationToken)
    {
        var proposal = new ProposedIntervention(
            title, description, targetEntityName, action,
            TimeSpan.FromSeconds(relativeDelaySeconds), rationale, ProposedBy: "AI Incident Commander", incidentId);

        var intervention = await interventionProposer.ProposeAsync(proposal, cancellationToken).ConfigureAwait(false);
        return new ProposedInterventionResult(intervention.Id, intervention.Status.ToString());
    }

    private IReadOnlyList<WhatIfBranchSummary> CompareBranches(IReadOnlyList<WhatIfBranchRequest> branches, int tickCount)
    {
        var world = CurrentWorldOrThrow();
        var result = whatIfService.Compare(world, branches, tickCount);

        return [.. result.Branches.Select(branch => new WhatIfBranchSummary(
            branch.Label,
            branch.Frames.Count,
            branch.Frames.Count > 0 ? branch.Frames[^1].Entities : []))];
    }

    private ISimulatedEntity FindEntity(string entityName)
    {
        var world = CurrentWorldOrThrow();
        return world.Entities.FirstOrDefault(e => string.Equals(e.Name, entityName, StringComparison.Ordinal))
            ?? throw new ArgumentException($"No entity found with Name '{entityName}'.", nameof(entityName));
    }

    private SimulationWorld CurrentWorldOrThrow() =>
        activeSimulation.CurrentWorld
            ?? throw new InvalidOperationException("No scenario is currently running — start one first.");
}
