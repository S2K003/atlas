using Atlas.Modules.Incidents.ResilienceLab;

namespace Atlas.UnitTests;

public class ResilienceFaultInjectorTests
{
    [Fact]
    public void Defaults_to_no_fault()
    {
        var injector = new ResilienceFaultInjector();

        Assert.Equal(ResilienceFaultMode.None, injector.Mode);
        Assert.False(injector.ShouldFailThisCall());
    }

    [Fact]
    public void ShouldFailThisCall_is_always_true_at_failure_rate_1_in_Exception_mode()
    {
        var injector = new ResilienceFaultInjector();
        injector.Configure(ResilienceFaultMode.Exception, failureRate: 1.0, TimeSpan.Zero);

        for (var i = 0; i < 20; i++)
        {
            Assert.True(injector.ShouldFailThisCall());
        }
    }

    [Fact]
    public void ShouldFailThisCall_is_always_false_at_failure_rate_0()
    {
        var injector = new ResilienceFaultInjector();
        injector.Configure(ResilienceFaultMode.Exception, failureRate: 0.0, TimeSpan.Zero);

        for (var i = 0; i < 20; i++)
        {
            Assert.False(injector.ShouldFailThisCall());
        }
    }

    [Fact]
    public void ShouldFailThisCall_is_always_false_outside_Exception_mode_regardless_of_rate()
    {
        var injector = new ResilienceFaultInjector();
        injector.Configure(ResilienceFaultMode.Timeout, failureRate: 1.0, TimeSpan.Zero);

        Assert.False(injector.ShouldFailThisCall());
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    public void Configure_rejects_an_out_of_range_failure_rate(double invalidRate)
    {
        var injector = new ResilienceFaultInjector();

        Assert.Throws<ArgumentOutOfRangeException>(() => injector.Configure(ResilienceFaultMode.Exception, invalidRate, TimeSpan.Zero));
    }

    [Fact]
    public void Configure_rejects_negative_latency()
    {
        var injector = new ResilienceFaultInjector();

        Assert.Throws<ArgumentOutOfRangeException>(() => injector.Configure(ResilienceFaultMode.None, 0.5, TimeSpan.FromSeconds(-1)));
    }

    [Fact]
    public void Configure_is_reflected_by_subsequent_reads()
    {
        var injector = new ResilienceFaultInjector();

        injector.Configure(ResilienceFaultMode.Latency, 0.3, TimeSpan.FromMilliseconds(500));

        Assert.Equal(ResilienceFaultMode.Latency, injector.Mode);
        Assert.Equal(0.3, injector.FailureRate);
        Assert.Equal(TimeSpan.FromMilliseconds(500), injector.Latency);
    }
}
