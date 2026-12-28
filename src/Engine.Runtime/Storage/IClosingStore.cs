using Engine.Contracts.Cash;

namespace Engine.Runtime.Storage;

/// <summary>The business days that were closed.</summary>
public interface IClosingStore
{
    /// <summary>Closes a day for good. From then on the database accepts nothing more for it.</summary>
    /// <param name="closing">The result.</param>
    /// <param name="stamp">Who and when.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(DayClosing closing, EntryStamp stamp, CancellationToken cancel);

    /// <summary>Finds a closed day.</summary>
    /// <param name="businessDate">The day.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The result, or null when it is not closed.</returns>
    Task<DayClosing?> FindAsync(DateOnly businessDate, CancellationToken cancel);

    /// <summary>Finds the last day that was closed.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The day, or null when none was closed yet.</returns>
    Task<DateOnly?> FindLastDateAsync(CancellationToken cancel);

    /// <summary>Finds the first day with entries that is not closed.</summary>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The day, or null when there is none.</returns>
    Task<DateOnly?> FindFirstOpenDateAsync(CancellationToken cancel);
}
