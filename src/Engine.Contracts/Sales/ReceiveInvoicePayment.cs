using Engine.Contracts.Commands;

namespace Engine.Contracts.Sales;

/// <summary>
/// Notes that the money of an invoice was received, and completes its order. If the customer paid another way than the invoice says and the tax
/// depends on it, a credit note cancels the invoice and a correct one takes its place, in the same step.
/// </summary>
/// <param name="SaleId">The invoice.</param>
/// <param name="Payments">How it was paid, with the advance payments. Must add up to the total for this way of paying.</param>
/// <param name="ReplacementId">The ID of the correct invoice, if one is needed. The result says which invoice was paid.</param>
public sealed record ReceiveInvoicePayment(Guid SaleId, IReadOnlyList<Payment> Payments, Guid ReplacementId) : ICommand<CompletedSale>
{
    /// <summary>The customer, if known. Needed if they pay later after all.</summary>
    public Guid? ContactId { get; init; }
}
