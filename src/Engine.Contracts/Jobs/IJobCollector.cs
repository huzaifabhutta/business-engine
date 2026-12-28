namespace Engine.Contracts.Jobs;

/// <summary>
/// Takes jobs from a module. They are saved together with the change that caused them, or not at all. In a query they
/// are not saved, because a query changes nothing.
/// </summary>
public interface IJobCollector
{
    /// <summary>Adds a job.</summary>
    /// <param name="job">Where it goes and what it says.</param>
    void Add(QueueJob job);
}
