namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>
/// A live, readable counterpart to <see cref="ResilienceLabTelemetry"/>'s
/// OTel instruments — <see cref="System.Diagnostics.Metrics.Counter{T}"/>
/// is write-only from the app's own perspective (its aggregated value is
/// only readable through the OTel export pipeline, e.g. the Aspire
/// dashboard), which doesn't help a REST status endpoint that wants "how
/// many duplicates has this process skipped so far" right now. Registered
/// singleton, updated alongside (not instead of) the OTel counters —
/// intentionally two call sites per event rather than one shared
/// abstraction; this project doesn't have a telemetry layer that reads
/// its own instruments back, and building one just for this would be
/// more machinery than a demo status endpoint needs.
/// </summary>
public sealed class ResilienceLabStatusTracker
{
    private long _notificationsPublished;
    private long _notificationsSucceeded;
    private long _duplicatesSkipped;
    private long _fallbacksTriggered;
    private long _circuitOpenedCount;
    private long _circuitClosedCount;
    private volatile string _circuitState = "Closed";

    public long NotificationsPublished => Interlocked.Read(ref _notificationsPublished);

    public long NotificationsSucceeded => Interlocked.Read(ref _notificationsSucceeded);

    public long DuplicatesSkipped => Interlocked.Read(ref _duplicatesSkipped);

    public long FallbacksTriggered => Interlocked.Read(ref _fallbacksTriggered);

    public long CircuitOpenedCount => Interlocked.Read(ref _circuitOpenedCount);

    public long CircuitClosedCount => Interlocked.Read(ref _circuitClosedCount);

    public string CircuitState => _circuitState;

    public void RecordNotificationPublished() => Interlocked.Increment(ref _notificationsPublished);

    public void RecordNotificationSucceeded() => Interlocked.Increment(ref _notificationsSucceeded);

    public void RecordDuplicateSkipped() => Interlocked.Increment(ref _duplicatesSkipped);

    public void RecordFallbackTriggered() => Interlocked.Increment(ref _fallbacksTriggered);

    public void RecordCircuitOpened()
    {
        Interlocked.Increment(ref _circuitOpenedCount);
        _circuitState = "Open";
    }

    public void RecordCircuitClosed()
    {
        Interlocked.Increment(ref _circuitClosedCount);
        _circuitState = "Closed";
    }
}
