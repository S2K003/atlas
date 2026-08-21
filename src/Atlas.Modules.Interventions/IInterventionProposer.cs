namespace Atlas.Modules.Interventions;

/// <summary>
/// ADR-007's structural human-in-the-loop guarantee, at the type level:
/// this is the *only* interface <c>Atlas.Modules.AI</c> is allowed to
/// depend on. It has exactly one method, and that method can only ever
/// create an <see cref="Intervention"/> in <see cref="InterventionStatus.Proposed"/>
/// state — there is no way to reach <see cref="IInterventionStore"/>'s
/// approve/reject/apply surface through it. Enforced by
/// <c>Atlas.ArchitectureTests</c>, not just by which interface happens
/// to get injected — see that test's doc comment.
/// </summary>
public interface IInterventionProposer
{
    public Task<Intervention> ProposeAsync(ProposedIntervention proposal, CancellationToken cancellationToken = default);
}
