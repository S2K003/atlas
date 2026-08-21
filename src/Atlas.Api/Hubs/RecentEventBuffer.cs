using Atlas.SharedKernel.RealTime;

namespace Atlas.Api.Hubs;

/// <summary>
/// A small rolling window of the most recently broadcast
/// <see cref="SimulationEventBroadcast"/>s — Stage 14's fix for the same
/// "dashboard looks empty until something new happens" gap Stage 6 fixed
/// for entities (<see cref="WorldHub.GetSnapshot"/>), but for the live
/// event stream instead. A newly-connected (or reconnected — e.g. after
/// a hosting platform recycles the process, confirmed live on Render)
/// client can now ask for recent history instead of starting from
/// nothing and watching it stay empty until the next tick happens to
/// produce a broadcastable event.
///
/// Deliberately in-memory only, not backed by the durable event log
/// (<c>Atlas.Modules.Simulation.Infrastructure.EventLogEntry</c>): that
/// would mean a database round-trip and re-deserializing a JSON payload
/// back into a concrete domain event just to rebuild exactly what this
/// class already holds in memory for free, since <see cref="WorldHubBroadcastHandler"/>
/// builds the same <see cref="SimulationEventBroadcast"/> shape anyway.
/// The tradeoff: this resets on every Atlas.Api restart, same as the
/// live push stream itself already did before this fix — it only helps
/// a client that (re)connects to an already-running process, not one
/// connecting to a freshly-started one (which has nothing to backfill
/// from yet regardless).
/// </summary>
public sealed class RecentEventBuffer
{
    private const int Capacity = 20;
    private readonly Lock _lock = new();
    private readonly LinkedList<SimulationEventBroadcast> _events = new();

    /// <summary>Newest first — matches how <c>Atlas.Web</c>'s own live-push accumulation (<c>Home.razor</c>'s <c>_recentEvents.AddFirst</c>) already orders things, so seeding from this and continuing to receive live pushes never has to reconcile two different orderings.</summary>
    public void Add(SimulationEventBroadcast broadcast)
    {
        lock (_lock)
        {
            _events.AddFirst(broadcast);
            while (_events.Count > Capacity)
            {
                _events.RemoveLast();
            }
        }
    }

    public IReadOnlyList<SimulationEventBroadcast> GetRecent()
    {
        lock (_lock)
        {
            return [.. _events];
        }
    }
}
