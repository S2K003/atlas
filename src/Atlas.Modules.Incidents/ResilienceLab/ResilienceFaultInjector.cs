namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>
/// Registered singleton — one shared, live-updatable config every
/// <see cref="CommandCenterClient"/> call reads, regardless of which
/// (transient, per-message) consumer instance is handling it. The
/// randomness here is ops/demo tooling deciding whether *this*
/// simulated call fails, not simulated domain behavior — ADR-009's
/// deterministic-PRNG rule governs the simulation core
/// (<c>Atlas.Modules.Simulation</c>), not this.
/// </summary>
public sealed class ResilienceFaultInjector : IResilienceFaultInjector
{
    private readonly Lock _lock = new();
    private readonly Random _random = new();
    private ResilienceFaultMode _mode = ResilienceFaultMode.None;
    private double _failureRate = 1.0;
    private TimeSpan _latency = TimeSpan.Zero;

    public ResilienceFaultMode Mode
    {
        get { lock (_lock) { return _mode; } }
    }

    public double FailureRate
    {
        get { lock (_lock) { return _failureRate; } }
    }

    public TimeSpan Latency
    {
        get { lock (_lock) { return _latency; } }
    }

    public void Configure(ResilienceFaultMode mode, double failureRate, TimeSpan latency)
    {
        if (failureRate is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(failureRate), failureRate, "Failure rate must be between 0 and 1.");
        }

        if (latency < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(latency), latency, "Latency must not be negative.");
        }

        lock (_lock)
        {
            _mode = mode;
            _failureRate = failureRate;
            _latency = latency;
        }
    }

    public bool ShouldFailThisCall()
    {
        lock (_lock)
        {
            return _mode == ResilienceFaultMode.Exception && _random.NextDouble() < _failureRate;
        }
    }
}
