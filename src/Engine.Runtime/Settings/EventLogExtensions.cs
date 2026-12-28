using System.Text.Json;
using Engine.Runtime.Json;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Settings;

internal static class EventLogExtensions
{
    /// <summary>Adds an event of this moment.</summary>
    public static Task AddAsync(this IEventLog events, string type, SiteMoment moment, object payload, CancellationToken cancel) =>
        events.AddAsync(new NewEvent(type, 1, moment.BusinessDate, JsonSerializer.Serialize(payload, EngineJson.Options)), cancel);
}
