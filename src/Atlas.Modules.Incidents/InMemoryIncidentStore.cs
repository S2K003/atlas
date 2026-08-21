namespace Atlas.Modules.Incidents;

/// <summary>
/// In-memory, not EF-persisted — Stage 5's ask is detection, not
/// durability (see <see cref="IIncidentStore"/>'s doc comment). Lock-
/// guarded because <see cref="IncidentDetector"/> writes from the tick
/// loop's publish path while an API request could read concurrently.
/// </summary>
public sealed class InMemoryIncidentStore : IIncidentStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, Incident> _incidents = [];

    public void Add(Incident incident)
    {
        ArgumentNullException.ThrowIfNull(incident);

        lock (_lock)
        {
            _incidents[incident.Id] = incident;
        }
    }

    public void Resolve(Guid incidentId, DateTimeOffset now)
    {
        lock (_lock)
        {
            if (_incidents.TryGetValue(incidentId, out var incident))
            {
                incident.Resolve(now);
            }
        }
    }

    public Incident? FindById(Guid id)
    {
        lock (_lock)
        {
            return _incidents.GetValueOrDefault(id);
        }
    }

    public IReadOnlyList<Incident> ListAll()
    {
        lock (_lock)
        {
            return [.. _incidents.Values];
        }
    }
}
