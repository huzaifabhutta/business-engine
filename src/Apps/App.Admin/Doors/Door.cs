using System.Text.Json;
using Engine.Storage.Team;

namespace App.Admin.Doors;

/// <summary>One thing that the pages can ask for.</summary>
/// <param name="Name">The end of its address.</param>
/// <param name="Role">Who may do it, or null for everybody who is not signed in.</param>
/// <param name="Input">What the question looks like.</param>
/// <param name="RunAsync">Does it.</param>
internal sealed record Door(string Name, TeamRole? Role, Type Input, Func<object, TeamMember, CancellationToken, Task<object?>> RunAsync)
{
    /// <summary>Reads a question.</summary>
    /// <param name="json">What was sent.</param>
    /// <param name="options">How to read it.</param>
    /// <returns>The question.</returns>
    public object Read(JsonElement json, JsonSerializerOptions options) => json.Deserialize(Input, options) ?? throw new JsonException("The question is empty.");
}
