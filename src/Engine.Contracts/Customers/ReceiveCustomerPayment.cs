using Engine.Contracts.Commands;
using Engine.Contracts.Sales;

namespace Engine.Contracts.Customers;

/// <summary>Records that a customer pays what they owe. Returns what they still owe.</summary>
/// <param name="ContactId">The customer.</param>
/// <param name="Payment">What they pay.</param>
public sealed record ReceiveCustomerPayment(Guid ContactId, Payment Payment) : ICommand<decimal>
{
    /// <summary>The ID that the payment gets, to print its slip. The engine makes one if there is none.</summary>
    public Guid? PaymentId { get; init; }
}
