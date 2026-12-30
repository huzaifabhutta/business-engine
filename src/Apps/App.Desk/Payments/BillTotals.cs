using Engine.Contracts.Sales;

namespace App.Desk.Payments;

/// <summary>What a bill costs for each way of paying. The tax can depend on it, and the engine works out both totals.</summary>
/// <param name="price">What the engine says.</param>
/// <param name="advances">What was already paid.</param>
internal sealed class BillTotals(SalePrice price, IReadOnlyList<Payment> advances)
{
    /// <summary>What was already paid.</summary>
    public decimal Paid { get; } = advances.Sum(a => a.Amount);

    /// <summary>The whole bill. Any cash in it gives all of it the tax for cash.</summary>
    public SaleTotal For(params IEnumerable<PaymentMethod> methods) =>
        advances.Select(a => a.Method).Concat(methods).All(m => m is not PaymentMethod.Cash and not PaymentMethod.CustomerCredit) ? price.Digital : price.Cash;

    /// <summary>What is still to be paid.</summary>
    public decimal DueFor(params IEnumerable<PaymentMethod> methods) => For(methods).Total - Paid;
}
