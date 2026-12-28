namespace Engine.Core.Taxes;

/// <summary>Works out the payment kind of a whole bill.</summary>
public static class PaymentKinds
{
    /// <summary>A bill counts as digital only if every payment is. A mixed bill uses the cash rate, which is the cautious choice.</summary>
    /// <param name="payments">The kind of each payment.</param>
    /// <returns>The kind for the whole bill.</returns>
    public static PaymentKind ForWholeBill(IReadOnlyCollection<PaymentKind> payments) =>
        payments.Count > 0 && payments.All(p => p == PaymentKind.Digital) ? PaymentKind.Digital : PaymentKind.Cash;
}
