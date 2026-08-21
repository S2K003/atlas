using System.Text.Json;
using System.Text.Json.Serialization;

namespace Atlas.Modules.Simulation.Infrastructure;

/// <summary>
/// The one <see cref="JsonSerializerOptions"/> instance both sides of the
/// event log agree on: <see cref="EventLogHandler{TEvent}"/> writes with
/// it, <see cref="Simulation.ReplayTimelineBuilder"/> reads with it.
/// Enums serialize as their names (<c>"Critical"</c>, not <c>3</c>) so a
/// row is legible from a raw `psql` query, not just through this app.
/// </summary>
internal static class EventLogJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
