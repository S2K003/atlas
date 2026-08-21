using Atlas.Api.Hubs;
using Atlas.SharedKernel.RealTime;

namespace Atlas.UnitTests;

/// <summary>
/// Stage 14's fix for the live event stream's "no events yet" gap
/// (docs/CHANGELOG.md — confirmed live on Render: a client reconnecting
/// to an already-running Atlas.Api never caught up). Covers the buffer's
/// own logic directly — no SignalR test double needed, same reasoning as
/// <see cref="SimulationEventBroadcastFactoryTests"/> keeping the
/// message-building logic separate from the hub's I/O.
/// </summary>
public class RecentEventBufferTests
{
    private static SimulationEventBroadcast Broadcast(string eventType) =>
        new(eventType, Guid.NewGuid(), DateTimeOffset.UtcNow, $"Message for {eventType}");

    [Fact]
    public void GetRecent_returns_newest_first()
    {
        var buffer = new RecentEventBuffer();
        var first = Broadcast("first");
        var second = Broadcast("second");

        buffer.Add(first);
        buffer.Add(second);

        var recent = buffer.GetRecent();

        Assert.Equal([second, first], recent);
    }

    [Fact]
    public void GetRecent_is_capped_at_20_and_drops_the_oldest()
    {
        var buffer = new RecentEventBuffer();
        var broadcasts = Enumerable.Range(0, 25).Select(i => Broadcast($"event-{i}")).ToArray();

        foreach (var broadcast in broadcasts)
        {
            buffer.Add(broadcast);
        }

        var recent = buffer.GetRecent();

        Assert.Equal(20, recent.Count);
        Assert.Equal(broadcasts[24], recent[0]); // newest survives
        Assert.DoesNotContain(broadcasts[0], recent); // oldest 5 were evicted
        Assert.DoesNotContain(broadcasts[4], recent);
        Assert.Contains(broadcasts[5], recent); // the 21st-oldest just barely survives
    }

    [Fact]
    public void GetRecent_on_an_empty_buffer_returns_empty()
    {
        var buffer = new RecentEventBuffer();

        Assert.Empty(buffer.GetRecent());
    }
}
