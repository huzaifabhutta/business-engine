using Engine.Contracts.Jobs;

namespace Engine.Runtime.Jobs;

/// <summary>A job for a named destination. It is not a receipt.</summary>
/// <param name="JobId">Its ID.</param>
/// <param name="Content">Where it goes and what it says.</param>
/// <param name="State">How far it is.</param>
/// <param name="QueuedAt">When it was made.</param>
/// <param name="UserId">Who made it.</param>
public sealed record Job(Guid JobId, QueueJob Content, JobState State, DateTimeOffset QueuedAt, Guid UserId)
{
    /// <summary>Whether it must say that it may be a second copy.</summary>
    public bool IsReprint => State == JobState.MayHavePrinted;
}
