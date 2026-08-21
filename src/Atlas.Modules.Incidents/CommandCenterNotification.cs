namespace Atlas.Modules.Incidents;

/// <summary>
/// A MassTransit message, not a domain event — Stage 9's Resilience Lab
/// (ADR-006) needs a genuinely durable, at-least-once notification that
/// survives an <c>Atlas.Api</c> restart, which the in-process mediator
/// (ADR-002, what <c>IncidentHubBroadcastHandler</c>'s dashboard push
/// still correctly uses) can't offer — an in-memory event lost mid-process
/// is gone forever. Named after docs/DOMAIN_SPEC.md's Emergency Services
/// "CommandCenter" concept — NOVA's own emergency command center being
/// notified of a serious incident, not a full EmergencyResponseUnit
/// dispatch simulation (that's real domain modeling for a stage that
/// actually needs it; inventing it here just to have a message to
/// publish would be exactly the kind of manufactured depth CLAUDE.md
/// rules out).
/// </summary>
public sealed record CommandCenterNotification(
    Guid IncidentId,
    string Title,
    string Severity,
    IReadOnlyList<Guid> AffectedEntities,
    DateTimeOffset DetectedAt);
