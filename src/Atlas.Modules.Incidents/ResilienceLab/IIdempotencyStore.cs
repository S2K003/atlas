namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>
/// The idempotent-consumer pattern (ROADMAP.md's Stage 9 checklist) —
/// see <see cref="IdempotencyStore"/> for the implementation and its
/// honestly-stated limitation.
///
/// Three states, not a single processed/not-processed flag — caught live
/// (not by a unit test) the first time this ran against real fault
/// injection: marking a key "done" the moment processing *starts* means
/// a transient failure that MassTransit correctly retries gets its retry
/// wrongly treated as a duplicate and skipped, silently defeating retry
/// entirely. <see cref="TryBeginProcessing"/> / <see cref="MarkCompleted"/>
/// / <see cref="MarkFailed"/> track in-progress vs. completed separately
/// so a failed attempt clears the way for its own retry, while a
/// genuinely concurrent or later duplicate delivery is still blocked.
/// </summary>
public interface IIdempotencyStore
{
    /// <summary>True if the caller should proceed — false if this key is already in progress (a concurrent delivery) or completed (a true duplicate).</summary>
    public bool TryBeginProcessing(Guid key);

    /// <summary>Call after a successful attempt (including a degraded fallback — it still means "handled").</summary>
    public void MarkCompleted(Guid key);

    /// <summary>Call after a failed attempt — clears the in-progress mark so MassTransit's retry of the *same* delivery is allowed to actually retry.</summary>
    public void MarkFailed(Guid key);
}
