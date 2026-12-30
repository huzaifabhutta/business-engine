using Engine.Contracts.Items;
using Engine.Contracts.Receipts;
using Engine.Contracts.Sales;
using Engine.Contracts.Tax;
using Engine.Runtime.Documents;

namespace Engine.Runtime.Receipts;

/// <summary>Builds the content of receipts. It only gets what was saved with the sale, so it cannot use today's names or prices.</summary>
public static class ReceiptBuilder
{
    /// <summary>Builds one copy.</summary>
    /// <param name="document">The finished sale or credit note.</param>
    /// <param name="taxResult">Where it stands with the tax authority now.</param>
    /// <param name="notes">Extra information from modules.</param>
    /// <param name="copy">Which copy this is.</param>
    /// <returns>The receipt's content.</returns>
    public static Receipt Build(FinishedDocument document, TaxResult taxResult, IReadOnlyList<ReceiptNote> notes, ReceiptCopy copy) => new(
        document.DocumentId, document.Kind, document.InvoiceNumber, document.CompletedAt, document.Header,
        [.. document.Lines.Select(l => new ReceiptLine(
            l.Name, l.Quantity.Value, l.UnitPrice.Amount, l.Discount.Amount, l.TaxRate.Percent, l.Tax.Amount, l.Total.Amount)
        {
            SecondName = l.Attributes?.GetValueOrDefault(ItemAttributes.SecondName),
        })],
        document.Discount.Amount, document.Net.Amount, document.Tax.Amount, document.Total.Amount,
        [.. document.Payments.Select(p => new Payment(p.Method, p.Amount.Amount, p.Reference))],
        taxResult, notes, copy.Number, copy.IssuedAt, copy.IssuedBy, document.IsTestMode, document.Language, document.Labels);
}
