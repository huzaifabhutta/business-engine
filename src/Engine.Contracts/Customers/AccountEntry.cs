using Engine.Contracts.Sales;

namespace Engine.Contracts.Customers;

/// <summary>One line in the account of a customer.</summary>
/// <param name="EntryId">The sale, the return or the payment.</param>
/// <param name="Kind">What it is.</param>
/// <param name="At">When it happened.</param>
/// <param name="InvoiceNumber">The number of the invoice, or null for a payment.</param>
/// <param name="Method">How they paid, or null for an invoice.</param>
/// <param name="Reference">What the payment can be found by.</param>
/// <param name="Amount">The whole amount. Below zero for a return.</param>
/// <param name="Change">How much more they owe. Zero when all of it was paid at once.</param>
/// <param name="Balance">What they owed afterwards.</param>
public sealed record AccountEntry(
    Guid EntryId, AccountEntryKind Kind, DateTimeOffset At, string? InvoiceNumber, PaymentMethod? Method, string? Reference, decimal Amount, decimal Change, decimal Balance);
