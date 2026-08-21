namespace Atlas.Web.Components;

/// <summary>
/// Maps an <c>EntityState</c> string status (or an incident/intervention
/// status) onto Stage 12's <c>badge-*</c> CSS classes (app.css) — one
/// shared mapping instead of a copy-pasted switch on every page that
/// renders a status, matching <c>CityMap.razor</c>'s own color mapping
/// (kept separate since that one needs a CSS custom-property reference
/// for inline SVG styling, not a class name).
/// </summary>
public static class StatusBadge
{
    public static string CssClass(string status) => status switch
    {
        "Healthy" => "badge badge-healthy",
        "Degraded" => "badge badge-degraded",
        "Warning" => "badge badge-warning",
        "Critical" => "badge badge-critical",
        "Offline" => "badge badge-offline",
        "Recovering" => "badge badge-recovering",
        _ => "badge badge-neutral",
    };

    /// <summary>docs/DOMAIN_SPEC.md "Incident Model" severities — a distinct scale from <see cref="CssClass"/>'s <c>EntityState</c> values (they only coincide at "Critical").</summary>
    public static string SeverityCssClass(string severity) => severity switch
    {
        "Informational" => "badge badge-neutral",
        "Low" => "badge badge-healthy",
        "Medium" => "badge badge-degraded",
        "High" => "badge badge-warning",
        "Critical" => "badge badge-critical",
        _ => "badge badge-neutral",
    };

    /// <summary>docs/DOMAIN_SPEC.md "Incident Model" workflow statuses — open ones read as attention-needed, closed ones read as settled.</summary>
    public static string IncidentStatusCssClass(string status) => status switch
    {
        "Detected" => "badge badge-critical",
        "Investigating" or "Mitigating" => "badge badge-warning",
        "Monitoring" => "badge badge-degraded",
        "Resolved" or "Closed" => "badge badge-healthy",
        _ => "badge badge-neutral",
    };
}
