using Atlas.Modules.Simulation;

namespace Atlas.UnitTests;

public class DeterministicRandomTests
{
    [Fact]
    public void The_same_seed_produces_the_same_sequence()
    {
        var a = new DeterministicRandom(seed: 42);
        var b = new DeterministicRandom(seed: 42);

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(a.Next(0, 1000), b.Next(0, 1000));
        }

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(a.NextDouble(), b.NextDouble());
        }

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(a.NextGuid(), b.NextGuid());
        }
    }

    [Fact]
    public void Different_seeds_produce_different_sequences()
    {
        var a = new DeterministicRandom(seed: 1);
        var b = new DeterministicRandom(seed: 2);

        var aValues = Enumerable.Range(0, 10).Select(_ => a.Next(0, int.MaxValue)).ToArray();
        var bValues = Enumerable.Range(0, 10).Select(_ => b.Next(0, int.MaxValue)).ToArray();

        Assert.NotEqual(aValues, bValues);
    }
}
