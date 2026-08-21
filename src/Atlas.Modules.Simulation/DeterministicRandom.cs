namespace Atlas.Modules.Simulation;

/// <summary>Wraps a single seeded <see cref="System.Random"/> — see <see cref="IDeterministicRandom"/> for why nothing in the simulation core reaches for randomness any other way.</summary>
public sealed class DeterministicRandom(int seed) : IDeterministicRandom
{
    private readonly Random _random = new(seed);

    public int Seed { get; } = seed;

    public int Next(int minInclusive, int maxExclusive) => _random.Next(minInclusive, maxExclusive);

    public double NextDouble() => _random.NextDouble();

    public Guid NextGuid()
    {
        Span<byte> bytes = stackalloc byte[16];
        _random.NextBytes(bytes);
        return new Guid(bytes);
    }

    public IDeterministicRandom Fork() => new DeterministicRandom(_random.Next());
}
