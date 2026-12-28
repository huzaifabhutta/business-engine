using Engine.Contracts.Modules;

namespace Engine.Contracts.Orders;

/// <summary>Lets a module refuse an order when it is placed or changed, while the customer can still choose something else.</summary>
public interface IOrderCheck
{
    /// <summary>Returns null to allow the order, or a reason the operator can read.</summary>
    /// <param name="order">The order as it would be saved.</param>
    /// <param name="before">The order as it is now, or null for a new one. What did not change was already checked.</param>
    /// <param name="context">Who, where, when, and the module's own tables.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>Null, or the reason for refusing.</returns>
    ValueTask<string?> CheckAsync(OrderDraft order, OrderDraft? before, ModuleContext context, CancellationToken cancel);
}
