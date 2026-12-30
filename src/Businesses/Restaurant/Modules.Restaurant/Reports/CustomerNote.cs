using Engine.Contracts.Modules;
using Engine.Contracts.Receipts;

namespace Modules.Restaurant.Reports;

/// <summary>Writes the name of someone who takes the food away on the receipt. Whoever sits at a table is known by the table.</summary>
internal sealed class CustomerNote : IReceiptNoteSource
{
    public async ValueTask<IReadOnlyList<ReceiptNote>> GetNotesAsync(Guid documentId, ModuleContext context, CancellationToken cancel) =>
        (await PaidOrderStore.FindBySaleAsync(documentId, context.Tables, cancel).ConfigureAwait(false)
            ?? await InvoicedOrderStore.FindBySaleAsync(documentId, context.Tables, cancel).ConfigureAwait(false)) switch
        {
            { Table: null, Customer: { } customer } => [new ReceiptNote("Contact", customer)],
            _ => [],
        };
}
