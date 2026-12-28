using Engine.Contracts.Sales;
using Engine.Core.Taxes;

namespace Engine.Runtime.Sales;

/// <summary>Decides which tax rate a way of paying can get.</summary>
public static class PaymentRules
{
    /// <summary>
    /// The authorities name cards, wallets and QR payments. Everything else gets the cash rate, which is the cautious choice
    /// until a tax adviser confirms more.
    /// </summary>
    /// <param name="method">How it is paid.</param>
    /// <returns>The kind of payment for the tax rate.</returns>
    public static PaymentKind KindOf(PaymentMethod method) =>
        method is PaymentMethod.Card or PaymentMethod.Raast or PaymentMethod.Wallet ? PaymentKind.Digital : PaymentKind.Cash;
}
