using Engine.Contracts.Sales;
using Engine.Contracts.Security;
using Engine.Core.Refusals;
using Engine.Runtime.Commands;
using Engine.Runtime.Documents;
using Engine.Runtime.Orders;
using Engine.Runtime.Returns;
using Engine.Runtime.Settings;
using Engine.Runtime.Stock;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Sales;

/// <summary>
/// Carries out <see cref="CancelInvoice"/>. An operator may do it alone, because the order is still there to be paid, and an owner sees every one.
/// </summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
public sealed class CancelInvoiceHandler(IIdSource ids, DocumentRecorder recorder) : CommandHandler<CancelInvoice, CompletedSale>
{
    private readonly InvoiceCanceller _canceller = new(ids, recorder);

    /// <inheritdoc/>
    public override string Permission => EnginePermissions.Sell;

    /// <inheritdoc/>
    protected override async Task<CompletedSale> HandleAsync(
        CancelInvoice command, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (string.IsNullOrWhiteSpace(command.Reason)) throw new RefusedException("invoice.reason-missing", "Give a reason.");
        var invoice = await InvoiceDraft.FindDueAsync(command.SaleId, moment, transaction, cancel).ConfigureAwait(false);
        var order = await invoice.FindOrderAsync(transaction, cancel).ConfigureAwait(false);

        var note = await _canceller.CancelAsync(invoice.Document, command.Reason.Trim(), moment, transaction, cancel).ConfigureAwait(false);
        await SaleMaker.MoveStockAsync(note, StockEntryKind.Return, moment.Stamp, transaction, cancel).ConfigureAwait(false);
        await OrderRecorder.SaveAsync(
            order with { Invoice = null, Version = order.Version + 1 }, "order.invoice-cancelled", moment, transaction, cancel).ConfigureAwait(false);
        await transaction.Audit.AddAsync(
            moment.Context, "invoice.cancelled", invoice.Document.DocumentId, new { invoice.Document.InvoiceNumber, creditNote = note.InvoiceNumber, command.Reason }, cancel)
            .ConfigureAwait(false);
        return note.ToResult();
    }
}
