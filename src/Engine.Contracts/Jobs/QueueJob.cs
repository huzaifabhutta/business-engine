using Engine.Contracts.Commands;

namespace Engine.Contracts.Jobs;

/// <summary>Queues work for a named place, to be printed there. It is not a receipt and shows no tax. Returns the job's ID.</summary>
/// <param name="Destination">A name chosen by the module. The app links it to a printer.</param>
/// <param name="Title">Shown at the top.</param>
/// <param name="Lines">What to do.</param>
public sealed record QueueJob(string Destination, string Title, IReadOnlyList<JobLine> Lines) : ICommand<Guid>;
