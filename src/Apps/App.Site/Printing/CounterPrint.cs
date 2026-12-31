using Engine.Contracts.Customers;
using Engine.Contracts.Receipts;

namespace App.Site.Printing;

/// <summary>Something for a customer who is waiting at the counter.</summary>
/// <param name="Receipt">What to print, or null if only the drawer opens.</param>
/// <param name="OpensDrawer">Whether the cash drawer opens.</param>
/// <param name="IsTest">Whether it is a test page.</param>
/// <param name="AskedAt">When it was asked for, on the clock that measures waiting.</param>
internal sealed record CounterPrint(Receipt? Receipt, bool OpensDrawer, bool IsTest, long AskedAt)
{
    /// <summary>The slip for money that a customer paid towards the balance, or null.</summary>
    public PaymentSlip? Slip { get; init; }
}
