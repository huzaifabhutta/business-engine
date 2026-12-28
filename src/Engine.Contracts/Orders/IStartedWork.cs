using Engine.Contracts.Modules;

namespace Engine.Contracts.Orders;

/// <summary>
/// Lets a module say how much of an order is already being worked on. The engine then asks for a reason and the permission
/// to cancel started work before any of that is taken off the order.
/// </summary>
public interface IStartedWork
{
    /// <summary>Finds what was started.</summary>
    /// <param name="orderId">The order.</param>
    /// <param name="context">Who, where, when, and the module's own tables.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The started quantity for the ID of each line. Lines that nobody works on are left out.</returns>
    ValueTask<IReadOnlyDictionary<Guid, decimal>> FindAsync(Guid orderId, ModuleContext context, CancellationToken cancel);
}
