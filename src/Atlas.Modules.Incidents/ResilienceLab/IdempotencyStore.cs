using System.Collections.Concurrent;

namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>
/// In-memory, not the DB-backed "inbox" table a production idempotent
/// consumer would use (the natural counterpart to the per-module outbox
/// table docs/ARCHITECTURE.md §7 already describes for reliable
/// publish) — a deliberate scope choice for the demo, not an oversight:
/// this doesn't survive an <c>Atlas.Api</c> restart, so a notification
/// already completed before a restart could be reprocessed after one.
/// Good enough to demonstrate the pattern (duplicate delivery *within* a
/// process lifetime is correctly caught, including distinguishing a
/// retry of a failed attempt from a true duplicate — see
/// <see cref="IIdempotencyStore"/>'s doc comment); a DB-backed inbox is
/// the obvious real-world upgrade once this stops being a lab.
/// </summary>
public sealed class IdempotencyStore : IIdempotencyStore
{
    // false = in progress, true = completed.
    private readonly ConcurrentDictionary<Guid, bool> _state = new();

    public bool TryBeginProcessing(Guid key) => _state.TryAdd(key, false);

    public void MarkCompleted(Guid key) => _state[key] = true;

    public void MarkFailed(Guid key) => _state.TryRemove(key, out _);
}
