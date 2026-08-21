using Atlas.Modules.Simulation.Infrastructure;
using Atlas.SharedKernel.RealTime;

namespace Atlas.Modules.Simulation;

/// <summary>
/// Turns one run's ordered <see cref="EventLogEntry"/> rows into a
/// <see cref="ReplayTimeline"/> — "time navigation + state
/// reconstruction", ROADMAP.md Stage 7's third checklist item. Pure and
/// synchronous on purpose: all I/O (loading the rows) is
/// <see cref="ReplayService"/>'s job, so this class is unit-testable
/// against a plain, hand-built list of entries, no database involved.
///
/// Reconstructs by replaying the log forward exactly once, folding each
/// row into two running dictionaries (entities, incidents) and snapshotting
/// both whenever a <c>simulation.world.ticked</c> row is reached — the
/// same fold-left a real event-sourced read-model would use. Only three
/// event types actually change reconstructed state
/// (<c>entity.registered</c>, <c>entity.state-changed</c>,
/// <c>incident.detected</c>/<c>incident.resolved</c>); the rest
/// (<c>energy.power-plant.*</c>) are descriptive business events with
/// nothing extra for a snapshot to carry, so they're read from the log
/// but don't affect reconstruction.
///
/// Deserializes into small local record types, not the real
/// <c>EntityStateChangedEvent</c>/<c>IncidentDetectedEvent</c> etc. —
/// deliberately: this project (Modules.Simulation) has no reference to
/// Modules.Incidents, and doesn't need one just to read three fields back
/// out of JSON it already knows the shape of (see
/// <see cref="EventLogHandler{TEvent}"/>'s doc comment for why the writer
/// side doesn't need that reference either).
/// </summary>
public static class ReplayTimelineBuilder
{
    public static ReplayTimeline Build(Guid runId, string scenarioName, IReadOnlyList<EventLogEntry> orderedEntries)
    {
        ArgumentNullException.ThrowIfNull(orderedEntries);

        var entities = new Dictionary<Guid, EntityReplayState>();
        var incidents = new Dictionary<Guid, IncidentReplayState>();
        var frames = new List<ReplayFrame>();
        var tick = 0;

        foreach (var entry in orderedEntries)
        {
            switch (entry.EventType)
            {
                case "entity.registered":
                    var registered = Deserialize<EntityRegisteredPayload>(entry);
                    entities[registered.EntityId] = new EntityReplayState(registered.EntityType, registered.EntityName, "Healthy", 1.0, entry.OccurredAt);
                    break;

                case "entity.state-changed":
                    var changed = Deserialize<EntityStateChangedPayload>(entry);
                    entities[changed.EntityId] = new EntityReplayState(changed.EntityType, changed.EntityName, changed.NewState, changed.Health, entry.OccurredAt);
                    break;

                case "incident.detected":
                    var detected = Deserialize<IncidentDetectedPayload>(entry);
                    incidents[detected.IncidentId] = new IncidentReplayState(detected.Title, detected.Severity, "Detected", detected.AffectedEntities, entry.OccurredAt, null);
                    break;

                case "incident.resolved":
                    var resolved = Deserialize<IncidentResolvedPayload>(entry);
                    if (incidents.TryGetValue(resolved.IncidentId, out var existing))
                    {
                        incidents[resolved.IncidentId] = existing with { Status = "Resolved", ResolvedAt = entry.OccurredAt };
                    }

                    break;

                case "simulation.world.ticked":
                    tick++;
                    frames.Add(BuildFrame(tick, entry.OccurredAt, entities, incidents));
                    break;
            }
        }

        return new ReplayTimeline(runId, scenarioName, frames);
    }

    private static ReplayFrame BuildFrame(int tick, DateTimeOffset timestamp, Dictionary<Guid, EntityReplayState> entities, Dictionary<Guid, IncidentReplayState> incidents)
    {
        var entitySnapshots = entities
            .Select(pair => new EntitySnapshotDto(pair.Key, pair.Value.Type, pair.Value.Name, pair.Value.Status, pair.Value.Health, pair.Value.UpdatedAt))
            .OrderBy(dto => dto.Name, StringComparer.Ordinal)
            .ToList();

        var incidentBroadcasts = incidents
            .Select(pair => new IncidentBroadcast(pair.Key, pair.Value.Title, pair.Value.Severity, pair.Value.Status, pair.Value.AffectedEntities, pair.Value.DetectedAt, pair.Value.ResolvedAt))
            .OrderByDescending(broadcast => broadcast.DetectedAt)
            .ToList();

        return new ReplayFrame(tick, timestamp, entitySnapshots, incidentBroadcasts);
    }

    private static T Deserialize<T>(EventLogEntry entry)
    {
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<T>(entry.PayloadJson, EventLogJson.Options)
                ?? throw new InvalidOperationException($"Event log row {entry.Id} ({entry.EventType}) deserialized to null.");
        }
        catch (System.Text.Json.JsonException ex)
        {
            throw new InvalidOperationException($"Event log row {entry.Id} ({entry.EventType}) has a payload that doesn't match the expected shape.", ex);
        }
    }

    private sealed record EntityReplayState(string Type, string Name, string Status, double Health, DateTimeOffset UpdatedAt);

    private sealed record IncidentReplayState(string Title, string Severity, string Status, IReadOnlyList<Guid> AffectedEntities, DateTimeOffset DetectedAt, DateTimeOffset? ResolvedAt);

    // Mirrors of just the fields each concrete event's JSON carries that
    // reconstruction actually needs — see this type's doc comment.
    private sealed record EntityRegisteredPayload(Guid EntityId, string EntityType, string EntityName);

    private sealed record EntityStateChangedPayload(Guid EntityId, string EntityType, string EntityName, string NewState, double Health);

    private sealed record IncidentDetectedPayload(Guid IncidentId, string Title, string Severity, IReadOnlyList<Guid> AffectedEntities);

    private sealed record IncidentResolvedPayload(Guid IncidentId);
}
