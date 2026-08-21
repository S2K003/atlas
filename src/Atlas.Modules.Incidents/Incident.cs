namespace Atlas.Modules.Incidents;

/// <summary>
/// docs/DOMAIN_SPEC.md "Incident Model", scoped to what Stage 5 actually
/// produces: Id, Title, Severity, Status, DetectedAt, ResolvedAt,
/// AffectedEntities. RootCause/Timeline/Interventions/Impact/LessonsLearned
/// aren't populated yet — they need capabilities (root-cause analysis,
/// the intervention workflow, knowledge capture) that later stages build.
/// A mutable class, not a record: unlike Scenario, an Incident has real
/// lifecycle (Detected -> ... -> Resolved), not just a data snapshot.
/// </summary>
public sealed class Incident
{
    public Incident(Guid id, string title, IncidentSeverity severity, IReadOnlyList<Guid> affectedEntities, DateTimeOffset detectedAt)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("Incident title must not be empty.", nameof(title));
        }

        Id = id;
        Title = title;
        Severity = severity;
        AffectedEntities = affectedEntities;
        DetectedAt = detectedAt;
        Status = IncidentStatus.Detected;
    }

    public Guid Id { get; }

    public string Title { get; }

    public IncidentSeverity Severity { get; }

    public IncidentStatus Status { get; private set; }

    public IReadOnlyList<Guid> AffectedEntities { get; }

    public DateTimeOffset DetectedAt { get; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    /// <summary>Idempotent — resolving an already-resolved incident is a no-op, not an error.</summary>
    public void Resolve(DateTimeOffset now)
    {
        if (Status == IncidentStatus.Resolved)
        {
            return;
        }

        Status = IncidentStatus.Resolved;
        ResolvedAt = now;
    }
}
