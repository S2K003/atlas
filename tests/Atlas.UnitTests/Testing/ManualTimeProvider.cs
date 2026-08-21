namespace Atlas.UnitTests.Testing;

/// <summary>
/// A <see cref="TimeProvider"/> advanced only by explicit calls, never by
/// wall-clock time. Lets clock/determinism tests be exact and instant —
/// no <c>Task.Delay</c>, no timing-dependent flakiness (ADR-003's stated
/// consequence: "tests inject a controllable clock and step it
/// deterministically").
/// </summary>
internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
