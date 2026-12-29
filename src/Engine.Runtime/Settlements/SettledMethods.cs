using Engine.Contracts.Sales;
using Engine.Core.Refusals;

namespace Engine.Runtime.Settlements;

/// <summary>The methods whose money arrives later, from someone else.</summary>
public static class SettledMethods
{
    /// <summary>In the order of the lists.</summary>
    public static IReadOnlyList<PaymentMethod> All { get; } = [PaymentMethod.Card, PaymentMethod.Raast, PaymentMethod.Wallet];

    /// <summary>Refuses cash and everything else that is not received this way.</summary>
    /// <param name="method">What was asked for.</param>
    internal static void Require(PaymentMethod method)
    {
        if (!All.Contains(method)) throw new RefusedException("settlement.method-invalid", "Only card, Raast and wallet payments are settled.");
    }
}
