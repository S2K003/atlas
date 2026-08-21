using Atlas.Modules.Incidents.ResilienceLab;

namespace Atlas.UnitTests;

public class IdempotencyStoreTests
{
    [Fact]
    public void TryBeginProcessing_returns_true_the_first_time_a_key_is_seen()
    {
        var store = new IdempotencyStore();

        Assert.True(store.TryBeginProcessing(Guid.NewGuid()));
    }

    [Fact]
    public void TryBeginProcessing_returns_false_while_a_key_is_still_in_progress()
    {
        var store = new IdempotencyStore();
        var key = Guid.NewGuid();

        Assert.True(store.TryBeginProcessing(key));
        // Not yet completed or failed — a concurrent/duplicate delivery
        // of the same key must be blocked.
        Assert.False(store.TryBeginProcessing(key));
    }

    [Fact]
    public void TryBeginProcessing_returns_false_for_a_key_already_completed()
    {
        var store = new IdempotencyStore();
        var key = Guid.NewGuid();

        store.TryBeginProcessing(key);
        store.MarkCompleted(key);

        Assert.False(store.TryBeginProcessing(key));
    }

    [Fact]
    public void MarkFailed_allows_a_retry_of_the_same_key_to_proceed()
    {
        // The bug this store's three-state design exists to prevent
        // (caught live, not by a unit test originally — see
        // IIdempotencyStore's doc comment): a failed attempt must not be
        // permanently treated as "already processed", or MassTransit's
        // own retry of that exact delivery gets silently skipped as a
        // duplicate, defeating retry entirely.
        var store = new IdempotencyStore();
        var key = Guid.NewGuid();

        Assert.True(store.TryBeginProcessing(key));
        store.MarkFailed(key);

        Assert.True(store.TryBeginProcessing(key)); // the "retry" is allowed through
    }

    [Fact]
    public void Different_keys_are_independent()
    {
        var store = new IdempotencyStore();

        Assert.True(store.TryBeginProcessing(Guid.NewGuid()));
        Assert.True(store.TryBeginProcessing(Guid.NewGuid()));
    }
}
