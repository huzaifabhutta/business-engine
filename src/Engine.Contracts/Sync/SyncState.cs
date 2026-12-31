using System.Text.Json.Serialization;

namespace Engine.Contracts.Sync;

/// <summary>How sending to the cloud goes.</summary>
/// <param name="IsStarted">Whether this site sends at all. If not, the rest is empty.</param>
/// <param name="LastSuccessAt">When the cloud last confirmed that it has something.</param>
/// <param name="WaitingCount">How many changed records the cloud does not have yet.</param>
/// <param name="Problem">The code of what is wrong now, or null.</param>
/// <param name="ComparedAt">When site and cloud were last compared.</param>
/// <param name="DifferenceCount">How many differences that comparison found.</param>
public sealed record SyncState(
    bool IsStarted, DateTimeOffset? LastSuccessAt, long WaitingCount, string? Problem, DateTimeOffset? ComparedAt, long DifferenceCount)
{
    /// <summary>Whether the settings of this site are changed online, and refused here.</summary>
    public bool IsManagedOnline { get; init; }

    /// <summary>Whether sending worked the last time. The connection can still break in the next moment.</summary>
    [JsonIgnore]
    public bool IsConnected => IsStarted && Problem is null && LastSuccessAt is not null;
}
