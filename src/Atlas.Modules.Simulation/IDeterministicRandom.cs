namespace Atlas.Modules.Simulation;

/// <summary>
/// The only source of randomness allowed inside the simulation core
/// (ADR-009) — no <see cref="Random.Shared"/>, no <see cref="Guid.NewGuid"/>
/// for anything simulation-generated, including event IDs. Two runs
/// constructed with the same seed must produce identical output from this
/// interface, in the same call order, every time.
/// </summary>
public interface IDeterministicRandom
{
    public int Seed { get; }

    public int Next(int minInclusive, int maxExclusive);

    public double NextDouble();

    /// <summary>A deterministic GUID, for anything simulation code needs an identifier for (e.g. <c>EventEnvelope.EventId</c>) — never <see cref="Guid.NewGuid"/>.</summary>
    public Guid NextGuid();

    /// <summary>
    /// An independent child PRNG whose future draws never overlap with or
    /// influence this instance's — Stage 8's branch cloning (ADR-010:
    /// "using a PRNG state forked from the parent (not shared) so
    /// branches don't observably influence each other's randomness").
    /// Still fully deterministic: <see cref="Fork"/> itself draws from
    /// this instance's own stream to derive the child's seed, so the same
    /// sequence of <see cref="Fork"/> calls against the same parent state
    /// always produces the same children, in the same order.
    /// </summary>
    public IDeterministicRandom Fork();
}
