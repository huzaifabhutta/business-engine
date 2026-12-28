using Engine.Contracts.Commands;
using Engine.Contracts.Sales;

namespace Engine.Contracts.Customers;

/// <summary>Records that a customer pays what they owe. Returns what they still owe.</summary>
/// <param name="ContactId">The customer.</param>
/// <param name="Payment">What they pay.</param>
public sealed record ReceiveCustomerPayment(Guid ContactId, Payment Payment) : ICommand<decimal>;
