using Engine.Contracts.Orders;
using Engine.Core.Refusals;

namespace Engine.Runtime.Orders;

/// <summary>The steps an order can take, as in specification section 6.2.</summary>
public static class FulfilmentSteps
{
    private static readonly Dictionary<FulfilmentStatus, FulfilmentStatus[]> Next = new()
    {
        [FulfilmentStatus.Requested] = [FulfilmentStatus.Accepted, FulfilmentStatus.Refused, FulfilmentStatus.Cancelled],
        [FulfilmentStatus.Accepted] = [FulfilmentStatus.Ready, FulfilmentStatus.Cancelled],
        [FulfilmentStatus.Ready] = [FulfilmentStatus.HandedOver, FulfilmentStatus.Cancelled],
        [FulfilmentStatus.HandedOver] = [FulfilmentStatus.Completed, FulfilmentStatus.Failed],
        [FulfilmentStatus.Failed] = [FulfilmentStatus.Ready, FulfilmentStatus.Cancelled],
    };

    /// <summary>Refuses a step that is not possible, or that needs a reason.</summary>
    /// <param name="from">The status now.</param>
    /// <param name="to">The status it should get.</param>
    /// <param name="reason">Why, if it did not go as planned.</param>
    public static void Check(FulfilmentStatus from, FulfilmentStatus to, string? reason)
    {
        if (!Next.GetValueOrDefault(from, []).Contains(to))
            throw new RefusedException("order.step-impossible", $"An order cannot go from {from} to {to}.");
        if (to is (FulfilmentStatus.Refused or FulfilmentStatus.Failed or FulfilmentStatus.Cancelled) && string.IsNullOrWhiteSpace(reason))
            throw new RefusedException("order.reason-missing", "Please give a reason.");
    }
}
