using Engine.Runtime.Orders;

namespace Engine.Runtime.Storage;

/// <summary>The orders of a site.</summary>
public interface IOrderStore
{
    /// <summary>Adds an order, or replaces the one with the same ID.</summary>
    /// <param name="order">The order.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>A task that ends when it is saved.</returns>
    Task SaveAsync(Order order, CancellationToken cancel);

    /// <summary>Finds an order.</summary>
    /// <param name="orderId">Its ID.</param>
    /// <param name="cancel">Stops the search.</param>
    /// <returns>The order, or null.</returns>
    Task<Order?> FindAsync(Guid orderId, CancellationToken cancel);

    /// <summary>Reads the orders that are not paid or cancelled yet, oldest first.</summary>
    /// <param name="cancel">Stops reading.</param>
    /// <returns>The open orders.</returns>
    Task<IReadOnlyList<Order>> ReadOpenAsync(CancellationToken cancel);
}
