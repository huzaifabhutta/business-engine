namespace Engine.Contracts.Orders;

/// <summary>Lets a module see the orders of its site that are not finished, for example before it takes away something they use.</summary>
public interface IOpenOrders
{
    /// <summary>Reads all of them, as they are in the engine's transaction.</summary>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The oldest first.</returns>
    Task<IReadOnlyList<OrderInfo>> ReadAsync(CancellationToken cancel);
}
