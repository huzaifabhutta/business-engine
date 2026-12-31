using Engine.Contracts.Sales;
using Engine.Core.Amounts;

namespace Engine.Runtime.Customers;

/// <summary>A payment towards the balance of a customer, as it was saved.</summary>
/// <param name="ContactId">Who paid.</param>
/// <param name="Method">How.</param>
/// <param name="Reference">What it can be found by.</param>
/// <param name="Amount">How much.</param>
/// <param name="At">When.</param>
/// <param name="BusinessDate">On which day.</param>
/// <param name="UserId">Who took the money.</param>
/// <param name="Balance">What the customer still owed afterwards.</param>
public sealed record CustomerPayment(Guid ContactId, PaymentMethod Method, string? Reference, Money Amount, DateTimeOffset At, DateOnly BusinessDate, Guid UserId, Money Balance);
