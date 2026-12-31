using Engine.Contracts.Items;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Core.Amounts;
using Engine.Runtime.Documents;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Receipts;

/// <summary>Builds the content of receipts. It only gets what was saved with the sale, so it cannot use today's names or prices.</summary>
public static class ReceiptBuilder
{
    /// <summary>Builds one copy.</summary>
    /// <param name="document">The finished sale or credit note.</param>
    /// <param name="taxResult">Where it stands with the tax authority now.</param>
    /// <param name="notes">Extra information from modules.</param>
    /// <param name="copy">Which copy this is.</param>
    /// <param name="due">What is still to be paid, or null if everything was paid.</param>
    /// <param name="received">The money that came after the invoice, or null if the document says how it was paid.</param>
    /// <returns>The receipt's content.</returns>
    public static Receipt Build(
        FinishedDocument document, TaxResult taxResult, IReadOnlyList<ReceiptNote> notes, ReceiptCopy copy, Money? due = null, IReadOnlyList<Payment>? received = null) => new(
        document.DocumentId, document.Kind, document.InvoiceNumber, document.CompletedAt, document.Header,
        [.. document.Lines.Select(l => new ReceiptLine(
            l.Name, l.Quantity.Value, l.UnitPrice.Amount, l.Discount.Amount, l.TaxRate.Percent, l.Tax.Amount, l.Total.Amount)
        {
            SecondName = l.Attributes?.GetValueOrDefault(ItemAttributes.SecondName),
        })],
        document.Discount.Amount, document.Net.Amount, document.Tax.Amount, document.Total.Amount,
        received ?? [.. document.Payments.Select(p => new Payment(p.Method, p.Amount.Amount, p.Reference))],
        taxResult, notes, copy.Number, copy.IssuedAt, copy.IssuedBy, document.IsTestMode, document.Language, document.Labels)
        {
            Due = due?.Amount,
        };

    /// <summary>Builds one copy, with what is known about its money now.</summary>
    internal static async Task<Receipt> BuildAsync(
        FinishedDocument document, TaxResult taxResult, IReadOnlyList<ReceiptNote> notes, ReceiptCopy copy, IEngineTransaction transaction, CancellationToken cancel)
    {
        var receipt = await BuildPaidAsync(document, taxResult, notes, copy, transaction, cancel).ConfigureAwait(false);
        return await transaction.Customers.FindDebtorAsync(document.DocumentId, cancel).ConfigureAwait(false) is { } debtor
            ? receipt with { CustomerName = (await transaction.Customers.FindAsync(debtor, cancel).ConfigureAwait(false))?.Name } : receipt;
    }

    private static async Task<Receipt> BuildPaidAsync(
        FinishedDocument document, TaxResult taxResult, IReadOnlyList<ReceiptNote> notes, ReceiptCopy copy, IEngineTransaction transaction, CancellationToken cancel) =>
        await transaction.Invoices.FindAsync(document.DocumentId, cancel).ConfigureAwait(false) switch
        {
            { State: InvoiceState.Due, Due: var due } => Build(document, taxResult, notes, copy, due),
            { State: InvoiceState.Paid } => Build(
                document, taxResult, notes, copy, null, await transaction.Invoices.ReadPaymentsAsync(document.DocumentId, cancel).ConfigureAwait(false)),
            _ => Build(document, taxResult, notes, copy),
        };
}
