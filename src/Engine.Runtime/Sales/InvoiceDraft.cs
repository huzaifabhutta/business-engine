using Engine.Contracts.Sales;
using Engine.Core.Refusals;
using Engine.Core.Taxes;
using Engine.Runtime.Documents;
using Engine.Runtime.Items;
using Engine.Runtime.Orders;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>An invoice that waits for its money, ready to be worked out for another way of paying.</summary>
/// <param name="Document">The invoice.</param>
/// <param name="Sale">The same goods, prices and discounts as a sale. The share of each line in the discount is on the line.</param>
/// <param name="Items">The items, with the price basis of the invoice.</param>
internal sealed record InvoiceDraft(FinishedDocument Document, SaleDraft Sale, Dictionary<Guid, Item> Items)
{
    /// <summary>Finds an invoice that nobody has paid.</summary>
    public static async Task<InvoiceDraft> FindDueAsync(Guid saleId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var state = await transaction.Invoices.FindAsync(saleId, cancel).ConfigureAwait(false);
        var document = await transaction.Documents.FindAsync(saleId, cancel).ConfigureAwait(false);
        if (state is null || document is not { OrderId: { } orderId }) throw new RefusedException("invoice.unknown", "This invoice was not found.");
        if (state.Value.State != InvoiceState.Due) throw new RefusedException("invoice.settled", "This invoice is already paid or cancelled.");
        if (document.IsTestMode != (moment.Settings.Mode == OperatingMode.Test))
            throw new RefusedException("return.other-mode", "A sale made for testing and a real one cannot be mixed.");

        SaleLine[] lines = [.. document.Lines.Select(l => new SaleLine(
            l.LineId, l.ItemId, l.VariantId, l.StockTag, l.Name, l.Quantity.Value, l.UnitPrice.Amount, l.Discount.Amount, l.TaxCategory)
        {
            Attributes = l.Attributes,
        })];
        var items = await SoldItems.FindAsync(lines, transaction, cancel).ConfigureAwait(false);
        foreach (var line in document.Lines) items[line.ItemId] = items[line.ItemId] with { PriceBasis = line.PriceBasis };
        return new InvoiceDraft(document, new SaleDraft(saleId, orderId, lines, 0, []) { ContactId = document.ContactId }, items);
    }

    /// <summary>The order that the invoice belongs to.</summary>
    public Task<Order> FindOrderAsync(IEngineTransaction transaction, CancellationToken cancel) =>
        OrderRecorder.FindAsync(Document.OrderId!.Value, transaction, cancel);
}
