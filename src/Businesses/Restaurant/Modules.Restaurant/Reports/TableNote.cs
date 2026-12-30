using Engine.Contracts.Modules;
using Engine.Contracts.Receipts;

namespace Modules.Restaurant.Reports;

/// <summary>Writes the table on the receipt, or the name of someone who takes the food away.</summary>
internal sealed class TableNote : IReceiptNoteSource
{
    public async ValueTask<IReadOnlyList<ReceiptNote>> GetNotesAsync(Guid documentId, ModuleContext context, CancellationToken cancel) =>
        (await PaidOrderStore.FindBySaleAsync(documentId, context.Tables, cancel).ConfigureAwait(false)
            ?? await InvoicedOrderStore.FindBySaleAsync(documentId, context.Tables, cancel).ConfigureAwait(false)) switch
        {
            { Table: { } table } => [new ReceiptNote("Table", table)],
            { Customer: { } customer } => [new ReceiptNote("Contact", customer)],
            _ => [],
        };
}
