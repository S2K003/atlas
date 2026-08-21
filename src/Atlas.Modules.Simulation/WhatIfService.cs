using Atlas.Modules.Scenarios;
using Atlas.SharedKernel.RealTime;

namespace Atlas.Modules.Simulation;

/// <summary>The module's public facade for Stage 8's what-if comparisons (docs/ARCHITECTURE.md §6) — what <c>Atlas.Api</c>'s what-if endpoint calls.</summary>
public interface IWhatIfService
{
    /// <summary>
    /// Clones <paramref name="source"/> once per <paramref name="branches"/>
    /// entry, applies that branch's interventions, ticks each one forward
    /// <paramref name="tickCount"/> times independently, and returns every
    /// branch's per-tick outcome side by side.
    /// </summary>
    public WhatIfComparisonResult Compare(SimulationWorld source, IReadOnlyList<WhatIfBranchSpec> branches, int tickCount);

    /// <summary>
    /// String-action overload — see <see cref="WhatIfBranchRequest"/>'s
    /// doc comment for why this exists alongside the enum-typed one.
    /// Throws <see cref="ArgumentException"/> for an unrecognized action
    /// name, same as <see cref="ILiveInterventionApplier.Apply"/>.
    /// </summary>
    public WhatIfComparisonResult Compare(SimulationWorld source, IReadOnlyList<WhatIfBranchRequest> branches, int tickCount);
}

/// <summary>
/// Stage 8's what-if engine (ADR-010) — clone <paramref name="source"/>,
/// apply a hypothetical intervention, tick the clone forward, compare.
/// Stateless (no fields) by design: every branch's outcome depends only
/// on its own inputs, nothing this service remembers between calls.
///
/// A branch's events are computed but never published through
/// <see cref="Atlas.SharedKernel.IDomainEventPublisher"/> — deliberately.
/// They're hypothetical; publishing them would durably log them into
/// Stage 7's event log (as if they really happened), broadcast them over
/// SignalR to the live dashboard, and feed Modules.Incidents' detector
/// (which has no notion of "this was just a what-if"). A branch's
/// <see cref="ReplayFrame"/>s come directly from each entity's live state
/// after each tick instead — the same mechanism the live dashboard's
/// <c>WorldHub.GetSnapshot</c> uses, just read from an isolated clone
/// instead of <c>ActiveSimulation.CurrentWorld</c>. Incident detection
/// inside a branch is a reasonable future addition (a throwaway,
/// branch-scoped detector instance) once something actually needs it —
/// not built here since nothing does yet.
/// </summary>
public sealed class WhatIfService : IWhatIfService
{
    // Matches SimulationTickService.HostTickInterval so "N ticks" means
    // the same amount of simulated time in a branch as it does live.
    private static readonly TimeSpan StepPerTick = TimeSpan.FromSeconds(1);

    public WhatIfComparisonResult Compare(SimulationWorld source, IReadOnlyList<WhatIfBranchSpec> branches, int tickCount)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(branches);

        if (branches.Count == 0)
        {
            throw new ArgumentException("At least one branch is required.", nameof(branches));
        }

        if (tickCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tickCount), tickCount, "Tick count must be positive.");
        }

        return new WhatIfComparisonResult([.. branches.Select(spec => RunBranch(source, spec, tickCount))]);
    }

    public WhatIfComparisonResult Compare(SimulationWorld source, IReadOnlyList<WhatIfBranchRequest> branches, int tickCount)
    {
        ArgumentNullException.ThrowIfNull(branches);

        var specs = branches.Select(branch => new WhatIfBranchSpec(
            branch.Label,
            [.. branch.Interventions.Select(ToWhatIfIntervention)])).ToList();

        return Compare(source, specs, tickCount);
    }

    private static WhatIfIntervention ToWhatIfIntervention(WhatIfInterventionRequest request)
    {
        if (!Enum.TryParse<ScheduledEventAction>(request.Action, ignoreCase: true, out var action))
        {
            throw new ArgumentException($"Unknown intervention action '{request.Action}'. Valid values: {string.Join(", ", Enum.GetNames<ScheduledEventAction>())}.", nameof(request));
        }

        return new WhatIfIntervention(request.TargetEntityName, action, request.RelativeDelay);
    }

    private static WhatIfBranchResult RunBranch(SimulationWorld source, WhatIfBranchSpec spec, int tickCount)
    {
        var clock = new FixedStepSimulationClock(source.Clock.UtcNow, StepPerTick);
        var branch = source.Clone(clock);

        foreach (var intervention in spec.Interventions)
        {
            branch.ApplyIntervention(intervention.TargetEntityName, intervention.Action, intervention.RelativeDelay);
        }

        var frames = new List<ReplayFrame>(tickCount);
        for (var tick = 1; tick <= tickCount; tick++)
        {
            branch.Tick();

            var entities = branch.Entities
                .Select(EntitySnapshotDto.FromEntity)
                .OrderBy(entity => entity.Name, StringComparer.Ordinal)
                .ToList();
            frames.Add(new ReplayFrame(tick, branch.Clock.UtcNow, entities, []));
        }

        return new WhatIfBranchResult(spec.Label, frames);
    }
}
