namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>The controllable knob behind Stage 9's failure injection — set via <c>POST /api/resilience/fault</c>, read by <see cref="CommandCenterClient"/> on every simulated call.</summary>
public interface IResilienceFaultInjector
{
    public ResilienceFaultMode Mode { get; }

    public double FailureRate { get; }

    public TimeSpan Latency { get; }

    public void Configure(ResilienceFaultMode mode, double failureRate, TimeSpan latency);

    /// <summary>A probabilistic decision for <see cref="ResilienceFaultMode.Exception"/> — true with probability <see cref="FailureRate"/>, false always otherwise.</summary>
    public bool ShouldFailThisCall();
}
