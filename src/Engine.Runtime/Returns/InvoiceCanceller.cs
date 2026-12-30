using Engine.Contracts.Reports;
using Engine.Contracts.Sales;
using Engine.Core.Amounts;
using Engine.Runtime.Documents;
using Engine.Runtime.Reports;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;
using Engine.Runtime.Taxes;

namespace Engine.Runtime.Returns;

/// <summary>Cancels an invoice that nobody paid. No money moves, so none is counted.</summary>
/// <param name="ids">Gives new IDs.</param>
/// <param name="recorder">Saves documents with their events.</param>
internal sealed class InvoiceCanceller(IIdSource ids, DocumentRecorder recorder)
{
    public async Task<FinishedDocument> CancelAsync(
        FinishedDocument invoice, string? reason, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        FinishedLine[] lines = [.. invoice.Lines.Select(l => l with { LineId = ids.Create(), OriginalLineId = l.LineId })];
        var number = await InvoiceNumbers.NextAsync(moment, transaction, cancel).ConfigureAwait(false);
        var note = CreditNotes.Create(ids.Create(), invoice, lines, invoice.Payments, number, moment);
        await recorder.RecordAsync(note, transaction, cancel).ConfigureAwait(false);
        await TaxQueue.AddReturnAsync(note, invoice.DocumentId, moment, transaction, cancel).ConfigureAwait(false);
        await ExceptionRecorder.AddAsync(
            ExceptionKind.InvoiceCancelled, invoice.Total, invoice.DocumentId, reason, moment, transaction, cancel).ConfigureAwait(false);

        // What was paid in advance counted with the invoice. It counts again with whatever takes its place.
        var advances = await transaction.Invoices.ReadPaymentsAsync(invoice.DocumentId, cancel).ConfigureAwait(false);
        await transaction.Invoices.SaveAsync(invoice.DocumentId, InvoiceState.Cancelled, Money.Zero, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Invoices.SaveAsync(note.DocumentId, InvoiceState.Cancelled, Money.Zero, moment.Time, cancel).ConfigureAwait(false);
        await transaction.Invoices.AddPaymentsAsync(note.DocumentId, advances, moment.Stamp, cancel).ConfigureAwait(false);
        return note;
    }
}
