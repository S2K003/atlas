namespace Atlas.Modules.Incidents;

/// <summary>
/// A live, readable count of published <see cref="CommandCenterNotification"/>
/// messages — alongside (not instead of) <see cref="IncidentsTelemetry.CommandCenterNotificationsPublished"/>,
/// same "OTel counters are write-only, a status endpoint needs a
/// readable one too" reasoning as Atlas.Api's <c>ResilienceLabStatusTracker</c>.
/// This one stays in Modules.Incidents (not Atlas.Api) because
/// *publishing* is this module's own behavior — Atlas.Api's tracker only
/// knows about consuming.
/// </summary>
public interface ICommandCenterNotificationCounter
{
    public long PublishedCount { get; }
}
