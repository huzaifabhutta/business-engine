using Engine.Core.Amounts;
using Engine.Runtime.Stock;

namespace Engine.Runtime.Storage;

/// <summary>All movements of stock at a site.</summary>
public interface IStockStore
{
    /// <summary>Adds a movement.</summary>
    /// <param name="entry">The movement.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is added.</returns>
    Task AddAsync(StockEntry entry, CancellationToken cancel);

    /// <summary>Adds up all movements of an item, over every version, tag and location.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>What should be there. Below zero when more was sold than was entered.</returns>
    Task<Quantity> CountAsync(Guid itemId, CancellationToken cancel);
}
