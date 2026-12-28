using System.Collections.Concurrent;
using Engine.Contracts.Jobs;

namespace Engine.Runtime.Jobs;

/// <summary>Collects the jobs of one module during its turn.</summary>
internal sealed class JobList : IJobCollector
{
    private readonly ConcurrentQueue<QueueJob> _jobs = new();

    /// <summary>What was added until now, in that order.</summary>
    public IReadOnlyList<QueueJob> Jobs => [.. _jobs];

    /// <inheritdoc/>
    public void Add(QueueJob job) => _jobs.Enqueue(job);
}
