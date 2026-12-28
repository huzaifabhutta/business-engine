using Engine.Runtime.Cash;

namespace Engine.Runtime.Storage;

/// <summary>All movements of cash at a site.</summary>
public interface ICashStore
{
    /// <summary>Adds a movement.</summary>
    /// <param name="entry">The movement.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(CashEntry entry, CancellationToken cancel);

    /// <summary>Reads the movements of one business day.</summary>
    /// <param name="businessDate">The day.</param>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The movements of every holder.</returns>
    Task<IReadOnlyList<CashEntry>> ReadAsync(DateOnly businessDate, CancellationToken cancel);
}
