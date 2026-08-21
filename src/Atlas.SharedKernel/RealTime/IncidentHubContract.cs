namespace Atlas.SharedKernel.RealTime;

/// <summary>The IncidentHub side of the route/method-name agreement — see WorldHubContract's doc comment. ADR-004: a separate hub from WorldHub, specifically for incident lifecycle events.</summary>
public static class IncidentHubContract
{
    public const string HubRoute = "/hubs/incidents";

    /// <summary>Pushed when Modules.Incidents raises a new incident.</summary>
    public const string IncidentDetectedMethod = "IncidentDetected";

    /// <summary>Pushed when an incident auto-resolves on recovery.</summary>
    public const string IncidentResolvedMethod = "IncidentResolved";

    /// <summary>The hub method a client invokes (not a push) to fetch current incident history on connect — Stage 6's fix for the "dashboard looks empty until something new happens" gap noted in Stage 5.</summary>
    public const string GetHistoryMethod = "GetHistory";
}
