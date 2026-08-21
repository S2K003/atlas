using Atlas.Modules.Simulation;

namespace Atlas.Modules.Interventions;

/// <summary>
/// In-memory, not EF-persisted — same "this stage's ask is the
/// lifecycle/workflow, not durable history" reasoning
/// <c>Atlas.Modules.Incidents.InMemoryIncidentStore</c> already used in
/// Stage 5. Durable storage (and a real audit trail — interventions are
/// exactly the kind of action Stage 13's audit logging will want) is a
/// better-motivated addition once a stage actually needs it.
///
/// <see cref="TimeProvider"/>, not <see cref="DateTimeOffset.UtcNow"/>
/// directly, for the same testability reason every other timestamped
/// write path in this app uses it (e.g. <c>EventLogHandler</c>'s
/// <c>RecordedAt</c>) — this is real-world/wall-clock bookkeeping, not
/// simulated time, so <c>ISimulationClock</c> doesn't apply here.
/// </summary>
public sealed class InMemoryInterventionStore(ILiveInterventionApplier applier, TimeProvider timeProvider) : IInterventionStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Intervention> _interventions = [];

    public Task<Intervention> ProposeAsync(ProposedIntervention proposal, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(proposal);

        var intervention = new Intervention(Guid.NewGuid(), proposal, timeProvider.GetUtcNow());

        lock (_lock)
        {
            _interventions[intervention.Id] = intervention;
        }

        return Task.FromResult(intervention);
    }

    public Task<Intervention?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return Task.FromResult(_interventions.GetValueOrDefault(id));
        }
    }

    public Task<IReadOnlyList<Intervention>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        lock (_lock)
        {
            return Task.FromResult<IReadOnlyList<Intervention>>([.. _interventions.Values.OrderByDescending(i => i.ProposedAt)]);
        }
    }

    public Task<Intervention> ApproveAsync(Guid id, string reviewedBy, CancellationToken cancellationToken = default)
    {
        var intervention = GetOrThrow(id);
        intervention.Approve(reviewedBy, timeProvider.GetUtcNow());
        return Task.FromResult(intervention);
    }

    public Task<Intervention> RejectAsync(Guid id, string reviewedBy, string reason, CancellationToken cancellationToken = default)
    {
        var intervention = GetOrThrow(id);
        intervention.Reject(reviewedBy, reason, timeProvider.GetUtcNow());
        return Task.FromResult(intervention);
    }

    public Task<Intervention> ApplyAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var intervention = GetOrThrow(id);

        // Mutates the live world *before* marking Applied — if this
        // throws (no scenario running, unknown action), the intervention
        // stays Approved rather than being falsely marked Applied.
        applier.Apply(intervention.TargetEntityName, intervention.Action, intervention.RelativeDelay);
        intervention.MarkApplied(timeProvider.GetUtcNow());

        return Task.FromResult(intervention);
    }

    private Intervention GetOrThrow(Guid id)
    {
        lock (_lock)
        {
            return _interventions.TryGetValue(id, out var intervention)
                ? intervention
                : throw new KeyNotFoundException($"No intervention with Id '{id}'.");
        }
    }
}
