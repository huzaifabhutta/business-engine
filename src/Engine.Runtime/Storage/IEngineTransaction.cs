namespace Engine.Runtime.Storage;

/// <summary>One unit of work. All of it is saved, or none.</summary>
public interface IEngineTransaction : IAsyncDisposable
{
    /// <summary>The commands that were carried out.</summary>
    ICommandLog Commands { get; }

    /// <summary>Numbers without gaps.</summary>
    ICounterStore Counters { get; }

    /// <summary>Finished sales and credit notes.</summary>
    IDocumentStore Documents { get; }

    /// <summary>Everything the business sells.</summary>
    IItemStore Items { get; }

    /// <summary>What happened.</summary>
    IEventLog Events { get; }

    /// <summary>Saves everything.</summary>
    /// <returns>A task that ends when the disk has it.</returns>
    Task CommitAsync();
}
