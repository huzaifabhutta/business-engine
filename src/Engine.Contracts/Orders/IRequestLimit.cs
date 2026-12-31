using Engine.Contracts.Calls;
using Engine.Contracts.Commands;
using Engine.Contracts.Modules;

namespace Engine.Contracts.Orders;

/// <summary>Lets a module refuse an order from the internet before the site hears of it, so that nobody can flood the staff.</summary>
public interface IRequestLimit
{
    /// <summary>Looks at a request before it is kept. It must only read.</summary>
    /// <param name="request">What the customer wants.</param>
    /// <param name="waiting">Who waits for the staff already.</param>
    /// <param name="context">Where, when, and the module's own tables. No person sent this.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>A call that tells the staff that no more orders come from there, or null.</returns>
    /// <exception cref="CommandRefusedException">There are too many already.</exception>
    ValueTask<StaffNotice?> CheckAsync(OrderDraft request, WaitingForStaff waiting, ModuleContext context, CancellationToken cancel);

    /// <summary>Says whether a call is settled, because the staff accepted an order.</summary>
    /// <param name="notice">The call.</param>
    /// <param name="accepted">What they accepted.</param>
    /// <returns>True if nobody has to look at the call any more.</returns>
    bool IsSettled(CustomerCall notice, OrderDraft accepted);
}
