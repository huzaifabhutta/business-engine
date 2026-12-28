using Engine.Contracts.Queries;

namespace Engine.Contracts.Jobs;

/// <summary>The jobs that were not printed yet, the oldest first.</summary>
/// <param name="Destination">Only those for this place, or null for all.</param>
public sealed record ListWaitingJobs(string? Destination) : IQuery<IReadOnlyList<JobInfo>>;
