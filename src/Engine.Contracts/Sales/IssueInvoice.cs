using Engine.Contracts.Commands;

namespace Engine.Contracts.Sales;

/// <summary>
/// Makes the invoice of an order before its money is there. The payments say how the customer wants to pay. The order stays open, and
/// nothing counts as received until <see cref="ReceiveInvoicePayment"/>.
/// </summary>
/// <param name="Sale">The sale. It must belong to an order.</param>
public sealed record IssueInvoice(SaleDraft Sale) : ICommand<CompletedSale>;
