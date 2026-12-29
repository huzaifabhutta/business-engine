using Engine.Contracts.Tax;
using Engine.Runtime.Documents;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Taxes;

/// <summary>Saves where a new document stands with the tax authority, together with the document itself.</summary>
internal static class TaxQueue
{
    /// <summary>Puts a sale in the queue, if the site sends its invoices.</summary>
    public static async Task AddSaleAsync(FinishedDocument sale, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        if (moment.Settings.Submission is null)
        {
            await AddAsync(sale, TaxStatus.NotRequired, null, moment, transaction, cancel).ConfigureAwait(false);
            return;
        }

        // What holds up the one before holds up this one too, and at the counter nobody has to wait to find that out.
        var next = await transaction.Tax.ReadNextAsync(sale.IsTestMode, cancel).ConfigureAwait(false);
        await AddAsync(sale, TaxStatus.Pending, next.FirstOrDefault(n => n.StationCode == moment.StationCode)?.Reason, moment, transaction, cancel).ConfigureAwait(false);
    }

    /// <summary>Puts a return in the queue. The authority must know the sale first, so a sale that needed no number has a return that needs none.</summary>
    public static async Task AddReturnAsync(FinishedDocument note, Guid saleId, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        var sale = await transaction.Documents.FindTaxResultAsync(saleId, cancel).ConfigureAwait(false);
        var isRequired = moment.Settings.Submission is not null && sale is not (null or { Status: TaxStatus.NotRequired });
        await AddAsync(
            note, isRequired ? TaxStatus.Pending : TaxStatus.NotRequired, isRequired && sale!.Status != TaxStatus.Issued ? TaxReasons.SaleWaits : null,
            moment, transaction, cancel).ConfigureAwait(false);
    }

    private static async Task AddAsync(
        FinishedDocument document, TaxStatus status, string? reason, SiteMoment moment, IEngineTransaction transaction, CancellationToken cancel)
    {
        await transaction.Documents.SetTaxResultAsync(document.DocumentId, new TaxResult(status, null, null, reason), cancel).ConfigureAwait(false);
        if (status == TaxStatus.Pending) await transaction.Tax.AddAsync(document.DocumentId, moment.StationCode, cancel).ConfigureAwait(false);
    }
}
