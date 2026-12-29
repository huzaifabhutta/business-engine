using Engine.Contracts.Jobs;
using Engine.Runtime.Jobs;

namespace Engine.Runtime.Storage;

/// <summary>The queue of jobs at a site.</summary>
public interface IJobStore
{
    /// <summary>Adds a new job that waits for its printer.</summary>
    /// <param name="content">Where it goes and what it says.</param>
    /// <param name="queuedAt">The time of the engine.</param>
    /// <param name="userId">Who made it.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The job with its new ID.</returns>
    Task<Job> AddAsync(QueueJob content, DateTimeOffset queuedAt, Guid userId, CancellationToken cancel);

    /// <summary>Adds a job, or changes the state of the one with the same ID.</summary>
    /// <param name="job">The job.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Job job, CancellationToken cancel);

    /// <summary>Finds a job.</summary>
    /// <param name="jobId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The job, or null.</returns>
    Task<Job?> FindAsync(Guid jobId, CancellationToken cancel);

    /// <summary>Reads the jobs that are not printed yet, oldest first.</summary>
    /// <param name="since">Leaves out older ones. A site without a printer has very many that were never printed.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The queue.</returns>
    Task<IReadOnlyList<Job>> ReadWaitingAsync(DateTimeOffset since, CancellationToken cancel);
}
