namespace Atlas.SharedKernel;

/// <summary>
/// The common shape every simulated entity exposes for cross-cutting code
/// (the dependency graph, dashboards, incident detection, the AI module's
/// tools) to consume polymorphically — docs/ARCHITECTURE.md §5. This is a
/// shared value *contract*, not a base class every entity inherits
/// business logic from: concrete types like PowerPlant own their domain
/// behavior; only the mechanical bits (identity, state, version/audit
/// stamps) are common enough to share, and even those are opt-in via
/// <see cref="SimulatedEntity"/>, not mandatory.
/// </summary>
public interface ISimulatedEntity
{
    public Guid Id { get; }

    /// <summary>Discriminator such as "PowerPlant" or "Hospital" — stable, used in events/read-models, not the CLR type name.</summary>
    public string Type { get; }

    public string Name { get; }

    public GeoLocation? Location { get; }

    public EntityState Status { get; }

    /// <summary>0-1 numeric health, complementing the categorical <see cref="Status"/> (docs/DOMAIN_SPEC.md).</summary>
    public double Health { get; }

    /// <summary>How much this entity's failure matters (docs/DOMAIN_SPEC.md "Criticality") — feeds incident severity computation (Stage 5) and, later, intervention prioritization.</summary>
    public CriticalityScore Criticality { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; }

    /// <summary>Bumped on every state-changing operation — optimistic-concurrency / change-tracking hook for later stages.</summary>
    public int Version { get; }

    /// <summary>
    /// An independent copy of this entity's exact current state — Stage
    /// 8's branch cloning (ADR-010). The clone keeps the same
    /// <see cref="Id"/> (it represents the same entity, in a different
    /// hypothetical branch, not a new one) but nothing about mutating it
    /// afterward affects the original.
    /// </summary>
    public ISimulatedEntity Clone();
}
