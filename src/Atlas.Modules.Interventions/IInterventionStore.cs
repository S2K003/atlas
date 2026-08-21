namespace Atlas.Modules.Interventions;

/// <summary>
/// The module's full public facade (docs/ARCHITECTURE.md §6) — everything
/// a human `IncidentCommander`+ can do through <c>Atlas.Api</c>'s REST
/// endpoints: review (approve/reject) and apply, in addition to the
/// propose-only surface <see cref="IInterventionProposer"/> exposes.
/// Deliberately never injected into <c>Atlas.Modules.AI</c> — see
/// <see cref="IInterventionProposer"/>'s doc comment for why that split
/// exists at all.
/// </summary>
public interface IInterventionStore : IInterventionProposer
{
    public Task<Intervention?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<Intervention>> ListAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Throws <see cref="KeyNotFoundException"/> if <paramref name="id"/> doesn't exist, or <see cref="InvalidOperationException"/> if it isn't <see cref="InterventionStatus.Proposed"/>.</summary>
    public Task<Intervention> ApproveAsync(Guid id, string reviewedBy, CancellationToken cancellationToken = default);

    /// <summary>Same failure modes as <see cref="ApproveAsync"/>.</summary>
    public Task<Intervention> RejectAsync(Guid id, string reviewedBy, string reason, CancellationToken cancellationToken = default);

    /// <summary>
    /// Applies the intervention's effect to the *live* running world
    /// (<c>Atlas.Modules.Simulation.ILiveInterventionApplier</c>) and
    /// marks it <see cref="InterventionStatus.Applied"/>. Throws
    /// <see cref="KeyNotFoundException"/> if <paramref name="id"/>
    /// doesn't exist, <see cref="InvalidOperationException"/> if it
    /// isn't <see cref="InterventionStatus.Approved"/> yet (or if no
    /// scenario is currently running), or <see cref="ArgumentException"/>
    /// if its stored action name isn't recognized.
    /// </summary>
    public Task<Intervention> ApplyAsync(Guid id, CancellationToken cancellationToken = default);
}
