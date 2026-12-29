using Engine.Contracts.Modules;

namespace Engine.Contracts.Orders;

/// <summary>Lets a module say where an order from the internet belongs, so that customers who are here already do not wait for the staff each time.</summary>
public interface IRequestRule
{
    /// <summary>Finds the open order that a request adds to. It is asked when the request arrives, and again when the order is made. It must only read.</summary>
    /// <param name="request">What the customer wants.</param>
    /// <param name="open">The open orders of the site, the oldest first.</param>
    /// <param name="context">Where, when, and the module's own tables. No person sent this.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>The decision, or null if the module does not know this kind of request.</returns>
    ValueTask<RequestDecision?> DecideAsync(OrderDraft request, IReadOnlyList<OpenOrder> open, ModuleContext context, CancellationToken cancel);
}
