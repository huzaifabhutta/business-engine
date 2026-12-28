namespace Engine.Contracts.Jobs;

/// <summary>A job as screens see it.</summary>
/// <param name="JobId">Its ID.</param>
/// <param name="Content">What is on it.</param>
/// <param name="State">Whether it was printed.</param>
/// <param name="QueuedAt">Since when it waits.</param>
public sealed record JobInfo(Guid JobId, QueueJob Content, JobState State, DateTimeOffset QueuedAt);
