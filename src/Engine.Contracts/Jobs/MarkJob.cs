using Engine.Contracts.Commands;

namespace Engine.Contracts.Jobs;

/// <summary>Tells the engine what happened to a job at the printer. Returns its new state.</summary>
/// <param name="JobId">The job.</param>
/// <param name="State">What happened.</param>
public sealed record MarkJob(Guid JobId, JobState State) : ICommand<JobState>;
