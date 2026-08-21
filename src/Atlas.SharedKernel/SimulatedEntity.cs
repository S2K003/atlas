namespace Atlas.SharedKernel;

/// <summary>
/// Shared plumbing for <see cref="ISimulatedEntity"/> implementations:
/// identity, the audit stamps, and — the part worth not duplicating in
/// every concrete entity type — validated state transitions via
/// <see cref="EntityStateTransitions"/>. What it deliberately does *not*
/// own is any domain-specific behavior (what a failure means for a
/// PowerPlant vs. a Hospital); that stays in the concrete type
/// (docs/ARCHITECTURE.md §5).
/// </summary>
public abstract class SimulatedEntity : ISimulatedEntity
{
    protected SimulatedEntity(Guid id, string type, string name, GeoLocation? location, CriticalityScore criticality, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new ArgumentException("Entity type must not be empty.", nameof(type));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Entity name must not be empty.", nameof(name));
        }

        Id = id;
        Type = type;
        Name = name;
        Location = location;
        Criticality = criticality;
        Status = EntityState.Healthy;
        Health = 1.0;
        CreatedAt = now;
        UpdatedAt = now;
        Version = 1;
    }

    public Guid Id { get; }

    public string Type { get; }

    public string Name { get; }

    public GeoLocation? Location { get; }

    public CriticalityScore Criticality { get; }

    public EntityState Status { get; private set; }

    public double Health { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int Version { get; private set; }

    /// <summary>
    /// Attempts the transition and throws <see cref="InvalidEntityStateTransitionException"/>
    /// if <see cref="EntityStateTransitions"/> rejects it — never silently
    /// clamps (docs/ARCHITECTURE.md §5). <paramref name="now"/> comes from
    /// <c>ISimulationClock</c>, never the system clock (ADR-003).
    /// </summary>
    protected void TransitionTo(EntityState newState, DateTimeOffset now)
    {
        if (!EntityStateTransitions.IsValid(Status, newState))
        {
            throw new InvalidEntityStateTransitionException(Status, newState);
        }

        Status = newState;
        Touch(now);
    }

    /// <summary>Sets the numeric health score. Validated the same way <see cref="CriticalityScore"/> is — 0-1, no silent clamping.</summary>
    protected void SetHealth(double health, DateTimeOffset now)
    {
        if (health is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(health), health, "Health must be between 0 and 1.");
        }

        Health = health;
        Touch(now);
    }

    private void Touch(DateTimeOffset now)
    {
        UpdatedAt = now;
        Version++;
    }

    /// <summary>
    /// A shallow field-for-field copy via <see cref="object.MemberwiseClone"/>
    /// — correct as a *deep* copy here because every field on every
    /// concrete entity type so far (this class's own state plus each
    /// subtype's, e.g. <c>PowerPlant.CurrentGenerationMegaWatts</c> or
    /// <c>PowerGrid</c>/<c>Hospital</c>'s private <c>_hasPower</c>) is
    /// either immutable or a value type. <c>MemberwiseClone</c> operates
    /// on the object's actual runtime type, not just what this base class
    /// declares, so no concrete entity type needs to override this — a
    /// future entity type with a reference-typed *mutable* field would be
    /// the one exception, and would need to override <see cref="Clone"/>
    /// to deep-copy that field specifically.
    /// </summary>
    public virtual ISimulatedEntity Clone() => (SimulatedEntity)MemberwiseClone();
}
