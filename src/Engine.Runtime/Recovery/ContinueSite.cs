using Engine.Contracts.Commands;

namespace Engine.Runtime.Recovery;

/// <summary>Begins to work with records that another computer made, or this one before. Only the program itself sends it, never a screen.</summary>
/// <param name="Reason">Where the records come from.</param>
/// <param name="RecordsUntil">The last moment that they hold.</param>
public sealed record ContinueSite(ContinueReason Reason, DateTimeOffset RecordsUntil) : ICommand<int>;

/// <summary>Where the records of a site come from.</summary>
public enum ContinueReason
{
    /// <summary>From a backup, so everything after it is missing.</summary>
    Restored,

    /// <summary>From the cloud, which has everything that the computer before had sent.</summary>
    Replaced,

    /// <summary>From the time of testing. Only the settings came along.</summary>
    WentLive,
}
