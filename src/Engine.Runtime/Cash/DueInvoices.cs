using Engine.Contracts.Cash;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Cash;

/// <summary>Names the invoices that nobody has paid, so that people can find them.</summary>
internal static class DueInvoices
{
    public static async Task<IReadOnlyList<DueInvoice>> ReadAsync(SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var due = new List<DueInvoice>();
        foreach (var invoice in await transaction.Invoices.ReadDueAsync(cancel).ConfigureAwait(false))
            due.Add(invoice with { Notes = await moment.Modules.ReadNotesAsync(invoice.SaleId, moment, transaction, cancel).ConfigureAwait(false) });
        return due;
    }
}
