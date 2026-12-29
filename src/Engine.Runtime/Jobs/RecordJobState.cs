using Engine.Contracts.Commands;
using Engine.Contracts.Jobs;

namespace Engine.Runtime.Jobs;

/// <summary>
/// Saves how far a job came at its printer. Only the program itself uses it, because nobody at the site is asked before a job is printed.
/// The result tells whether something was saved: a job never goes back, and one that is already there stays there.
/// </summary>
/// <param name="JobId">The job.</param>
/// <param name="State">How far it is now.</param>
public sealed record RecordJobState(Guid JobId, JobState State) : ICommand<bool>;
