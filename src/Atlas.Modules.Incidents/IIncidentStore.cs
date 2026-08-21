namespace Atlas.Modules.Incidents;

/// <summary>
/// The module's public facade (docs/ARCHITECTURE.md §6). In-memory only
/// for Stage 5 (see <see cref="InMemoryIncidentStore"/>'s doc comment for
/// why) — not the EF-backed pattern Modules.Scenarios uses, deliberately:
/// ROADMAP.md's Stage 5 checklist asks for detection, not durable
/// incident storage, and that's a better-motivated addition once a
/// stage actually needs history (e.g. Stage 6's incident timeline).
/// </summary>
public interface IIncidentStore
{
    public void Add(Incident incident);

    public void Resolve(Guid incidentId, DateTimeOffset now);

    public Incident? FindById(Guid id);

    public IReadOnlyList<Incident> ListAll();
}
